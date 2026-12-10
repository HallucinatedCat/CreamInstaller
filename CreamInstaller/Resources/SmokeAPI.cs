using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CreamInstaller.Components;
using CreamInstaller.Forms;
using CreamInstaller.Utility;
using Newtonsoft.Json.Linq;
using static CreamInstaller.Resources.Resources;

namespace CreamInstaller.Resources;

internal static class SmokeAPI
{
    internal static readonly List<string> ProxyDLLs = ["winmm", "winhttp", "version"];

    internal static IEnumerable<string> GetSmokeApiProxies(this string directory)
        => from proxy in ProxyDLLs select directory + @"\" + proxy + ".dll";

    internal static void GetSmokeApiComponents(this string directory, out string api32, out string api32_o,
        out string api64, out string api64_o,
        out string old_config, out string config, out string old_log, out string log, out string cache)
    {
        api32 = directory + @"\steam_api.dll";
        api32_o = directory + @"\steam_api_o.dll";
        api64 = directory + @"\steam_api64.dll";
        api64_o = directory + @"\steam_api64_o.dll";
        // smoke (the Zig rewrite of SmokeAPI) files; the old_* paths are SmokeAPI v4 leftovers to detect and clean up.
        old_config = directory + @"\SmokeAPI.config.json";
        config = directory + @"\" + SmokeConfig.FileName;
        old_log = directory + @"\SmokeAPI.log.log";
        log = directory + @"\smoke.log.jsonl";
        cache = directory + @"\SmokeAPI.cache.json";
    }

    internal static (HashSet<string> enabledDlcIds, HashSet<string> disabledDlcIds, string defaultAppStatus) ReadConfigDlcIds(string directory, HashSet<string> allDlcIds = null)
    {
        directory.GetSmokeApiComponents(out _, out _, out _, out _, out string legacyConfig, out string config, out _,
            out _, out _);
        if (!config.FileExists())
            config = legacyConfig; // a SmokeAPI v4 install keeps its DLC choices until it is regenerated as smoke
        if (!config.FileExists())
            return (null, null, null);

        try
        {
            string text = File.ReadAllText(config, Encoding.UTF8);
            (string defaultAppStatus, Dictionary<string, string> dlcStatus, HashSet<string> extraDlcIds) =
                config == legacyConfig ? ReadLegacyConfig(text) : SmokeConfig.Read(text);

            HashSet<string> enabled = [];
            HashSet<string> disabled = [];
            int overrideLocked = 0, overrideUnlocked = 0, overrideOriginal = 0;
            foreach ((string id, string status) in dlcStatus)
                switch (status)
                {
                    case "locked":
                        disabled.Add(id);
                        overrideLocked++;
                        break;
                    case "unlocked":
                        enabled.Add(id);
                        overrideUnlocked++;
                        break;
                    case "original":
                        overrideOriginal++;
                        break;
                }

            enabled.UnionWith(extraDlcIds);
            int extraDlcEntries = extraDlcIds.Count;
            HashSet<string> allOverriddenIds = [.. dlcStatus.Keys];

            int notPresent = allDlcIds?.Count(id => !allOverriddenIds.Contains(id)) ?? 0;

            string logMessage = $"[SmokeAPI] Read config: {config} — override_dlc_status: {overrideLocked} locked, {overrideUnlocked} unlocked, {overrideOriginal} original | extra_dlcs: {extraDlcEntries} entries";
            if (notPresent > 0)
                logMessage += $" | {notPresent} game DLCs not present in config — SmokeAPI default_app_status: {defaultAppStatus}";
            ProgramData.Log.Info(logMessage, LogDestination.Unlocker);
            return (enabled, disabled, defaultAppStatus);
        }
        catch (Exception e)
        {
            ProgramData.Log.Error($"[SmokeAPI] Error reading config: {config}", e);
            return (null, null, null);
        }
    }

