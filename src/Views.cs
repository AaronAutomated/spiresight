using Godot;

namespace SpireSight;

/// Full: shield, win rate, delta, pick bar, personal ratings. Compact: one row (shield, win rate, delta).
/// Mini: shield and win rate only, for items packed closely together.
/// Detail: Full plus a facts table (score, rating, pick rate by act, sample), shown while the item is hovered.
public enum BadgeSize { Full, Compact, Mini, Detail }

/// Pooled badge widgets built from stock Godot nodes. Each frame the overlay calls Begin,
/// places the badges it needs, then End hides whatever was not used.
public static class Views
{
    private static readonly Color Ink = new(0.06f, 0.07f, 0.10f, 0.93f);
    private static readonly Color Dim = new(0.62f, 0.66f, 0.74f);
    private static readonly Color Light = new(0.95f, 0.96f, 0.98f);
    private static readonly Color Good = new(0.36f, 0.88f, 0.52f);
    private static readonly Color Bad = new(1f, 0.40f, 0.38f);
    private static readonly Color Warn = new(1f, 0.72f, 0.30f);
    private static readonly Color GoldColor = new(1f, 0.80f, 0.22f);
    private static readonly Color Track = new(1f, 1f, 1f, 0.14f);
    private const float BarWidth = 40f;

    private static CanvasLayer? _layer;
    private static readonly List<StatView> Stats = new();
    private static readonly List<GoldView> Golds = new();
    private static readonly List<IncomingView> Incomings = new();
    private static int _stat, _gold, _incoming;

    public static void Reset()
    {
        Stats.Clear();
        Golds.Clear();
        Incomings.Clear();
    }

    public static void Begin(CanvasLayer layer)
    {
        _layer = layer;
        _stat = _gold = _incoming = 0;
    }

    public static void End()
    {
        for (var i = _stat; i < Stats.Count; i++) Stats[i].Root.Visible = false;
        for (var i = _gold; i < Golds.Count; i++) Golds[i].Root.Visible = false;
        for (var i = _incoming; i < Incomings.Count; i++) Incomings[i].Root.Visible = false;
    }

    /// Rating badge, bottom-centre anchored (sits just above a card or shop item).
    public static void Stat(Vector2 anchor, StatRow? stats, IReadOnlyList<Rating> ratings, BadgeSize size = BadgeSize.Full)
    {
        if (_stat == Stats.Count) Stats.Add(new StatView(_layer!));
        Stats[_stat++].Show(anchor, stats, ratings, size);
    }

    /// Gold-after-purchase pill, top-centre anchored (sits just below a shop item).
    public static void Gold(Vector2 anchor, int left)
    {
        if (_gold == Golds.Count) Golds.Add(new GoldView(_layer!));
        Golds[_gold++].Show(anchor, left);
    }

    /// Incoming-damage bar, top-centre anchored.
    public static void Incoming(Vector2 anchor, int total, int attackers, int block, int hp)
    {
        if (_incoming == Incomings.Count) Incomings.Add(new IncomingView(_layer!));
        Incomings[_incoming++].Show(anchor, total, attackers, block, hp);
    }

    // ---- building blocks ---------------------------------------------------

    private static StyleBoxFlat Box(Color bg, int radius, int border = 0, int padX = 0, int padY = 0)
    {
        var s = new StyleBoxFlat
        {
            BgColor = bg,
            ContentMarginLeft = padX,
            ContentMarginRight = padX,
            ContentMarginTop = padY,
            ContentMarginBottom = padY,
            AntiAliasing = true,
        };
        s.SetCornerRadiusAll(radius);
        s.SetBorderWidthAll(border);
        return s;
    }

