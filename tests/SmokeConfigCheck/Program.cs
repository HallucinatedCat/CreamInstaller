using System;
using System.IO;
using System.Linq;
using System.Text;
using CreamInstaller.Resources;

static void Check(bool ok, string what)
{
    if (!ok)
        throw new InvalidOperationException("FAILED: " + what);
}

string zon = SmokeConfig.Write("locked", ["300", "100", "100", "x", "4294967296"],
[
    ("480", [("200", "Plain"), ("201", "Quote \" back\\slash\ttab\nnewline \u0001 ünï 🎮"), ("bad", "skipped")]),
    ("999", [("bad", "only invalid ids")]),
    ("1000", [("1001", "Second app")])
]);
Check(!zon.Contains('\r'), "LF line endings only");
Check(!zon.Contains("4294967296") && !zon.Contains("bad") && !zon.Contains(".app_id = 999"),
    "non-u32 ids and empty apps are dropped");
Check(zon.Contains(".{ .id = 300, .status = .locked }") && zon.Split(".id = 100,").Length == 2, "locked ids, deduplicated");
Check(zon.Contains(@"""Quote \"" back\\slash\ttab\nnewline \x01 ünï 🎮"""), "Zig string escaping");

(string defaultStatus, var dlcStatus, var extraIds) = SmokeConfig.Read(zon);
Check(defaultStatus == "locked", "default status round-trips");
Check(dlcStatus.Count == 2 && dlcStatus["100"] == "locked" && dlcStatus["300"] == "locked", "overrides round-trip");
Check(extraIds.SetEquals(["200", "201", "1001"]), "extra dlc ids round-trip (and .app_id is not an id)");

// hand-edited config: comments, other field order, braces inside names, app overrides not mistaken for DLC ones
(defaultStatus, dlcStatus, extraIds) = SmokeConfig.Read("""
    .{
        // .default_app_status = .locked,
        .override_app_status = .{ .{ .id = 1, .status = .locked } },
        .override_dlc_status = .{ .{ .status = .unlocked, .id = 7 } }, // trailing comment .{ .id = 8 }
        .extra_dlcs = .{ .{ .app_id = 2, .dlcs = .{ .{ .id = 9, .name = "a } .id = 10 {" } } } },
    }
    """);
Check(defaultStatus == "unlocked", "commented-out default is ignored");
Check(dlcStatus.Count == 1 && dlcStatus["7"] == "unlocked", "dlc overrides only, any field order");
Check(extraIds.SetEquals(["9"]), "braces and ids inside strings are ignored");

string empty = SmokeConfig.Write("original", [], []);
Check(SmokeConfig.Read(empty).defaultAppStatus == "original", "empty config");
if (args.Length > 0) // writes samples for tests/SmokeConfigCheck/smoke_parse_test.zig, which parses them like smoke does
{
    File.WriteAllText(Path.Combine(args[0], "full.zon"), zon, new UTF8Encoding(false));
    File.WriteAllText(Path.Combine(args[0], "empty.zon"), empty, new UTF8Encoding(false));
}
Console.WriteLine("SmokeConfig checks passed");
