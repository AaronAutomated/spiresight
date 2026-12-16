using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace SpireSight;

[ModInitializer(nameof(Initialize))]
public static class SpireSightMod
{
    public static void Initialize()
    {
        try
        {
            Log.Info($"loading from {Paths.ModDir}");
            Settings.Load();
            TierData.Load();
            Overlay.Install();
        }
        catch (Exception e)
        {
            Log.Error("init failed", e);
        }
    }
}

public static class Log
{
    private static readonly HashSet<string> Seen = new();

    public static void Info(string msg) => GD.Print($"[SpireSight] {msg}");

    public static void Error(string where, Exception e) => GD.PrintErr($"[SpireSight] {where}: {e}");

    /// Logs an error the first time it happens at a given place, so a per-frame failure cannot flood the log.
    public static void Once(string where, Exception e)
    {
        if (Seen.Add(where + e.GetType().Name)) Error(where, e);
    }
}

public static class Paths
{
    private static string? _modDir;

    public static string ModDir => _modDir ??= Resolve();

    public static string TierDir => Path.Combine(ModDir, "tierlists");

    public static string SettingsFile => Path.Combine(ModDir, "spiresight.conf");

    private static string Resolve()
    {
        var asm = Assembly.GetExecutingAssembly();
        try
        {
            if (!string.IsNullOrEmpty(asm.Location))
            {
                var dir = Path.GetDirectoryName(asm.Location);
                if (!string.IsNullOrEmpty(dir)) return dir;
            }
        }
        catch { /* fall through */ }

        try
        {
            foreach (var mod in ModManager.Mods)
            {
                if (mod.manifest?.id != "SpireSight" && !(mod.assemblies?.Contains(asm) ?? false)) continue;
                if (Directory.Exists(mod.path)) return mod.path;
                var dir = Path.GetDirectoryName(mod.path);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) return dir;
            }
        }
        catch { /* fall through */ }

        return Path.Combine(OS.GetExecutablePath().GetBaseDir(), "mods", "SpireSight");
    }
}

public static class Settings
{
    public static bool ShowTiers = true;
    public static bool ShowIncoming = true;
    public static bool ShowGoldLeft = true;
    public static bool DumpIds = true;
    public static float IncomingX = 0.5f;
    public static float IncomingY = 0.17f;
    public static float Scale = 1f;
    public static bool Preview;
    public static bool StatsEnabled = true;
    public static string StatsBracket = "all";
    public static double StatsRefreshHours = 24;

    private static DateTime _stamp;

    public static void Load()
    {
        var file = Paths.SettingsFile;
        if (!File.Exists(file)) return;
        _stamp = File.GetLastWriteTimeUtc(file);
        foreach (var raw in File.ReadAllLines(file))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var eq = line.IndexOf('=');
            if (eq < 0) continue;
            var key = line[..eq].Trim().ToLowerInvariant();
            var val = line[(eq + 1)..].Trim();
            switch (key)
            {
                case "show_tiers": ShowTiers = Bool(val, ShowTiers); break;
                case "show_incoming": ShowIncoming = Bool(val, ShowIncoming); break;
                case "show_gold_left": ShowGoldLeft = Bool(val, ShowGoldLeft); break;
                case "dump_ids": DumpIds = Bool(val, DumpIds); break;
                case "incoming_x": IncomingX = Num(val, IncomingX); break;
                case "incoming_y": IncomingY = Num(val, IncomingY); break;
                case "scale": Scale = Math.Clamp(Num(val, Scale), 0.5f, 3f); break;
                case "preview": Preview = Bool(val, Preview); break;
                case "stats_enabled": StatsEnabled = Bool(val, StatsEnabled); break;
                case "stats_bracket": if (val.Length > 0) StatsBracket = val.ToLowerInvariant(); break;
                case "stats_refresh_hours": StatsRefreshHours = Math.Max(1, Num(val, (float)StatsRefreshHours)); break;
            }
        }
    }

    public static void ReloadIfChanged()
    {
        try
        {
            var file = Paths.SettingsFile;
            if (File.Exists(file) && File.GetLastWriteTimeUtc(file) != _stamp) Load();
        }
        catch (Exception e) { Log.Once("settings reload", e); }
    }

    private static bool Bool(string v, bool fallback) => bool.TryParse(v, out var b) ? b : fallback;

    private static float Num(string v, float fallback) =>
        float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : fallback;
}
