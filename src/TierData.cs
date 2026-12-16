using System.Text;

namespace SpireSight;

public sealed record Rating(string Source, string Tier, string Pick, string Win, string Note);

/// Tier lists and stats loaded from every *.csv in the mod's tierlists folder.
/// Rows are keyed by game id or English name; lookups ignore case, spaces and punctuation.
public static class TierData
{
    private static Dictionary<string, List<Rating>> _byKey = new();
    private static string _fingerprint = "";

    public static int Count => _byKey.Count;

    public static void Load()
    {
        var map = new Dictionary<string, List<Rating>>();
        var dir = Paths.TierDir;
        if (Directory.Exists(dir))
        {
            foreach (var file in Directory.GetFiles(dir, "*.csv").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileName(file);
                if (name is "card_ids.csv" or "relic_ids.csv") continue;
                try { LoadFile(file, map); }
                catch (Exception e) { Log.Error($"reading {name}", e); }
            }
        }
        _byKey = map;
        _fingerprint = Fingerprint();
        Log.Info($"tier data: {map.Count} entries from {dir}");
    }

    public static void ReloadIfChanged()
    {
        try
        {
            if (Fingerprint() != _fingerprint) Load();
        }
        catch (Exception e) { Log.Once("tier reload", e); }
    }

    public static IReadOnlyList<Rating> Lookup(params string?[] keys)
    {
        foreach (var k in keys)
        {
            if (string.IsNullOrEmpty(k)) continue;
            if (_byKey.TryGetValue(Normalize(k), out var list)) return list;
        }
        return Array.Empty<Rating>();
    }

    public static string Normalize(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
            if (char.IsLetterOrDigit(c)) sb.Append(char.ToUpperInvariant(c));
        return sb.ToString();
    }

    private static string Fingerprint()
    {
        var dir = Paths.TierDir;
        if (!Directory.Exists(dir)) return "";
        var sb = new StringBuilder();
        foreach (var f in Directory.GetFiles(dir, "*.csv").OrderBy(f => f, StringComparer.Ordinal))
            sb.Append(f).Append('|').Append(File.GetLastWriteTimeUtc(f).Ticks).Append(';');
        return sb.ToString();
    }

    private static void LoadFile(string file, Dictionary<string, List<Rating>> map)
    {
        var source = Path.GetFileNameWithoutExtension(file);
        int idCol = 0, tierCol = 1, pickCol = 2, winCol = 3, noteCol = 4;
        var headerSeen = false;

        foreach (var raw in File.ReadAllLines(file))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line[0] == '#')
            {
                var body = line.TrimStart('#').Trim();
                if (body.StartsWith("source:", StringComparison.OrdinalIgnoreCase))
                    source = body["source:".Length..].Trim();
                continue;
            }

            var cells = SplitCsv(line);
            if (!headerSeen)
            {
                headerSeen = true;
                var lower = cells.Select(c => c.Trim().ToLowerInvariant()).ToList();
                if (lower.Contains("tier"))
                {
                    idCol = FirstIndex(lower, "id", "name", "card", "relic");
                    tierCol = lower.IndexOf("tier");
                    pickCol = FirstIndex(lower, "pick", "pick_rate", "pickrate", "pick%");
                    winCol = FirstIndex(lower, "win", "win_rate", "winrate", "win%");
                    noteCol = FirstIndex(lower, "note", "notes", "comment");
                    if (idCol < 0) idCol = 0;
                    continue;
                }
            }

            var id = Cell(cells, idCol);
            if (id.Length == 0) continue;
            var rating = new Rating(source, Cell(cells, tierCol), Cell(cells, pickCol), Cell(cells, winCol), Cell(cells, noteCol));
            var key = Normalize(id);
            if (key.Length == 0) continue;
            if (!map.TryGetValue(key, out var list)) map[key] = list = new List<Rating>();
            list.RemoveAll(r => r.Source == source);
            list.Add(rating);
        }
    }

    private static int FirstIndex(List<string> header, params string[] names)
    {
        foreach (var n in names)
        {
            var i = header.IndexOf(n);
            if (i >= 0) return i;
        }
        return -1;
    }

    private static string Cell(List<string> cells, int i) => i >= 0 && i < cells.Count ? cells[i].Trim() : "";

    private static List<string> SplitCsv(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }
}