    private static PanelContainer Panel(StyleBoxFlat style)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", style);
        return p;
    }

    private static Label Text(int size, Color color, string text = "")
    {
        var l = new Label
        {
            Text = text,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }

    private static T Row<T>(int separation) where T : BoxContainer, new()
    {
        var b = new T { MouseFilter = Control.MouseFilterEnum.Ignore };
        b.AddThemeConstantOverride("separation", separation);
        return b;
    }

    private static void Tint(Label label, Color color) => label.AddThemeColorOverride("font_color", color);

    private static void SetText(Label label, string text)
    {
        if (label.Text != text) label.Text = text;
    }

    private static string Whole(double value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0");

    private static void Place(Control root, Vector2 anchor, bool above)
    {
        root.Visible = true;
        // Sized for a 1100-line screen; follows the game's resolution so badges keep their size relative to cards.
        var scale = Settings.Scale * MathF.Max(0.7f, root.GetViewportRect().Size.Y / 1100f);
        root.Scale = new Vector2(scale, scale);
        root.ResetSize();
        var size = root.GetCombinedMinimumSize() * scale;
        var x = anchor.X - size.X / 2;
        var y = above ? anchor.Y - size.Y : anchor.Y;
        root.Position = new Vector2(MathF.Max(6, x), MathF.Max(6, y));
    }

    private static PanelContainer Shell(CanvasLayer layer, out StyleBoxFlat frame, int radius, int padX, int padY)
    {
        frame = Box(Ink, radius, 2, padX, padY);
        frame.ShadowColor = new Color(0, 0, 0, 0.5f);
        frame.ShadowSize = 5;
        frame.ShadowOffset = new Vector2(0, 2);
        var root = Panel(frame);
        root.Visible = false;
        layer.AddChild(root);
        return root;
    }

    // ---- shield emblem -----------------------------------------------------

    /// A crest-shaped emblem in the tier colour: dark rim, solid fill, pale inner ring, letter on top.
    private sealed class Shield
    {
        // Outline of the crest in unit coordinates, clockwise from the top peak.
        private static readonly Vector2[] Unit =
        {
            new(0.50f, 0.00f), new(0.76f, 0.11f), new(1.00f, 0.06f), new(1.00f, 0.52f),
            new(0.93f, 0.72f), new(0.76f, 0.88f), new(0.50f, 1.00f), new(0.24f, 0.88f),
            new(0.07f, 0.72f), new(0.00f, 0.52f), new(0.00f, 0.06f), new(0.24f, 0.11f),
        };

        public readonly Control Root;
        private readonly Polygon2D _rim, _fill, _sheen;
        private readonly Line2D _ring;
        private readonly Label _letter;
        private Vector2 _size;

        public Shield()
        {
            Root = new Control
            {
                MouseFilter = Control.MouseFilterEnum.Ignore,
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            };
            _rim = new Polygon2D { Color = new Color(0.02f, 0.02f, 0.04f), Antialiased = true };
            _fill = new Polygon2D { Antialiased = true };
            _sheen = new Polygon2D { Color = new Color(1, 1, 1, 0.16f), Antialiased = true };
            _ring = new Line2D { Width = 1.2f, DefaultColor = new Color(1, 1, 1, 0.55f), Closed = true, Antialiased = true };
            _letter = Text(16, Colors.White);
            _letter.HorizontalAlignment = HorizontalAlignment.Center;
            _letter.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
            _letter.AddThemeConstantOverride("outline_size", 5);
            Root.AddChild(_rim);
            Root.AddChild(_fill);
            Root.AddChild(_sheen);
            Root.AddChild(_ring);
            Root.AddChild(_letter);
        }

        public void Set(string tier, Color color, float width, float height, int fontSize)
        {
            var size = new Vector2(width, height);
            if (size != _size)
            {
                _size = size;
                Root.CustomMinimumSize = size;
                _rim.Polygon = Outline(size, -1.6f);
                _fill.Polygon = Outline(size, 0f);
                _ring.Points = Outline(size, 2.6f);
                // Upper part of the crest only, for a slight top-lit look.
                var upper = Outline(size, 0f);
                _sheen.Polygon = new[] { upper[10], upper[11], upper[0], upper[1], upper[2],
                    new Vector2(width, height * 0.34f), new Vector2(0, height * 0.34f) };
                _letter.Position = new Vector2(0, -height * 0.05f);
                _letter.Size = size;
                _letter.AddThemeFontSizeOverride("font_size", fontSize);
            }
            _fill.Color = color;
            SetText(_letter, tier.Length > 0 ? tier : "?");
        }

        private static Vector2[] Outline(Vector2 size, float inset)
        {
            var centre = size / 2;
            var shrink = 1f - 2f * inset / MathF.Min(size.X, size.Y);
            var points = new Vector2[Unit.Length];
            for (var i = 0; i < Unit.Length; i++)
                points[i] = centre + (Unit[i] * size - centre) * shrink;
            return points;
        }
    }

    // ---- rating badge ------------------------------------------------------

    private sealed class StatView
    {
        public readonly PanelContainer Root;
        private readonly StyleBoxFlat _frame, _deltaStyle, _fillStyle;
        private readonly Shield _shield = new();
        private readonly Label _win, _delta, _pick;
        private readonly Control _statsColumn, _fill, _pickRow;
        private readonly PanelContainer _deltaPill;
        private readonly List<(HBoxContainer Row, Label Source, Label Tier, Label Note)> _extras = new();
        private readonly VBoxContainer _body;
        private readonly GridContainer _facts;
        private readonly Label[] _factValues = new Label[4];
        private static readonly string[] FactNames = { "SCORE", "RATING", "PICK BY ACT", "SAMPLE" };

        public StatView(CanvasLayer layer)
        {
            Root = Shell(layer, out _frame, 9, 6, 4);
            _body = Row<VBoxContainer>(3);
            Root.AddChild(_body);

            var main = Row<HBoxContainer>(7);
            _body.AddChild(main);
            main.AddChild(_shield.Root);

            var column = Row<VBoxContainer>(1);
            column.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _statsColumn = column;
            main.AddChild(column);

            var winRow = Row<HBoxContainer>(5);
            _win = Text(15, Light);
            winRow.AddChild(_win);
            _deltaStyle = Box(Colors.White, 6, 0, 4, 0);
            _deltaPill = Panel(_deltaStyle);
            _deltaPill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _delta = Text(10, Light);
            _deltaPill.AddChild(_delta);
            winRow.AddChild(_deltaPill);
            column.AddChild(winRow);

            var pickRow = Row<HBoxContainer>(4);
            pickRow.AddChild(Text(8, Dim, "PICK"));
            var track = new Panel
            {
                CustomMinimumSize = new Vector2(BarWidth, 4),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            track.AddThemeStyleboxOverride("panel", Box(Track, 2));
            _fillStyle = Box(Colors.White, 2);
            var fill = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
            fill.AddThemeStyleboxOverride("panel", _fillStyle);
            track.AddChild(fill);
            _fill = fill;
            pickRow.AddChild(track);
            _pick = Text(10, Light);
            pickRow.AddChild(_pick);
            column.AddChild(pickRow);
            _pickRow = pickRow;

            _facts = new GridContainer { Columns = 2, MouseFilter = Control.MouseFilterEnum.Ignore };
            _facts.AddThemeConstantOverride("h_separation", 10);
            _facts.AddThemeConstantOverride("v_separation", 0);
            for (var i = 0; i < FactNames.Length; i++)
            {
                _facts.AddChild(Text(8, Dim, FactNames[i]));
                _factValues[i] = Text(10, Light);
                _facts.AddChild(_factValues[i]);
            }
            _body.AddChild(_facts);
        }

        public void Show(Vector2 anchor, StatRow? stats, IReadOnlyList<Rating> ratings, BadgeSize size)
        {
            var detail = size == BadgeSize.Detail;
            var full = size == BadgeSize.Full || detail;
            if (!full && stats != null) ratings = Array.Empty<Rating>();
            _facts.Visible = detail && stats != null;

            // With community stats the shield shows their tier; otherwise it shows the first personal rating.
            var tier = stats?.Tier ?? (ratings.Count > 0 ? ratings[0].Tier : "");
            var color = Overlay.TierColor(tier);
            _frame.BorderColor = color;
            if (full) _shield.Set(tier, color, 30, 34, 17);
            else _shield.Set(tier, color, 23, 26, 13);

            _statsColumn.Visible = stats != null;
            _pickRow.Visible = full;
            _deltaPill.Visible = size != BadgeSize.Mini;
            _win.AddThemeFontSizeOverride("font_size", full ? 15 : 13);
            if (stats != null)
            {
                SetText(_win, Whole(stats.WinRate) + "%");
                var delta = stats.WinRate - stats.Baseline;
                var deltaColor = delta >= 0 ? Good : Bad;
                SetText(_delta, (delta >= 0 ? "▲" : "▼") + Whole(Math.Abs(delta)));
                Tint(_delta, deltaColor);
                _deltaStyle.BgColor = new Color(deltaColor.R, deltaColor.G, deltaColor.B, 0.2f);
                SetText(_pick, Whole(stats.PickRate) + "%");
                _fillStyle.BgColor = color;
                _fill.Position = Vector2.Zero;
                _fill.Size = new Vector2(BarWidth * (float)Math.Clamp(stats.PickRate / 100.0, 0.04, 1.0), 4);
                if (detail)
                {
                    SetText(_factValues[0], Whole(stats.Score) + " / 100");
                    SetText(_factValues[1], stats.Elo > 0 ? Whole(stats.Elo) : "–");
                    SetText(_factValues[2], stats.PickByAct is { Length: > 0 } acts
                        ? string.Join(" · ", acts.Select(a => Whole(a) + "%")) : "–");
                    SetText(_factValues[3], Count(stats.Picks) + " picks" + (stats.Bracket.Length > 0 ? " · " + stats.Bracket.ToUpperInvariant() : ""));
                }
            }

            // Personal tier-list rows. Without community stats the first rating is already on the shield,
            // so its row carries just the source and note.
            for (var i = 0; i < Math.Max(_extras.Count, ratings.Count); i++)
            {
                if (i >= _extras.Count) _extras.Add(NewExtra());
                var e = _extras[i];
                e.Row.Visible = i < ratings.Count;
                if (i >= ratings.Count) continue;
                var r = ratings[i];
                var onShield = stats == null && i == 0;
                SetText(e.Source, r.Source.ToUpperInvariant());
                SetText(e.Tier, onShield ? "" : r.Tier);
                e.Tier.Visible = !onShield;
                Tint(e.Tier, Overlay.TierColor(r.Tier));
                SetText(e.Note, r.Note);
                e.Note.Visible = r.Note.Length > 0;
            }

            if (detail) Root.MoveToFront();
            Place(Root, anchor, above: true);
        }

        private static string Count(long n) =>
            n >= 1_000_000 ? (n / 1_000_000.0).ToString("0.#") + "M" : n >= 1000 ? (n / 1000.0).ToString("0.#") + "k" : n.ToString();

        private (HBoxContainer, Label, Label, Label) NewExtra()
        {
            var row = Row<HBoxContainer>(4);
            var source = Text(8, Dim);
            var tier = Text(11, Light);
            var note = Text(9, Dim);
            row.AddChild(source);
            row.AddChild(tier);
            row.AddChild(note);
            _body.AddChild(row);
            return (row, source, tier, note);
        }
    }

    // ---- gold pill ---------------------------------------------------------

    private sealed class GoldView
    {
        public readonly PanelContainer Root;
        private readonly StyleBoxFlat _frame, _coin;
        private readonly Label _amount, _caption;

        public GoldView(CanvasLayer layer)
        {
            Root = Shell(layer, out _frame, 11, 9, 3);
            var row = Row<HBoxContainer>(5);
            Root.AddChild(row);
            _coin = Box(GoldColor, 5);
            var coin = new Panel
            {
                CustomMinimumSize = new Vector2(10, 10),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            coin.AddThemeStyleboxOverride("panel", _coin);
            row.AddChild(coin);
            _amount = Text(13, Light);
            row.AddChild(_amount);
            _caption = Text(8, Dim);
            row.AddChild(_caption);
        }

        public void Show(Vector2 anchor, int left)
        {
            var color = left >= 0 ? GoldColor : Bad;
            _frame.BorderColor = color;
            _coin.BgColor = color;
            SetText(_amount, Math.Abs(left).ToString());
            Tint(_amount, left >= 0 ? Light : Bad);
            SetText(_caption, left >= 0 ? "LEFT" : "SHORT");
            Place(Root, anchor, above: false);
        }
    }

    // ---- incoming damage ---------------------------------------------------

    private sealed class IncomingView
    {
        public readonly PanelContainer Root;
        private readonly StyleBoxFlat _frame, _statusStyle;
        private readonly Label _total, _from, _block, _take, _status;

        public IncomingView(CanvasLayer layer)
        {
            Root = Shell(layer, out _frame, 11, 10, 4);
            var row = Row<HBoxContainer>(9);
            Root.AddChild(row);

            var head = Row<VBoxContainer>(-3);
            head.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            head.AddChild(Text(8, Dim, "INCOMING"));
            _from = Text(8, Dim);
            head.AddChild(_from);
            row.AddChild(head);

            _total = Text(22, Light);
            row.AddChild(_total);

            row.AddChild(new ColorRect
            {
                Color = new Color(1, 1, 1, 0.16f),
                CustomMinimumSize = new Vector2(1, 22),
                SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            });
            row.AddChild(Group("BLOCK", out _block));
            row.AddChild(Group("TAKE", out _take));

            _statusStyle = Box(Colors.White, 7, 0, 7, 2);
            var pill = Panel(_statusStyle);
            pill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            _status = Text(9, new Color(0.06f, 0.06f, 0.08f));
            pill.AddChild(_status);
            row.AddChild(pill);
        }

        private static Control Group(string caption, out Label value)
        {
            var box = Row<VBoxContainer>(-4);
            box.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var cap = Text(8, Dim, caption);
            cap.HorizontalAlignment = HorizontalAlignment.Center;
            value = Text(14, Light);
            value.HorizontalAlignment = HorizontalAlignment.Center;
            box.AddChild(cap);
            box.AddChild(value);
            return box;
        }

        public void Show(Vector2 anchor, int total, int attackers, int block, int hp)
        {
            var taken = Math.Max(0, total - block);
            var lethal = taken >= hp;
            var color = taken == 0 ? Good : lethal ? Bad : Warn;

            _frame.BorderColor = color;
            SetText(_total, total.ToString());
            Tint(_total, color);
            SetText(_from, attackers > 1 ? $"{attackers} ATTACKERS" : "THIS TURN");
            SetText(_block, block.ToString());
            SetText(_take, taken.ToString());
            Tint(_take, color);

            _statusStyle.BgColor = color;
            SetText(_status, taken == 0 ? "BLOCKED" : lethal ? "LETHAL" : $"HP {hp} → {hp - taken}");
            Place(Root, anchor, above: false);
        }
    }
}
