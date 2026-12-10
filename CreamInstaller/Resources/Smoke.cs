using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CreamInstaller.Utility;
using Newtonsoft.Json;

namespace CreamInstaller.Resources;

/// <summary>
/// smoke is not shipped inside CreamInstaller. The embedded smoke.pin.json names one acidicoala/smoke release; the
/// smoke-pin workflow only moves it after verifying the release's attestation and that its config format is
/// unchanged. The release zip is downloaded once and every DLL is checked against the pinned SHA-256 before use.
/// </summary>
internal static class Smoke
{
    internal sealed class PinData
    {
        [JsonProperty("version")] public string Version { get; set; }
        [JsonProperty("zip_url")] public string ZipUrl { get; set; }
        [JsonProperty("zip_sha256")] public string ZipSha256 { get; set; }
        [JsonProperty("smoke32_sha256")] public string Smoke32Sha256 { get; set; }
        [JsonProperty("smoke64_sha256")] public string Smoke64Sha256 { get; set; }
        [JsonProperty("known_builds")] public List<KnownBuild> KnownBuilds { get; set; } = [];
    }

    internal sealed class KnownBuild
    {
        [JsonProperty("version")] public string Version { get; set; }
        [JsonProperty("smoke32_md5")] public string Smoke32Md5 { get; set; }
        [JsonProperty("smoke64_md5")] public string Smoke64Md5 { get; set; }
    }

    internal static readonly PinData Pin = LoadPin();

    private static readonly SemaphoreSlim DownloadGate = new(1, 1);

    private static string CacheDirectory => ProgramData.DirectoryPath + @"\smoke\" + Pin.Version;

    private static string CachePath(bool is64) => CacheDirectory + (is64 ? @"\smoke64.dll" : @"\smoke32.dll");

    private static string ExpectedSha256(bool is64) => is64 ? Pin.Smoke64Sha256 : Pin.Smoke32Sha256;

    /// <summary>MD5s of every smoke build any pin has named, for detecting installs (SmokeAPI.ResourceMD5s).</summary>
    internal static IEnumerable<string> KnownMd5s(bool is64)
        => Pin.KnownBuilds.Select(build => is64 ? build.Smoke64Md5 : build.Smoke32Md5);

    /// <summary>MD5s of the pinned build: an installed smoke DLL that matches neither is outdated.</summary>
    internal static IEnumerable<string> PinnedMd5s
        => Pin.KnownBuilds.Where(build => build.Version == Pin.Version)
            .SelectMany(build => new[] { build.Smoke32Md5, build.Smoke64Md5 });

    private static PinData LoadPin()
    {
        using Stream stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream("CreamInstaller.Resources.smoke.pin.json");
        using StreamReader reader = new(stream!);
        return JsonConvert.DeserializeObject<PinData>(reader.ReadToEnd());
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static bool IsCached(bool is64)
        => CachePath(is64).ReadFileBytes() is { } bytes && Sha256(bytes) == ExpectedSha256(is64);

    /// <summary>Downloads and verifies the pinned smoke release unless a verified copy is already cached.</summary>
    internal static async Task EnsureDownloaded()
    {
        if (IsCached(false) && IsCached(true))
            return;
        await DownloadGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (IsCached(false) && IsCached(true))
                return;
            ProgramData.Log.Info($"[smoke] Downloading {Pin.ZipUrl}", LogDestination.Unlocker);
            byte[] zip;
            try
            {
                zip = await HttpClientManager.HttpClient.GetByteArrayAsync(Pin.ZipUrl).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                throw new CustomMessageException(
                    $"Couldn't download smoke {Pin.Version} from GitHub ({e.Message}). Check your connection, or switch the unlocker toggle to CreamAPI.");
            }
            if (Sha256(zip) != Pin.ZipSha256)
                throw new CustomMessageException(
                    $"The downloaded smoke {Pin.Version} zip does not match its pinned SHA-256, so it was not used.");
            using ZipArchive archive = new(new MemoryStream(zip), ZipArchiveMode.Read);
            foreach (bool is64 in new[] { false, true })
            {
                string name = is64 ? "smoke64.dll" : "smoke32.dll";
                ZipArchiveEntry entry = archive.Entries.SingleOrDefault(e => e.FullName == name)
                                        ?? throw new CustomMessageException($"smoke {Pin.Version} has no {name}.");
                using MemoryStream dll = new();
                await using (Stream entryStream = entry.Open())
                    await entryStream.CopyToAsync(dll).ConfigureAwait(false);
                if (Sha256(dll.ToArray()) != ExpectedSha256(is64))
                    throw new CustomMessageException(
                        $"{name} in smoke {Pin.Version} does not match its pinned SHA-256, so it was not used.");
                if (!dll.ToArray().WriteResource(CachePath(is64)))
                    throw new CustomMessageException($"Couldn't save {name} to {CacheDirectory}.");
            }
            ProgramData.Log.Info($"[smoke] Cached verified {Pin.Version} in {CacheDirectory}", LogDestination.Unlocker);
        }
        finally
        {
            _ = DownloadGate.Release();
        }
    }

    /// <summary>Writes the pinned, verified smoke DLL to <paramref name="path"/>; called from install worker threads.</summary>
    internal static void Write(string path, bool is64)
    {
        EnsureDownloaded().GetAwaiter().GetResult();
        // Re-check what is copied into the game: the cache sits in a user-writable folder.
        byte[] dll = CachePath(is64).ReadFileBytes(true);
        if (dll is null || Sha256(dll) != ExpectedSha256(is64))
            throw new CustomMessageException($"The cached smoke {Pin.Version} DLL changed after it was verified, so it was not used.");
        if (!dll.WriteResource(path))
            throw new CustomMessageException($"Couldn't write smoke to {path}.");
    }
}
