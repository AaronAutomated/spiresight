using System.Text;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Runs;

namespace SpireSight;

/// Draws badges on a CanvasLayer above the game. Nothing in the game is patched:
/// each frame the overlay reads the live screens and game state and repositions its labels.
public static class Overlay
{

    private const double ScanInterval = 0.25;
    private const double ReloadInterval = 2.0;

    private static SceneTree? _tree;
    private static CanvasLayer? _layer;
    private static readonly List<NCardRewardSelectionScreen> RewardScreens = new();
    private static readonly List<NMerchantInventory> Shops = new();
    private static ulong _lastScan, _lastReload;
    private static bool _dumped;

    public static void Install()
    {
        _tree = (SceneTree)Engine.GetMainLoop();
        _tree.ProcessFrame += OnFrame;
        Log.Info("overlay installed");
    }

    private static void OnFrame()
    {
        try
        {
            if (_tree?.Root == null) return;
            EnsureLayer();
            if (_layer == null || !_layer.IsInsideTree()) return;

            var now = Time.GetTicksMsec();
            if (now - _lastScan > ScanInterval * 1000)
            {
                _lastScan = now;
                Scan();
            }
            if (now - _lastReload > ReloadInterval * 1000)
            {
                _lastReload = now;
                Settings.ReloadIfChanged();
                TierData.ReloadIfChanged();
                if (!_dumped && Settings.DumpIds) _dumped = IdDump.TryWrite();
            }

            Views.Begin(_layer);
            if (Settings.ShowTiers) Try("reward badges", AddRewardBadges);
            if (Settings.ShowTiers || Settings.ShowGoldLeft) Try("shop badges", AddShopBadges);
            if (Settings.ShowIncoming) Try("incoming", AddIncoming);
            if (Settings.Preview) Try("preview", AddPreview);
            Views.End();
            Try("screenshot", MaybeScreenshot);
        }
        catch (Exception e)
        {
            Log.Once("frame", e);
        }
    }

