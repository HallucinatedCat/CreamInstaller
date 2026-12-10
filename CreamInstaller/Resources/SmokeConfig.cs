using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CreamInstaller.Resources;

/// <summary>
/// Writes and reads the subset of smoke's <c>smoke.config.zon</c> that CreamInstaller manages.
/// smoke parses it with Zig's std.zon in strict mode: an unknown field, a non-u32 id or a syntax error makes
/// smoke ignore the whole file and unlock everything, so only smoke's own fields are written, ids are
/// normalized to u32 and lines end in LF.
/// </summary>
internal static class SmokeConfig
{
    internal const string FileName = "smoke.config.zon";
    internal static readonly string[] Statuses = ["unlocked", "locked", "original"];

    internal static string Write(string defaultAppStatus, IEnumerable<string> lockedDlcIds,
        IEnumerable<(string appId, IEnumerable<(string id, string name)> dlcs)> extraDlcs)
    {
        if (!Statuses.Contains(defaultAppStatus))
            throw new ArgumentException("Unknown app status: " + defaultAppStatus, nameof(defaultAppStatus));
        List<uint> locked = lockedDlcIds.Select(ParseId).OfType<uint>().Distinct().ToList();
        List<(uint appId, List<(uint id, string name)> dlcs)> apps = extraDlcs
            .Select(app => (appId: ParseId(app.appId), dlcs: app.dlcs
                .Select(dlc => (id: ParseId(dlc.id), dlc.name)).Where(dlc => dlc.id is not null)
                .Select(dlc => (dlc.id!.Value, dlc.name)).ToList()))
            .Where(app => app.appId is not null && app.dlcs.Count > 0)
            .Select(app => (app.appId!.Value, app.dlcs)).ToList();

        StringBuilder zon = new();
        _ = zon.Append(".{\n");
        _ = zon.Append("    .version = 4,\n");
        _ = zon.Append("    .logging = false,\n");
        _ = zon.Append("    .default_app_status = .").Append(defaultAppStatus).Append(",\n");
        _ = zon.Append("    .override_app_status = .{},\n");
        if (locked.Count == 0)
            _ = zon.Append("    .override_dlc_status = .{},\n");
        else
        {
            _ = zon.Append("    .override_dlc_status = .{\n");
            foreach (uint id in locked)
                _ = zon.Append(CultureInfo.InvariantCulture, $"        .{{ .id = {id}, .status = .locked }},\n");
            _ = zon.Append("    },\n");
        }

        _ = zon.Append("    .auto_inject_inventory = true,\n");
        _ = zon.Append("    .extra_inventory_items = .{},\n");
        if (apps.Count == 0)
            _ = zon.Append("    .extra_dlcs = .{},\n");
        else
        {
            _ = zon.Append("    .extra_dlcs = .{\n");
            foreach ((uint appId, List<(uint id, string name)> dlcs) in apps)
            {
                _ = zon.Append(CultureInfo.InvariantCulture, $"        .{{ .app_id = {appId}, .dlcs = .{{\n");
                foreach ((uint id, string name) in dlcs)
                    _ = zon.Append(CultureInfo.InvariantCulture, $"            .{{ .id = {id}, .name = {Quote(name)} }},\n");
                _ = zon.Append("        } },\n");
            }

            _ = zon.Append("    },\n");
        }

        return zon.Append("}\n").ToString();
    }

    /// <summary>Returns the default status, per-DLC override statuses and the ids listed under extra_dlcs.</summary>
    internal static (string defaultAppStatus, Dictionary<string, string> dlcStatus, HashSet<string> extraDlcIds)
        Read(string zon)
    {
        string code = StripCommentsAndStrings(zon);
        Match defaultStatus = Regex.Match(code, @"\.default_app_status\s*=\s*\.(\w+)");
        Dictionary<string, string> dlcStatus = [];
        foreach (Match entry in Regex.Matches(Section(code, "override_dlc_status"), @"\.\{([^{}]*)\}"))
        {
            Match id = Regex.Match(entry.Groups[1].Value, @"\.id\s*=\s*(\d+)");
            Match status = Regex.Match(entry.Groups[1].Value, @"\.status\s*=\s*\.(\w+)");
            if (id.Success && status.Success)
                dlcStatus[id.Groups[1].Value] = status.Groups[1].Value;
        }

        HashSet<string> extraDlcIds = Regex.Matches(Section(code, "extra_dlcs"), @"\.id\s*=\s*(\d+)")
            .Select(match => match.Groups[1].Value).ToHashSet();
        return (defaultStatus.Success ? defaultStatus.Groups[1].Value : "unlocked", dlcStatus, extraDlcIds);
    }

    private static uint? ParseId(string id)
        => uint.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out uint value) ? value : null;

    private static string Quote(string text)
    {
        StringBuilder quoted = new("\"");
        foreach (char c in text ?? "")
            _ = c switch
            {
                '\\' => quoted.Append(@"\\"),
                '"' => quoted.Append("\\\""),
                '\n' => quoted.Append(@"\n"),
                '\r' => quoted.Append(@"\r"),
                '\t' => quoted.Append(@"\t"),
                < ' ' or '\x7f' => quoted.Append(CultureInfo.InvariantCulture, $"\\x{(int)c:x2}"),
                _ => quoted.Append(c)
            };
        return quoted.Append('"').ToString();
    }

    /// <summary>Drops // comments and empties string literals so braces and dots are structural only.</summary>
    private static string StripCommentsAndStrings(string zon)
    {
        StringBuilder code = new(zon.Length);
        for (int i = 0; i < zon.Length; i++)
            if (zon[i] == '/' && i + 1 < zon.Length && zon[i + 1] == '/')
            {
                while (i < zon.Length && zon[i] != '\n')
                    i++;
                _ = code.Append('\n');
            }
            else if (zon[i] == '"')
            {
                i++;
                while (i < zon.Length && zon[i] != '"' && zon[i] != '\n')
                    i += zon[i] == '\\' ? 2 : 1;
                _ = code.Append("\"\"");
            }
            else
                _ = code.Append(zon[i]);
        return code.ToString();
    }

    private static string Section(string code, string field)
    {
        Match start = Regex.Match(code, @"\." + field + @"\s*=\s*\.\{");
        if (!start.Success)
            return "";
        int depth = 1, from = start.Index + start.Length;
        for (int i = from; i < code.Length; i++)
            if (code[i] == '{')
                depth++;
            else if (code[i] == '}' && --depth == 0)
                return code[from..i];
        return "";
    }
}