    /// <summary>Reads a SmokeAPI v4 SmokeAPI.config.json into the same shape as <see cref="SmokeConfig.Read"/>.</summary>
    private static (string defaultAppStatus, Dictionary<string, string> dlcStatus, HashSet<string> extraDlcIds)
        ReadLegacyConfig(string json)
    {
        JObject obj = JObject.Parse(json);
        Dictionary<string, string> dlcStatus = [];
        if (obj["override_dlc_status"] is JObject overrideStatus)
            foreach (JProperty prop in overrideStatus.Properties())
                dlcStatus[prop.Name] = prop.Value.ToString();
        HashSet<string> extraDlcIds = [];
        if (obj["extra_dlcs"] is JObject extraDlcs)
            foreach (JProperty appProp in extraDlcs.Properties())
                if (appProp.Value["dlcs"] is JObject dlcs)
                    extraDlcIds.UnionWith(dlcs.Properties().Select(dlcProp => dlcProp.Name));
        return (obj["default_app_status"]?.ToString() ?? "unlocked", dlcStatus, extraDlcIds);
    }

    internal static void CheckConfig(string directory, Selection selection, InstallForm installForm = null)
    {
        directory.GetSmokeApiComponents(out _, out _, out _, out _, out string old_config, out string config, out _,
            out _, out _);
        HashSet<SelectionDLC> overrideDlc = selection.DLC.Where(dlc => !dlc.Enabled).ToHashSet();
        foreach (SelectionDLC extraDlc in selection.ExtraSelections.SelectMany(extraSelection =>
                     extraSelection.DLC.Where(dlc => !dlc.Enabled)))
            _ = overrideDlc.Add(extraDlc);
        HashSet<SelectionDLC> injectDlc = [];
        if (selection.DLC.Count() > 64)
            foreach (SelectionDLC hiddenDlc in selection.DLC.Where(
                         dlc => dlc.Enabled && dlc.Type is DLCType.SteamHidden))
                _ = injectDlc.Add(hiddenDlc);
        List<KeyValuePair<string, (string name, SortedList<string, SelectionDLC> injectDlc)>> extraApps = [];
        foreach (Selection extraSelection in selection.ExtraSelections.Where(extraSelection =>
                     extraSelection.DLC.Count() > 64))
        {
            SortedList<string, SelectionDLC> extraInjectDlc = new(PlatformIdComparer.String);
            foreach (SelectionDLC extraDlc in extraSelection.DLC.Where(extraDlc =>
                         extraDlc.Enabled && extraDlc.Type is DLCType.SteamHidden))
                extraInjectDlc.Add(extraDlc.Id, extraDlc);
            if (extraInjectDlc.Count > 0)
                extraApps.Add(new(extraSelection.Id, (extraSelection.Name, extraInjectDlc)));
        }

        if (old_config.FileExists())
        {
            old_config.DeleteFile();
            installForm?.UpdateUser($"Deleted old configuration: {Path.GetFileName(old_config)}", LogTextBox.Action,
                false);
            ProgramData.Log.Info($"[SmokeAPI] Deleted old config: {old_config} | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
        }

        if (config.FileExists())
        {
            config.DeleteFile();
            installForm?.UpdateUser($"Deleted unnecessary configuration: {Path.GetFileName(config)}", LogTextBox.Action,
                false);
        }
        ProgramData.Log.Info($"[SmokeAPI] Generating configuration with {overrideDlc.Count} locked DLCs, {injectDlc.Count} injected DLCs | Config: {config} | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
        List<SelectionDLC> lockedDlc = [.. overrideDlc.OrderBy(dlc => dlc.Id, PlatformIdComparer.String)];
        List<(string appId, IEnumerable<SelectionDLC> dlcs)> extraDlcs = [];
        if (injectDlc.Count > 0)
            extraDlcs.Add((selection.Id, injectDlc.OrderBy(dlc => dlc.Id, PlatformIdComparer.String)));
        extraDlcs.AddRange(extraApps.Select(extraApp => (extraApp.Key, (IEnumerable<SelectionDLC>)extraApp.Value.injectDlc.Values)));
        foreach (SelectionDLC dlc in lockedDlc)
            installForm?.UpdateUser($"Added locked DLC to {SmokeConfig.FileName} with appid {dlc.Id} ({dlc.Name})",
                LogTextBox.Action, false);
        foreach (SelectionDLC dlc in extraDlcs.SelectMany(extraApp => extraApp.dlcs))
            installForm?.UpdateUser($"Added extra DLC to {SmokeConfig.FileName} with appid {dlc.Id} ({dlc.Name})",
                LogTextBox.Action, false);
        string defaultStatus = Program.DefaultAppStatus switch
        {
            DefaultAppStatus.Locked => "locked",
            DefaultAppStatus.Original => "original",
            _ => "unlocked"
        };
        config.WriteFile(SmokeConfig.Write(defaultStatus, lockedDlc.Select(dlc => dlc.Id),
                extraDlcs.Select(extraApp => (extraApp.appId, extraApp.dlcs.Select(dlc => (dlc.Id, dlc.Name))))),
            true, installForm, new UTF8Encoding(false));
        ProgramData.Log.Info($"[SmokeAPI] Configuration generated: {config} | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
    }

    private static void DeleteCreamApiComponents(string directory, InstallForm installForm = null)
    {
        directory.GetCreamApiComponents(out _, out _, out _, out _, out string oldConfig);
        if (oldConfig.FileExists())
        {
            oldConfig.DeleteFile();
            installForm?.UpdateUser($"Deleted old CreamAPI configuration: {Path.GetFileName(oldConfig)}",
                LogTextBox.Action, false);
        }
    }

    internal static async Task Uninstall(string directory, InstallForm installForm = null, bool deleteOthers = true)
        => await Task.Run(async () =>
        {
            ProgramData.Log.Info($"[SmokeAPI] Uninstalling from directory: {directory}", LogDestination.Unlocker);
            DeleteCreamApiComponents(directory, installForm);

            directory.GetSmokeApiComponents(out string api32, out string api32_o, out string api64, out string api64_o,
                out string old_config, out string config, out string old_log, out string log, out string cache);
            if (api32_o.FileExists())
            {
                if (api32.FileExists())
                {
                    api32.DeleteFile(true);
                    installForm?.UpdateUser($"Deleted SmokeAPI: {Path.GetFileName(api32)}", LogTextBox.Action, false);
                }

                api32_o.MoveFile(api32!);
                installForm?.UpdateUser(
                    $"Restored Steamworks: {Path.GetFileName(api32_o)} -> {Path.GetFileName(api32)}", LogTextBox.Action,
                    false);
                ProgramData.Log.Info($"[SmokeAPI] Restored original steam_api.dll from backup", LogDestination.Unlocker);
            }

            if (api64_o.FileExists())
            {
                if (api64.FileExists())
                {
                    api64.DeleteFile(true);
                    installForm?.UpdateUser($"Deleted SmokeAPI: {Path.GetFileName(api64)}", LogTextBox.Action, false);
                }

                api64_o.MoveFile(api64!);
                installForm?.UpdateUser(
                    $"Restored Steamworks: {Path.GetFileName(api64_o)} -> {Path.GetFileName(api64)}", LogTextBox.Action,
                    false);
                ProgramData.Log.Info($"[SmokeAPI] Restored original steam_api64.dll from backup", LogDestination.Unlocker);
            }

            if (!deleteOthers)
            {
                ProgramData.Log.Info($"[SmokeAPI] Uninstall completed (partial) for directory: {directory}", LogDestination.Unlocker);
                return;
            }

            if (old_config.FileExists())
            {
                old_config.DeleteFile();
                installForm?.UpdateUser($"Deleted configuration: {Path.GetFileName(old_config)}", LogTextBox.Action,
                    false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted old config: {old_config}", LogDestination.Unlocker);
            }

            if (config.FileExists())
            {
                config.DeleteFile();
                installForm?.UpdateUser($"Deleted configuration: {Path.GetFileName(config)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted config: {config}", LogDestination.Unlocker);
            }

            if (cache.FileExists())
            {
                cache.DeleteFile();
                installForm?.UpdateUser($"Deleted cache: {Path.GetFileName(cache)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted cache: {cache}", LogDestination.Unlocker);
            }

            if (old_log.FileExists())
            {
                old_log.DeleteFile();
                installForm?.UpdateUser($"Deleted log: {Path.GetFileName(old_log)}", LogTextBox.Action, false);
            }

            if (log.FileExists())
            {
                log.DeleteFile();
                installForm?.UpdateUser($"Deleted log: {Path.GetFileName(log)}", LogTextBox.Action, false);
            }

            await CreamAPI.Uninstall(directory, installForm, false);
            ProgramData.Log.Info($"[SmokeAPI] Uninstall completed for directory: {directory}", LogDestination.Unlocker);
        });

    internal static async Task Install(string directory, Selection selection, InstallForm installForm = null,
        bool generateConfig = true)
        => await Task.Run(() =>
        {
            ProgramData.Log.Info($"[SmokeAPI] Installing to directory: {directory} | Game: {selection.Name} ({selection.Id}) | GenerateConfig: {generateConfig}", LogDestination.Unlocker);
            DeleteCreamApiComponents(directory, installForm);

            directory.GetSmokeApiComponents(out string api32, out string api32_o, out string api64, out string api64_o,
                out _, out _, out _, out _, out _);
            if (api32.FileExists() && !api32_o.FileExists())
            {
                api32.MoveFile(api32_o!, true);
                installForm?.UpdateUser($"Renamed Steamworks: {Path.GetFileName(api32)} -> {Path.GetFileName(api32_o)}",
                    LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Backed up steam_api.dll -> steam_api_o.dll", LogDestination.Unlocker);
            }

            if (api32_o.FileExists())
            {
                "SmokeAPI.steam_api.dll".WriteManifestResource(api32);
                installForm?.UpdateUser($"Wrote smoke: {Path.GetFileName(api32)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Wrote 32-bit SmokeAPI DLL", LogDestination.Unlocker);
            }

            if (api64.FileExists() && !api64_o.FileExists())
            {
                api64.MoveFile(api64_o!, true);
                installForm?.UpdateUser($"Renamed Steamworks: {Path.GetFileName(api64)} -> {Path.GetFileName(api64_o)}",
                    LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Backed up steam_api64.dll -> steam_api64_o.dll", LogDestination.Unlocker);
            }

            if (api64_o.FileExists())
            {
                "SmokeAPI.steam_api64.dll".WriteManifestResource(api64);
                installForm?.UpdateUser($"Wrote smoke: {Path.GetFileName(api64)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Wrote 64-bit SmokeAPI DLL", LogDestination.Unlocker);
            }

            if (generateConfig)
            {
                CheckConfig(directory, selection, installForm);
                ProgramData.Log.Info($"[SmokeAPI] Configuration generated | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
            }

            ProgramData.Log.Info($"[SmokeAPI] Install completed for directory: {directory} | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
        });

    internal static async Task ProxyUninstall(string directory, InstallForm installForm = null,
        bool deleteOthers = true)
        => await Task.Run(() =>
        {
            ProgramData.Log.Info($"[SmokeAPI] Proxy uninstall from directory: {directory}", LogDestination.Unlocker);
            foreach (string proxy in directory.GetSmokeApiProxies().Where(proxy =>
                         proxy.FileExists() && (proxy.IsResourceFile(ResourceIdentifier.Steamworks32) ||
                                                proxy.IsResourceFile(ResourceIdentifier.Steamworks64))))
            {
                proxy.DeleteFile(true);
                installForm?.UpdateUser($"Deleted SmokeAPI: {Path.GetFileName(proxy)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted proxy DLL: {proxy}", LogDestination.Unlocker);
            }

            if (!deleteOthers)
            {
                ProgramData.Log.Info($"[SmokeAPI] Proxy uninstall completed (partial) for directory: {directory}", LogDestination.Unlocker);
                return;
            }
            directory.GetSmokeApiComponents(out _, out _, out _, out _, out string old_config, out string config, out _,
            out _, out _);
            if (config.FileExists())
            {
                config.DeleteFile();
                installForm?.UpdateUser($"Deleted configuration: {Path.GetFileName(config)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted config: {config}", LogDestination.Unlocker);
            }
            ProgramData.Log.Info($"[SmokeAPI] Proxy uninstall completed for directory: {directory}", LogDestination.Unlocker);
        });

    internal static async Task ProxyInstall(string directory, BinaryType binaryType, Selection selection,
        InstallForm installForm = null, bool generateConfig = true)
        => await Task.Run(async () =>
        {
            if (binaryType is not (BinaryType.BIT32 or BinaryType.BIT64))
                throw new CustomMessageException("Unable to determine the executable bitness in \"" + directory +
                                                 "\".");
            ProgramData.Log.Info($"[SmokeAPI] Proxy install to directory: {directory} | Proxy: {selection.Proxy ?? Selection.DefaultProxy} | Game: {selection.Name} ({selection.Id}) | GenerateConfig: {generateConfig}", LogDestination.Unlocker);
            await Koaloader.Uninstall(directory, installForm);
            DeleteCreamApiComponents(directory, installForm); // converting from CreamAPI: its config would otherwise outlive it

            string proxy = selection.Proxy ?? Selection.DefaultProxy;
            string path = directory + @"\" + proxy + ".dll";
            foreach (string _path in directory.GetSmokeApiProxies().Where(p =>
                         p != path && p.FileExists() && (p.IsResourceFile(ResourceIdentifier.Steamworks32) ||
                                                        p.IsResourceFile(ResourceIdentifier.Steamworks64))))
            {
                _path.DeleteFile(true);
                installForm?.UpdateUser($"Deleted SmokeAPI: {Path.GetFileName(_path)}", LogTextBox.Action, false);
                ProgramData.Log.Info($"[SmokeAPI] Deleted old proxy DLL: {_path}", LogDestination.Unlocker);
            }

            if (path.FileExists() && !path.IsResourceFile(ResourceIdentifier.Steamworks32) &&
                !path.IsResourceFile(ResourceIdentifier.Steamworks64))
                throw new CustomMessageException("A non-SmokeAPI DLL named " + proxy +
                                                 ".dll already exists in this directory!");
            (binaryType == BinaryType.BIT32 ? "SmokeAPI.steam_api.dll" : "SmokeAPI.steam_api64.dll")
                .WriteManifestResource(path);
            installForm?.UpdateUser(
                $"Wrote {(binaryType == BinaryType.BIT32 ? "32-bit" : "64-bit")} smoke: {Path.GetFileName(path)}",
                LogTextBox.Action, false);
            ProgramData.Log.Info($"[SmokeAPI] Wrote proxy DLL: {path}", LogDestination.Unlocker);

            if (generateConfig)
            {
                CheckConfig(directory, selection, installForm);
                ProgramData.Log.Info($"[SmokeAPI] Configuration generated for proxy install | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
            }

            ProgramData.Log.Info($"[SmokeAPI] Proxy install completed for directory: {directory} | Game: {selection.Name} ({selection.Id})", LogDestination.Unlocker);
        });

    internal static readonly Dictionary<ResourceIdentifier, HashSet<string>> ResourceMD5s = new()
    {
        [ResourceIdentifier.Steamworks32] =
        [
            "B2434578957CBE38BDCE0A671C1262FC", // SmokeAPI v1.0.0
            "973AB1632B747D4BF3B2666F32E34327", // SmokeAPI v1.0.1
            "C7E41F569FC6A347D67D2BFB2BD10F25", // SmokeAPI v1.0.2
            "F9E7D5B248B86D1C2F2F2905A9F37755", // SmokeAPI v1.0.3
            "FD9032CCF73E3A4D7E187F35388BD569", // SmokeAPI v2.0.0-rc01
            "129B68318E0F8F34588F390928DE644E", // SmokeAPI v2.0.0-rc02
            "2A8E5E167BC46B9977BFA77403DDD27F", // SmokeAPI v2.0.0
            "DBD3D6DE020E581BF76A700394D23E6A", // SmokeAPI v2.0.1
            "C8E796DDD74F2C28996EE3F41938565C", // SmokeAPI v2.0.2
            "8B075C6B272A172A014D5C9E60F13DF2", // SmokeAPI v2.0.3
            "A3873569DECAD08962C46E88352E6DB1", // SmokeAPI v2.0.4
            "4A1A823E5CF4FB861DD6BA94539D29C4", // SmokeAPI v2.0.5
            "EC153C0CCE476AFFB2458575930F11E6", // SmokeAPI v3.1.5
            "E833ACE855245D5939EE36FF25D8B4A4", // SmokeAPI v4.0.0
            "A2728FC65BFF3305F43F87CB6E3AE448", // SmokeAPI v4.1.0
            "CA6B8DE96022A70C45E11FF6D0B55857", // SmokeAPI v4.1.1
            "0438477117293DF1EAE1B4D87E8CE084", // SmokeAPI v4.1.2
            "2B2413E3CCDA93C3821711D089129D34", // SmokeAPI v4.1.3
            "F6DAFE73A02CE25C946420A7B1F95647" // smoke v5.0.1 (smoke32.dll)
        ],
        [ResourceIdentifier.Steamworks64] =
        [
            "08713035CAD6F52548FF324D0487B88D", // SmokeAPI v1.0.0
            "D077737B9979D32458AC938A2978FA3C", // SmokeAPI v1.0.1
            "49122A2E2E51CBB0AE5E1D59B280E4CD", // SmokeAPI v1.0.2
            "13F3E9476116F7670E21365A400357AC", // SmokeAPI v1.0.3
            "151D09637E54A6DF281EAC5A9C484616", // SmokeAPI v2.0.0-rc01
            "5AF1282DD4EE194F40944424984BAE8D", // SmokeAPI v2.0.0-rc02
            "88A8CE5F9EB181335BEEF658D73A04B4", // SmokeAPI v2.0.0
            "6C813588FC7E0E3185F2A191615327AF", // SmokeAPI v2.0.1
            "CF9DF2E2EBA002DB98FE37FB1FB08FA8", // SmokeAPI v2.0.2
            "E4DC2AF2B8B77A0C9BF9BFBBAEA11CF7", // SmokeAPI v2.0.3
            "C0DDB49C9BFD3E05CBC1C61D117E93F9", // SmokeAPI v2.0.4
            "F7C3064D5E3C892B168F504C21AC4923", // SmokeAPI v2.0.5
            "5A6712770EC7CE589252706245E62C72", // SmokeAPI v3.1.5
            "22DD39B16D3C10FDB044FDCB1BAE63B8", // SmokeAPI v4.0.0
            "997656BEB55D1D87918D0BF96BD5312F", // SmokeAPI v4.1.0
            "CD628177EC5D6303043E35DB6A83AB30", // SmokeAPI v4.1.1
            "3AC05641AA561C11BE706782B5D3C49D", // SmokeAPI v4.1.2
            "B87E96F9A52D98A957B252CDAB61CBE8", // SmokeAPI v4.1.3
            "F6A2D2B239EF033B4EA02397856164BC" // smoke v5.0.1 (smoke64.dll)
        ]
    };
}