    private static void Try(string where, Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Once(where, e); }
    }

    private static void EnsureLayer()
    {
        if (_layer != null && GodotObject.IsInstanceValid(_layer)) return;
        Views.Reset();
        _layer = new CanvasLayer { Layer = 120, Name = "SpireSightOverlay" };
        _tree!.Root.CallDeferred(Node.MethodName.AddChild, _layer);
    }

    // ---- discovery -------------------------------------------------------

    private static void Scan()
    {
        RewardScreens.Clear();
        Shops.Clear();
        Walk(_tree!.Root, 0);
    }

    private static void Walk(Node node, int depth)
    {
        if (depth > 40 || node == _layer) return;
        switch (node)
        {
            case NCardRewardSelectionScreen reward:
                RewardScreens.Add(reward);
                return;
            case NMerchantInventory shop:
                Shops.Add(shop);
                return;
        }
        var count = node.GetChildCount();
        for (var i = 0; i < count; i++) Walk(node.GetChild(i), depth + 1);
    }

    // ---- card rewards ----------------------------------------------------

    private static void AddRewardBadges()
    {
        if (CapstoneOpen()) return;
        foreach (var screen in RewardScreens)
        {
            if (!GodotObject.IsInstanceValid(screen) || !screen.IsVisibleInTree()) continue;
            if (!IsTopOverlay(screen)) continue;
            AddHolderBadges(screen, 0);
        }
    }

    private static void AddHolderBadges(Node node, int depth)
    {
        if (depth > 12) return;
        if (node is NCardHolder holder)
        {
            var card = holder.CardModel;
            if (card != null && holder.IsVisibleInTree())
            {
                var (stats, ratings) = CardInfo(card);
                if (stats != null || ratings.Count > 0)
                {
                    var rect = RectOf(holder.Hitbox, holder);
                    var hovered = rect.HasPoint(holder.GetViewport().GetMousePosition());
                    Views.Stat(new Vector2(rect.Position.X + rect.Size.X / 2, rect.Position.Y - 6), stats, ratings,
                        hovered ? BadgeSize.Detail : BadgeSize.Compact);
                }
            }
            return;
        }
        var count = node.GetChildCount();
        for (var i = 0; i < count; i++) AddHolderBadges(node.GetChild(i), depth + 1);
    }

    // ---- shop ------------------------------------------------------------

    private static void AddShopBadges()
    {
        if (Shops.Count == 0) return;
        // Card removal, rewards and other screens open on top of the shop: no shop badges then.
        if (CapstoneOpen() || OverlayCount() > 0) return;
        var gold = Me()?.Gold;
        foreach (var shop in Shops)
        {
            if (!GodotObject.IsInstanceValid(shop) || !shop.IsVisibleInTree() || !shop.IsOpen) continue;
            var mouse = shop.GetViewport().GetMousePosition();
            foreach (var slot in shop.GetAllSlots())
            {
                if (slot == null || !GodotObject.IsInstanceValid(slot) || !slot.IsVisibleInTree()) continue;
                var entry = slot.Entry;
                if (entry == null || !entry.IsStocked) continue;
                var rect = RectOf(slot.Hitbox, slot);

                if (Settings.ShowTiers)
                {
                    var (stats, ratings) = entry switch
                    {
                        MerchantCardEntry c when c.CreationResult?.Card is { } card => CardInfo(card),
                        MerchantRelicEntry r when r.Model is { } relic => RelicInfo(relic),
                        _ => (null, (IReadOnlyList<Rating>)Array.Empty<Rating>()),
                    };
                    // Shop items sit close together: one-row badges for cards, chip-and-win-rate for everything else.
                    var badgeSize = rect.HasPoint(mouse) ? BadgeSize.Detail
                        : entry is MerchantCardEntry ? BadgeSize.Compact : BadgeSize.Mini;
                    if (stats != null || ratings.Count > 0)
                        Views.Stat(new Vector2(rect.Position.X + rect.Size.X / 2, rect.Position.Y - 6), stats, ratings, badgeSize);
                }

                if (Settings.ShowGoldLeft && gold is { } g && rect.HasPoint(mouse))
                {
                    var left = g - entry.Cost;
                    Views.Gold(new Vector2(rect.Position.X + rect.Size.X / 2, rect.End.Y + 6), left);
                }
            }
        }
    }

    // ---- combat ----------------------------------------------------------

    private static void AddIncoming()
    {
        var combat = CombatManager.Instance;
        if (combat == null || !combat.IsInProgress) return;
        if (CapstoneOpen() || OverlayCount() > 0) return;
        var state = combat.DebugOnlyGetState();
        if (state == null || state.CurrentSide != CombatSide.Player) return;
        var me = LocalContext.GetMe(state);
        if (me?.Creature == null) return;

        var targets = new[] { me.Creature };
        int total = 0, attackers = 0;
        foreach (var enemy in state.Enemies)
        {
            try
            {
                if (enemy == null || !enemy.IsAlive || enemy.Monster == null) continue;
                var move = enemy.Monster.NextMove;
                if (move?.Intents == null) continue;
                var dmg = 0;
                foreach (var intent in move.Intents)
                    if (intent is AttackIntent attack) dmg += attack.GetTotalDamage(targets, enemy);
                if (dmg <= 0) continue;
                total += dmg;
                attackers++;
            }
            catch (Exception e) { Log.Once("intent", e); }
        }
        if (total <= 0) return;

        var size = _tree!.Root.GetVisibleRect().Size;
        Views.Incoming(new Vector2(size.X * Settings.IncomingX, size.Y * Settings.IncomingY),
            total, attackers, me.Creature.Block, me.Creature.CurrentHp);
    }

    // ---- preview and capture ---------------------------------------------

    /// Draws sample badges mid-screen so the look can be checked from the main menu.
    private static void AddPreview()
    {
        var size = _tree!.Root.GetVisibleRect().Size;
        var y = size.Y * 0.45f;
        var none = Array.Empty<Rating>();
        Views.Stat(new Vector2(size.X * 0.20f, y), new StatRow("S", 91, 42.6, 71, 27.8, 50000, 1712, new[] { 74.0, 70.0, 66.0 }, "a10"), none, BadgeSize.Detail);
        Views.Stat(new Vector2(size.X * 0.40f, y), new StatRow("B", 58, 28.9, 34, 27.8, 50000),
            new[] { new Rating("Friend", "A", "", "", "scales late") });
        Views.Stat(new Vector2(size.X * 0.60f, y), new StatRow("F", 22, 21.4, 9, 27.8, 50000), none);
        Views.Stat(new Vector2(size.X * 0.80f, y), null, new[] { new Rating("Mine", "C", "", "", "") });
        Views.Stat(new Vector2(size.X * 0.60f, y - 90), new StatRow("C", 57, 29.9, 33, 27.8, 50000), none);
        Views.Stat(new Vector2(size.X * 0.80f, y - 90), new StatRow("D", 44, 25.8, 34, 27.8, 50000), none);
        Views.Stat(new Vector2(size.X * 0.20f, y - 90), new StatRow("A", 80, 36.8, 16, 27.8, 50000), none, BadgeSize.Compact);
        Views.Stat(new Vector2(size.X * 0.40f, y - 90), new StatRow("D", 44, 25.8, 34, 27.8, 50000), none, BadgeSize.Mini);
        Views.Gold(new Vector2(size.X * 0.30f, y + 40), 143);
        Views.Gold(new Vector2(size.X * 0.50f, y + 40), -27);
        Views.Incoming(new Vector2(size.X * 0.30f, size.Y * 0.62f), 24, 2, 10, 60);
        Views.Incoming(new Vector2(size.X * 0.70f, size.Y * 0.62f), 18, 1, 20, 60);
        Views.Incoming(new Vector2(size.X * 0.50f, size.Y * 0.72f), 71, 3, 5, 40);
    }

    /// If "screenshot.request" exists in the mod folder, saves the game viewport to "screenshot.png" beside it.
    private static void MaybeScreenshot()
    {
        if (Time.GetTicksMsec() - _lastShotCheck < 500) return;
        _lastShotCheck = Time.GetTicksMsec();
        var request = Path.Combine(Paths.ModDir, "screenshot.request");
        if (!File.Exists(request)) return;
        File.Delete(request);
        var image = _tree!.Root.GetTexture().GetImage();
        image.SavePng(Path.Combine(Paths.ModDir, "screenshot.png"));
        Log.Info("screenshot saved");
    }

    private static ulong _lastShotCheck;

    // ---- helpers ---------------------------------------------------------

    private static Player? Me()
    {
        var run = RunManager.Instance;
        if (run == null || !run.IsInProgress) return null;
        return LocalContext.GetMe(run.DebugOnlyGetState());
    }

    private static Rect2 RectOf(Control? preferred, Control fallback) =>
        preferred != null && GodotObject.IsInstanceValid(preferred) ? preferred.GetGlobalRect() : fallback.GetGlobalRect();

    private static string? SafeTitle(CardModel card)
    {
        try { return card.Title; } catch { return null; }
    }

    private static string? SafeTitle(RelicModel relic)
    {
        try { return relic.Title.GetFormattedText(); } catch { return null; }
    }

    private static string? CharacterId()
    {
        try { return Me()?.Character?.Id?.Entry; } catch { return null; }
    }

    private static (StatRow?, IReadOnlyList<Rating>) CardInfo(CardModel card)
    {
        var id = card.Id?.Entry;
        var upgraded = false;
        try { upgraded = card.IsUpgraded; } catch { /* treat as base card */ }
        return (CodexStats.Get("cards", CharacterId(), id, upgraded), TierData.Lookup(id, SafeTitle(card)));
    }

    private static (StatRow?, IReadOnlyList<Rating>) RelicInfo(RelicModel relic)
    {
        var id = relic.Id?.Entry;
        return (CodexStats.Get("relics", CharacterId(), id, false), TierData.Lookup(id, SafeTitle(relic)));
    }

    public static Color TierColor(string tier)
    {
        var t = tier.Trim().ToUpperInvariant();
        if (t.Length == 0) return new Color(0.55f, 0.58f, 0.65f);
        return t[0] switch
        {
            'S' => new Color(1.00f, 0.76f, 0.05f), // gold
            'A' => new Color(0.13f, 0.78f, 0.33f), // green
            'B' => new Color(0.16f, 0.52f, 1.00f), // blue
            'C' => new Color(0.60f, 0.40f, 0.95f), // purple
            'D' => new Color(1.00f, 0.50f, 0.10f), // orange
            'E' or 'F' => new Color(0.92f, 0.18f, 0.22f), // red
            _ => new Color(0.55f, 0.58f, 0.65f),
        };
    }

    // ---- screen stacking ---------------------------------------------------

    /// True when a full-screen view (deck, map, settings and the like) is covering the room.
    private static bool CapstoneOpen()
    {
        try { return MegaCrit.Sts2.Core.Nodes.Screens.Capstones.NCapstoneContainer.Instance?.InUse == true; }
        catch { return false; }
    }

    /// Number of overlay screens (rewards, card selection, card removal ...) stacked over the room.
    private static int OverlayCount()
    {
        try { return MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance?.ScreenCount ?? 0; }
        catch { return 0; }
    }

    private static bool IsTopOverlay(object screen)
    {
        try
        {
            var stack = MegaCrit.Sts2.Core.Nodes.Screens.Overlays.NOverlayStack.Instance;
            return stack == null || ReferenceEquals(stack.Peek(), screen);
        }
        catch { return true; }
    }
}

