using System.Collections.Concurrent;
using System.Text.Json;

namespace SpireSight;

public sealed record StatRow(string Tier, double Score, double WinRate, double PickRate, double Baseline, long Picks,
    double Elo = 0, double[]? PickByAct = null, string Bracket = "");

/// Community statistics from the Spire Codex public API (https://spire-codex.com/developers).
/// Tables are fetched in the background, cached on disk and refreshed about once a day,
/// so the overlay makes only a handful of requests per day.
public static class CodexStats
{
    private const long MinCharacterPicks = 1000;
    private const string BaseUrl = "https://spire-codex.com/api/runs/metrics/";

    private sealed class Table
    {
        public Dictionary<string, StatRow> Rows = new();
        public DateTime LoadedUtc;
    }

    private static readonly ConcurrentDictionary<string, Table> Tables = new();
    private static readonly ConcurrentDictionary<string, DateTime> NextAttempt = new();
    private static readonly HttpClient Http = CreateClient();

    public static string DataThrough { get; private set; } = "";

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SpireSight-mod/0.1");
        return c;
    }

    /// type is "cards" or "relics". character is the game's character id (e.g. IRONCLAD) or null for all characters.
    public static StatRow? Get(string type, string? character, string? id, bool upgraded)
    {
        if (!Settings.StatsEnabled || string.IsNullOrEmpty(id)) return null;
        var norm = TierData.Normalize(id);
        var global = Find(Ensure(type, ""), norm, upgraded);
        if (string.IsNullOrEmpty(character)) return global;
        var own = Find(Ensure(type, character.ToUpperInvariant()), norm, upgraded);
        if (own == null) return global;
        // Off-class cards have tiny per-character samples; the all-character row is more trustworthy there.
        if (own.Picks < MinCharacterPicks && global != null && global.Picks > own.Picks) return global;
        return own;
    }

    private static StatRow? Find(Table? table, string norm, bool upgraded)
    {
        if (table == null) return null;
        if (upgraded && table.Rows.TryGetValue(norm + "+", out var up)) return up;
        return table.Rows.TryGetValue(norm, out var row) ? row : null;
    }

    private static Table? Ensure(string type, string character)
    {
        var bracket = Settings.StatsBracket;
        var key = $"{type}_{bracket}_{(character.Length == 0 ? "all" : character)}";
        Tables.TryGetValue(key, out var table);
        var stale = table == null || DateTime.UtcNow - table.LoadedUtc > TimeSpan.FromHours(Settings.StatsRefreshHours);
        if (stale && (!NextAttempt.TryGetValue(key, out var next) || DateTime.UtcNow >= next))
        {
            // One attempt at a time per table; back off for ten minutes whatever the outcome.
            NextAttempt[key] = DateTime.UtcNow.AddMinutes(10);
            _ = Task.Run(() => LoadAsync(key, type, bracket, character));
        }
        return table;
    }

    private static async Task LoadAsync(string key, string type, string bracket, string character)
    {
        try
        {
            var dir = Path.Combine(Paths.ModDir, "cache");
            Directory.CreateDirectory(dir);
            // Not ".json": the game treats every .json under mods/ as a mod manifest.
            var file = Path.Combine(dir, key + ".dat");

            var maxAge = TimeSpan.FromHours(Settings.StatsRefreshHours);
            if (File.Exists(file) && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < maxAge)
            {
                Tables[key] = Parse(await File.ReadAllTextAsync(file), File.GetLastWriteTimeUtc(file));
                return;
            }

            var url = $"{BaseUrl}{type}?bracket={Uri.EscapeDataString(bracket)}";
            if (character.Length > 0) url += $"&character={Uri.EscapeDataString(character)}";
            try
            {
                var body = await Http.GetStringAsync(url);
                var table = Parse(body, DateTime.UtcNow);
                if (table.Rows.Count > 0)
                {
                    await File.WriteAllTextAsync(file, body);
                    Tables[key] = table;
                    Log.Info($"stats: {key} loaded, {table.Rows.Count} rows, data through {DataThrough}");
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Once("stats fetch " + key, e);
            }

            // Offline or the service is down: an old cache is better than nothing.
            if (File.Exists(file) && !Tables.ContainsKey(key))
                Tables[key] = Parse(await File.ReadAllTextAsync(file), DateTime.UtcNow - maxAge + TimeSpan.FromMinutes(30));
        }
        catch (Exception e)
        {
            Log.Once("stats load " + key, e);
        }
    }

    private static Table Parse(string json, DateTime loadedUtc)
    {
        var table = new Table { LoadedUtc = loadedUtc };
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var baseline = Num(root, "baseline_win_rate");
        var bracket = root.TryGetProperty("bracket", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() ?? "" : "";
        if (root.TryGetProperty("data_through", out var through) && through.ValueKind == JsonValueKind.String)
            DataThrough = through.GetString() ?? "";
        if (!root.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array) return table;

        foreach (var r in rows.EnumerateArray())
        {
            if (!r.TryGetProperty("id", out var idEl) || idEl.ValueKind != JsonValueKind.String) continue;
            var key = TierData.Normalize(idEl.GetString() ?? "");
            if (key.Length == 0) continue;
            if (r.TryGetProperty("upgraded", out var up) && up.ValueKind == JsonValueKind.True) key += "+";
            var tier = r.TryGetProperty("tier", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() ?? "" : "";
            double[]? byAct = null;
            if (r.TryGetProperty("pick_rate_by_act", out var acts) && acts.ValueKind == JsonValueKind.Array)
                byAct = acts.EnumerateArray().Select(a => a.ValueKind == JsonValueKind.Number ? a.GetDouble() : 0).ToArray();
            table.Rows[key] = new StatRow(tier, Num(r, "score"), Num(r, "win_rate"), Num(r, "pick_rate"), baseline,
                (long)Num(r, "picks"), Num(r, "elo"), byAct, bracket);
        }
        return table;
    }

    private static double Num(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
}