/// Writes the game's card and relic ids next to the tier lists, as a starting point for building lists.
public static class IdDump
{
    public static bool TryWrite()
    {
        try
        {
            var dir = Paths.TierDir;
            Directory.CreateDirectory(dir);

            var cards = new StringBuilder("id,name,pool,rarity,type\n");
            var n = 0;
            foreach (var card in ModelDb.AllCards)
            {
                try
                {
                    cards.Append(Csv(card.Id.Entry)).Append(',').Append(Csv(card.Title)).Append(',')
                        .Append(Csv(Safe(() => card.Pool.Title))).Append(',')
                        .Append(card.Rarity).Append(',').Append(card.Type).Append('\n');
                    n++;
                }
                catch { /* skip odd entries */ }
            }
            if (n == 0) return false;
            File.WriteAllText(Path.Combine(dir, "card_ids.csv"), cards.ToString());

            var relics = new StringBuilder("id,name,rarity\n");
            foreach (var relic in ModelDb.AllRelics)
            {
                try
                {
                    relics.Append(Csv(relic.Id.Entry)).Append(',').Append(Csv(relic.Title.GetFormattedText())).Append(',')
                        .Append(relic.Rarity).Append('\n');
                }
                catch { /* skip odd entries */ }
            }
            File.WriteAllText(Path.Combine(dir, "relic_ids.csv"), relics.ToString());
            Log.Info($"wrote card_ids.csv ({n} cards) and relic_ids.csv to {dir}");
            return true;
        }
        catch (Exception e)
        {
            Log.Once("id dump", e);
            return false;
        }
    }

    private static string Safe(Func<string> f)
    {
        try { return f(); } catch { return ""; }
    }

    private static string Csv(string? s)
    {
        s ??= "";
        return s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
