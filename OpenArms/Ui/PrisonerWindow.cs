using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Network;
using OpenArms.Overseeing;
using OpenArms.Prisoners;
using OpenArms.Strength;

namespace OpenArms.Ui;

/// <summary>
/// The Prisoners window (docs/open-arms.md "Prisoners window"), opened from a base's town panel line: the Overview tab lists every desk of the base
/// with its cages, captives and their state, moves a cage to another desk and opens a desk; Work and income ranks the slaves' work hours of the last
/// 30 days by job and sums the money slaves earned; Volatility shows the captives' mood day by day. It reads only the published views and changes
/// the world only through commands.
/// </summary>
public sealed class PrisonerWindow
{
    #region Window

    /// <summary>
    /// The window's size, pixels.
    /// </summary>
    public const float Width = 1300, Height = 700;

    /// <summary>
    /// Where the body starts below the window's top, the margin and the gap.
    /// </summary>
    const float BodyTop = 100, Margin = 12, Gap = 8;

    /// <summary>
    /// A row's height and a button's.
    /// </summary>
    const float RowHeight = 28, ButtonHeight = 30;

    /// <summary>
    /// The tabs.
    /// </summary>
    public enum Tab : byte
    {
        /// <summary>
        /// The desks and their cages.
        /// </summary>
        Overview,

        /// <summary>
        /// Work hours by job and money earned.
        /// </summary>
        Work,

        /// <summary>
        /// The captives' mood by day.
        /// </summary>
        Volatility,
    }

    readonly Func<OpenArmsView> _view;
    readonly Func<PrisonerView> _records;
    readonly ModContext _context;
    readonly Action<string> _openDesk;
    readonly GameDatabase? _data;
    DeskStyles _styles = null!;

    /// <summary>
    /// The bars' styles: calm and restless.
    /// </summary>
    string _calm = "", _restless = "";

    /// <summary>
    /// Whether the window is open, the base it shows (outpost number), its owner and its name.
    /// </summary>
    bool _open;

    int _town, _owner;
    string _name = "";

    /// <summary>
    /// The tab shown.
    /// </summary>
    Tab _tab;

    /// <summary>
    /// The cage whose Move list is open, null while it is closed.
    /// </summary>
    string? _moving;

    /// <summary>
    /// The window over the desks' and the records' views; <paramref name="openDesk"/> opens a desk's own window.
    /// </summary>
    public PrisonerWindow(Func<OpenArmsView> view, Func<PrisonerView> records, ModContext context, Action<string> openDesk)
    {
        _view = view;
        _records = records;
        _context = context;
        _openDesk = openDesk;
        _data = context.Data;
    }

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>
    /// The tab shown.
    /// </summary>
    public Tab Shown => _tab;

    /// <summary>
    /// Whether the window shows base <paramref name="town"/>.
    /// </summary>
    public bool Shows(int town) => _open && _town == town;

    /// <summary>
    /// Opens the window on a base, or closes it when it already shows it.
    /// </summary>
    public void Toggle(int town, int owner, string name)
    {
        _open = !Shows(town);
        (_town, _owner, _name) = (town, owner, name);
        _moving = null;
    }

    /// <summary>
    /// Closes the window.
    /// </summary>
    public void Close()
    {
        _open = false;
        _moving = null;
    }

    /// <summary>
    /// Registers the styles, the action and the control, and puts the window in the HUD's overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        _styles = DeskStyles.Register(registration, Dispatch);
        _calm = registration.RegisterStyle("bar-calm", new UiStyle { Background = new Vector4(0.55f, 0.75f, 0.45f, 1) });
        _restless = registration.RegisterStyle("bar-restless", new UiStyle { Background = new Vector4(0.9f, 0.4f, 0.35f, 1) });
        string control = registration.RegisterControl("prisoners", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 9);
    }

    /// <summary>
    /// Queues a command for the world, at the tick now.
    /// </summary>
    void Send(SimCommand command) => _context.Enqueue(command with { Tick = _context.Tick });

    #endregion

    #region Frame

    /// <summary>
    /// The overlay layer the window is drawn on: Popup, over the HUD and the game's windows, so its own controls take the clicks on it (on the
    /// default HUD layer the Meitou HUD's panels under it took them first).
    /// </summary>
    public const UiOverlayLayer WindowLayer = UiOverlayLayer.Popup;

    /// <summary>
    /// The window's node this frame: hidden while closed.
    /// </summary>
    UiNode Window(UiFrameContext frame)
    {
        if (!_open) return new UiNode("openarms-prisoners-window") { Visible = false };

        var kit = new DeskKit(_styles);
        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(-Height / 2, 0.5f));
        var window = new UiNode("openarms-prisoners-window") { Placement = placement, Style = _styles.Window, Layer = WindowLayer };
        var history = _records().Towns.GetValueOrDefault(_town);
        Header(window, kit, history);
        var desks = DesksOf(_view(), history);
        FightersLine(window, kit, desks);
        switch (_tab)
        {
            case Tab.Overview: Overview(window, kit, desks); break;
            case Tab.Work: WorkTab(window, kit, history); break;
            default: VolatilityTab(window, kit, history); break;
        }

        if (_moving is { } cage) MoveList(window, kit, desks, cage);
        return window;
    }

    /// <summary>
    /// The title, the base's counts, the tabs and the close button.
    /// </summary>
    void Header(UiNode window, DeskKit kit, TownHistory? history)
    {
        window.Children.Add(kit.Label(ModText.Format("Prisoners: {1}", _name), Margin, 12, 560, 30, _styles.Title));
        if (history is not null) window.Children.Add(kit.Label(Counts(history.Held, history.Restless), 580, 12, 480, 30, _styles.Head));
        window.Children.Add(kit.Button("×", DeskKit.Args("close"), Width - Margin - 34, 12, 34, 30));

        float tab = 220;
        TabButton(window, kit, Tab.Overview, ModText.Mark("Overview"), Margin);
        TabButton(window, kit, Tab.Work, ModText.Mark("Work and income"), Margin + tab + Gap);
        TabButton(window, kit, Tab.Volatility, ModText.Mark("Volatility trends"), Margin + (tab + Gap) * 2);
    }

    /// <summary>
    /// The base's owner's fighters right of the tabs, while a desk measured them (<see cref="DeskView.Fighters"/>).
    /// </summary>
    void FightersLine(UiNode window, DeskKit kit, List<DeskView> desks)
    {
        if (Fighters(desks) is not { } fighters) return;

        const float left = Margin + (220 + Gap) * 3;
        window.Children.Add(kit.Label(DeskWindow.FightersText(fighters), left, 52, Width - Margin - left, ButtonHeight, _styles.Hint,
            ModText.Get(DeskWindow.PointsTip)));
    }

    /// <summary>
    /// The fighters of the first of <paramref name="desks"/> that measured them (a base's desks are one faction's), or null.
    /// </summary>
    public static FactionNumbers? Fighters(IEnumerable<DeskView> desks) => desks.Select(d => d.Fighters).OfType<FactionNumbers>().FirstOrDefault();

    /// <summary>
    /// One tab's button: the shown one is disabled.
    /// </summary>
    void TabButton(UiNode window, DeskKit kit, Tab tab, string caption, float left) =>
        window.Children.Add(kit.Button(caption, DeskKit.Args("tab", ((int)tab).ToString()), left, 52, 220, ButtonHeight, _tab != tab));

    /// <summary>
    /// The base's counts: captives held and restless slaves.
    /// </summary>
    public static string Counts(int held, int restless) => ModText.Format("{1} held, {2} restless", held, restless);

    /// <summary>
    /// The base's desks as their windows show them, in the order the records list them; desks not yet read left out.
    /// </summary>
    public static List<DeskView> DesksOf(OpenArmsView view, TownHistory? history) =>
        history is null ? [] : [.. history.Desks.Select(view.Desks.GetValueOrDefault).OfType<DeskView>()];

    #endregion

    #region Overview

    /// <summary>
    /// The columns' left edges and widths: cage, captive, enslaved, bounty, strength, status, volatility, resistance, move.
    /// </summary>
    static readonly (float Left, float Width)[] Columns =
        [(8, 190), (206, 190), (404, 90), (502, 110), (620, 110), (738, 182), (928, 100), (1036, 100), (1144, 110)];

    /// <summary>
    /// Every desk of the base with its cages, then the cages of the base no desk runs, in a scrolling list.
    /// </summary>
    void Overview(UiNode window, DeskKit kit, List<DeskView> desks)
    {
        var scroll = new UiNode("openarms-prisoners-overview-" + _town, UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(Width - Margin * 2, Height - BodyTop - Margin, Left: Margin, Top: BodyTop),
            ScrollStep = RowHeight * 3,
        };
        if (desks.Count == 0) scroll.Children.Add(kit.Label(ModText.Mark("No overseer desk in this base yet."), 8, 0, 600, RowHeight, _styles.Hint));

        float top = 0;
        foreach (var desk in desks) top = DeskSection(scroll, kit, desk, desks, top) + Gap * 2;
        Unrun(scroll, kit, desks, top);
        window.Children.Add(scroll);
    }

    /// <summary>
    /// One desk: its name, overseer and Open desk button, the column heads, and a row per cage; the top below it.
    /// </summary>
    float DeskSection(UiNode scroll, DeskKit kit, DeskView desk, List<DeskView> desks, float top)
    {
        string overseer = desk.Overseer.Length > 0 ? ModText.Format("Overseer: {1}", desk.Overseer) : ModText.Get("No overseer");
        scroll.Children.Add(kit.Label(ModText.Format("{1} ({2} of {3} cages)", desk.Name, desk.Pens.Count, Desk.MaxPens), 8, top, 420, RowHeight + 2, _styles.Title));
        scroll.Children.Add(kit.Label(overseer, 440, top, 420, RowHeight + 2, desk.Overseer.Length > 0 ? _styles.Head : _styles.Bad));
        scroll.Children.Add(kit.Button(ModText.Mark("Open desk"), DeskKit.Args("desk", desk.Site), Columns[^1].Left, top, Columns[^1].Width, ButtonHeight));
        top += RowHeight + 6;
        if (desk.Pens.Count == 0) return Row(scroll, kit, top, [ModText.Get("This desk runs no cage yet.")], _styles.Hint);

        top = Row(scroll, kit, top, Heads(), _styles.Hint);
        foreach (var pen in desk.Pens) top = PenRow(scroll, kit, desk, pen, desks, top);
        return top;
    }

    /// <summary>
    /// The column heads.
    /// </summary>
    static string[] Heads() =>
    [
        ModText.Get("Cage"), ModText.Get("Captive"), ModText.Get("Enslaved"), ModText.Get(ModText.Mark("Bounty")), ModText.Get(ModText.Mark("Strength")),
        ModText.Get("Status"), ModText.Get("Volatility"), ModText.Get("Resistance"),
    ];

    /// <summary>
    /// One cage's row, with its Move button when another desk of the base could take it; the top below it.
    /// </summary>
    float PenRow(UiNode scroll, DeskKit kit, DeskView desk, PenView pen, List<DeskView> desks, float top)
    {
        var cells = PenCells(pen);
        Row(scroll, kit, top, cells, null, PenTips(pen, desk.Fighters));
        bool movable = Targets(desks, desk.Site, pen.Cage).Any();
        string tip = movable ? ModText.Get(MoveTip) : ModText.Get(NoMoveTip);
        scroll.Children.Add(kit.Button(ModText.Mark("Move"), DeskKit.Args("move-open", pen.Cage), Columns[^1].Left, top, Columns[^1].Width, RowHeight - 2,
            movable, tip));
        return top + RowHeight;
    }

    /// <summary>
    /// A cage's cells' tooltips: the bounty cell's lists each faction's bounty (<see cref="DeskWindow.BountyTip"/>), the strength cell's the
    /// desk's <paramref name="fighters"/> and the refusal chance (<see cref="DeskWindow.StrengthTip"/>).
    /// </summary>
    public static string[] PenTips(PenView pen, FactionNumbers? fighters = null) =>
    [
        "", "", "", pen.Slave.Length == 0 ? "" : DeskWindow.BountyTip(pen), pen.Strength is { } s ? DeskWindow.StrengthTip(fighters, s) : "", "", "", "",
    ];

    /// <summary>
    /// A cage's bounty cell: the bounties on its captive added up, none, or empty for an empty cage.
    /// </summary>
    public static string BountyCell(PenView pen) => pen.Slave.Length == 0
        ? ""
        : pen.Bounties.Count == 0 ? ModText.Get("none") : ModText.Format("c.{1}", pen.Bounties.Sum(b => b.Amount));

    /// <summary>
    /// A cage's strength cell: its captive's points, with its refusal chance while the check is on; empty without a captive.
    /// </summary>
    public static string StrengthCell(PenView pen) => pen.Strength switch
    {
        null => "",
        { Refusal: { } refusal } s => ModText.Format("{1} ({2}%)", CaptivePanel.Whole(s.Points), CaptivePanel.Whole(refusal)),
        var s => CaptivePanel.Whole(s.Points),
    };

    /// <summary>
    /// A cage's cells: its name, the captive, enslaved, bounty, strength, status, volatility (a slave's only) and resistance.
    /// </summary>
    public static string[] PenCells(PenView pen)
    {
        string captive = pen.Slave.Length > 0 ? pen.Slave : ModText.Get("nobody");
        string enslaved = pen.Slave.Length == 0 ? "" : ModText.Get(pen.Enslaved ? "yes" : "no");
        string volatility = pen.Enslaved && pen.Numbers is { } n ? n.Volatility.ToString("0") : "";
        string resistance = pen.Slave.Length > 0 && pen.Numbers is { } m ? m.Resistance.ToString("0") : "";
        return [pen.Name, captive, enslaved, BountyCell(pen), StrengthCell(pen), DeskViews.Shown(pen.Status), volatility, resistance];
    }

    /// <summary>
    /// The cages of the base no desk runs, each with the button that gives it to a desk; nothing when every cage is run.
    /// </summary>
    void Unrun(UiNode scroll, DeskKit kit, List<DeskView> desks, float top)
    {
        var free = FreeCages(desks);
        if (free.Count == 0) return;

        scroll.Children.Add(kit.Label(ModText.Mark("Cages no desk runs"), 8, top, 600, RowHeight + 2, _styles.Title));
        top += RowHeight + 6;
        foreach (var cage in free)
        {
            string occupant = cage.Occupant.Length > 0 ? cage.Occupant : ModText.Get("nobody");
            Row(scroll, kit, top, [cage.Name, occupant], null);
            scroll.Children.Add(kit.Button(ModText.Mark("Give to desk"), DeskKit.Args("move-open", cage.Id), Columns[^1].Left, top, Columns[^1].Width,
                RowHeight - 2, Targets(desks, "", cage.Id).Any(), ModText.Get(MoveTip)));
            top += RowHeight;
        }
    }

    /// <summary>
    /// The cages in reach of the base's desks that none of them runs, each once, by name.
    /// </summary>
    public static List<CageChoice> FreeCages(IReadOnlyList<DeskView> desks)
    {
        var run = desks.SelectMany(d => d.Pens).Select(p => p.Cage).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. desks.SelectMany(d => d.Cages)
                .Where(c => c.Desk.Length == 0 && !run.Contains(c.Id))
                .DistinctBy(c => c.Id)
                .OrderBy(c => c.Name, StringComparer.CurrentCulture),
        ];
    }

    /// <summary>
    /// The desks of the base a cage could move to: not <paramref name="from"/>, in reach of the cage (its cage picker lists it) and with room.
    /// </summary>
    public static IEnumerable<DeskView> Targets(IReadOnlyList<DeskView> desks, string from, string cage) =>
        desks.Where(d => d.Site != from && d.Pens.Count < Desk.MaxPens && d.Cages.Any(c => c.Id == cage));

    /// <summary>
    /// The Move list over the window: a button per desk the cage can go to.
    /// </summary>
    void MoveList(UiNode window, DeskKit kit, List<DeskView> desks, string cage)
    {
        string from = desks.FirstOrDefault(d => d.Pens.Any(p => p.Cage == cage))?.Site ?? "";
        var targets = Targets(desks, from, cage).ToList();
        float width = 460, height = 64 + Math.Max(1, targets.Count) * (ButtonHeight + 4) + ButtonHeight + Margin;
        var box = kit.Box((Width - width) / 2, (Height - height) / 2, width, height, _styles.Tile);
        box.Children.Add(kit.Label(ModText.Mark("Move this cage to"), Margin, 12, width - Margin * 2, 30, _styles.Title));
        float top = 52;
        foreach (var desk in targets)
        {
            string caption = ModText.Format("{1} ({2} of {3} cages)", desk.Name, desk.Pens.Count, Desk.MaxPens);
            box.Children.Add(kit.Button(caption, DeskKit.Args("move", cage, desk.Site), Margin, top, width - Margin * 2, ButtonHeight));
            top += ButtonHeight + 4;
        }

        if (targets.Count == 0) top = Row(box, kit, top, [ModText.Get(NoMoveTip)], _styles.Hint);
        box.Children.Add(kit.Button(ModText.Mark("Cancel"), DeskKit.Args("move-close"), Margin, top + 8, width - Margin * 2, ButtonHeight));
        window.Children.Add(box);
    }

    static readonly string MoveTip = ModText.Mark("Hands this cage to another desk of this base, with its slave's settings. A full desk takes no more.");
    static readonly string NoMoveTip = ModText.Mark("No other desk of this base has room for it or can reach it.");

    #endregion

    #region Work and income

    /// <summary>
    /// The hours the base's slaves worked at each job over the kept days, most first, and the money its owner's slaves earned.
    /// </summary>
    void WorkTab(UiNode window, DeskKit kit, TownHistory? history)
    {
        float left = Width * 0.58f;
        window.Children.Add(kit.Label(ModText.Format("Hours worked by job, last {1} days", PrisonerRecords.KeptDays), Margin, BodyTop, left - Margin * 2, RowHeight + 2,
            _styles.Title));
        var jobs = history?.Jobs ?? [];
        if (jobs.Count == 0) window.Children.Add(kit.Label(ModText.Mark("No work booked yet."), Margin, BodyTop + RowHeight + 8, left - Margin * 2, RowHeight, _styles.Hint));

        var scroll = new UiNode("openarms-prisoners-jobs-" + _town, UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(left - Margin * 2, Height - BodyTop - RowHeight - 20, Left: Margin, Top: BodyTop + RowHeight + 8),
            ScrollStep = RowHeight * 3,
        };
        double most = jobs.Count > 0 ? jobs[0].Hours : 1;
        for (int i = 0; i < jobs.Count; i++) JobRow(scroll, kit, i, jobs[i], most, left - Margin * 2 - 20);

        window.Children.Add(scroll);
        IncomeBox(window, kit, left);
    }

    /// <summary>
    /// One job's row: its rank, name, hours and a bar as long as its share of the first.
    /// </summary>
    void JobRow(UiNode scroll, DeskKit kit, int rank, JobHours job, double most, float width)
    {
        float top = rank * RowHeight, bar = (float)(job.Hours / Math.Max(most, 0.001)) * (width * 0.35f);
        scroll.Children.Add(kit.Label($"{rank + 1}.", 0, top, 30, RowHeight, _styles.Hint));
        scroll.Children.Add(kit.Label(Jobs.Name(job.Job, _data), 34, top, width * 0.45f, RowHeight));
        scroll.Children.Add(kit.Label(HoursText(job.Hours), 34 + width * 0.45f, top, width * 0.18f, RowHeight, _styles.Head));
        scroll.Children.Add(kit.Box(width * 0.65f, top + 8, Math.Max(2, bar), RowHeight - 16, _calm));
    }

    /// <summary>
    /// Hours as the window shows them: whole hours, one decimal under ten.
    /// </summary>
    public static string HoursText(double hours) => ModText.Format("{1} h", hours < 10 ? hours.ToString("0.0") : hours.ToString("0"));

    /// <summary>
    /// The money the base's owner earned from slaves: each kind over the kept days and today, and the totals.
    /// </summary>
    void IncomeBox(UiNode window, DeskKit kit, float left)
    {
        float width = Width - left - Margin, top = BodyTop;
        var lines = _records().Income.GetValueOrDefault(_owner) ?? [];
        var (days, today) = IncomeTotals(lines, _records().Today);
        window.Children.Add(kit.Label(ModText.Format("Income from slaves, last {1} days", PrisonerRecords.KeptDays), left, top, width, RowHeight + 2, _styles.Title));
        top += RowHeight + 8;
        top = IncomeRow(window, kit, left, top, width, ["", ModText.Format("Last {1} days", PrisonerRecords.KeptDays), ModText.Get("Today")], _styles.Hint);
        top = IncomeRow(window, kit, left, top, width, [ModText.Get("Rented out"), Cats(days.Rent), Cats(today.Rent)], null);
        top = IncomeRow(window, kit, left, top, width, [ModText.Get("Sold"), Cats(days.Sale), Cats(today.Sale)], null);
        top = IncomeRow(window, kit, left, top, width, [ModText.Get("Bounties"), Cats(days.Bounty), Cats(today.Bounty)], null);
        top = IncomeRow(window, kit, left, top + 4, width, [ModText.Get("Total"), Cats(days.Total), Cats(today.Total)], _styles.Head);
        window.Children.Add(kit.Label(ModText.Mark("Counted for all of your bases together: a caravan's money is not tied to one base."), left, top + 8,
            width, RowHeight, _styles.Hint));
    }

    /// <summary>
    /// The sums of <paramref name="lines"/> over all kept days and on <paramref name="today"/>.
    /// </summary>
    public static (IncomeLine Days, IncomeLine Today) IncomeTotals(IReadOnlyList<IncomeLine> lines, long today) =>
        (new IncomeLine(today, lines.Sum(l => l.Rent), lines.Sum(l => l.Sale), lines.Sum(l => l.Bounty)),
            lines.FirstOrDefault(l => l.Day == today) ?? new IncomeLine(today, 0, 0, 0));

    /// <summary>
    /// One row of the income table.
    /// </summary>
    float IncomeRow(UiNode window, DeskKit kit, float left, float top, float width, string[] cells, string? style)
    {
        float label = width * 0.4f, column = (width - label) / 2;
        window.Children.Add(kit.Label(cells[0], left, top, label, RowHeight, style));
        window.Children.Add(kit.Label(cells[1], left + label, top, column, RowHeight, style));
        window.Children.Add(kit.Label(cells[2], left + label + column, top, column, RowHeight, style));
        return top + RowHeight;
    }

    /// <summary>
    /// An amount of money.
    /// </summary>
    public static string Cats(long cats) => ModText.Format("{1} c", cats.ToString("N0", System.Globalization.CultureInfo.CurrentCulture));

    #endregion

    #region Volatility

    /// <summary>
    /// The day columns' left edges and widths: day, average volatility, peak, average resistance, held, restless, hours worked.
    /// </summary>
    static readonly (float Left, float Width)[] DayColumns = [(8, 110), (126, 150), (284, 110), (402, 160), (570, 90), (668, 100), (776, 130)];

    /// <summary>
    /// A bar per kept day of the average volatility, coloured by whether any slave was restless, then a row per day, newest first.
    /// </summary>
    void VolatilityTab(UiNode window, DeskKit kit, TownHistory? history)
    {
        var days = history?.Days ?? [];
        window.Children.Add(kit.Label(Trend(days), Margin, BodyTop, Width - Margin * 2, RowHeight + 2, _styles.Title));
        float chartTop = BodyTop + RowHeight + 8;
        Chart(window, kit, days, _records().Today, chartTop, 150);

        var scroll = new UiNode("openarms-prisoners-days-" + _town, UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(Width - Margin * 2, Height - chartTop - 150 - Gap * 2 - Margin, Left: Margin, Top: chartTop + 150 + Gap * 2),
            ScrollStep = RowHeight * 3,
        };
        float top = DayRow(scroll, kit, 0,
            [ModText.Get("Day"), ModText.Get("Average volatility"), ModText.Get("Peak"), ModText.Get("Average resistance"), ModText.Get("Held"),
                ModText.Get("Restless"), ModText.Get("Hours worked")], _styles.Hint);
        foreach (var day in days.Reverse()) top = DayRow(scroll, kit, top, DayCells(day), day.Restless > 0 ? _styles.Bad : null);
        window.Children.Add(scroll);
    }

    /// <summary>
    /// The trend line: the average volatility of the newest day against a week before, rising, falling or steady.
    /// </summary>
    public static string Trend(IReadOnlyList<MoodDay> days)
    {
        var read = days.Where(d => d.Volatility.HasValue).ToList();
        if (read.Count == 0) return ModText.Get("No slave's volatility read yet.");

        var last = read[^1];
        var before = read.LastOrDefault(d => d.Day <= last.Day - 7) ?? read[0];
        if (ReferenceEquals(before, last)) return ModText.Format("Average volatility {1}", last.Volatility!.Value.ToString("0.0"));

        double change = last.Volatility!.Value - before.Volatility!.Value;
        string way = Math.Abs(change) < 1 ? ModText.Get("steady") : change > 0 ? ModText.Get("rising") : ModText.Get("falling");
        return ModText.Format("Average volatility {1}, {2} since day {3} ({4})", last.Volatility.Value.ToString("0.0"), way, before.Day + 1,
            DeskWindow.Signed(change));
    }

    /// <summary>
    /// The chart: a bar per kept day, oldest on the left, as tall as its average volatility out of 100, red on a day with a restless slave.
    /// </summary>
    void Chart(UiNode window, DeskKit kit, IReadOnlyList<MoodDay> days, long today, float top, float height)
    {
        float width = Width - Margin * 2, column = width / PrisonerRecords.KeptDays;
        window.Children.Add(kit.Box(Margin, top, width, height, _styles.Tile));
        long first = today - PrisonerRecords.KeptDays + 1;
        foreach (var day in days)
        {
            if (day.Volatility is not { } v || day.Day < first) continue;

            float tall = Math.Clamp((float)v / 100, 0.02f, 1) * (height - 8);
            float left = Margin + (day.Day - first) * column + 2;
            window.Children.Add(new UiNode(kit.Id("bar"))
            {
                Placement = new UiPlacement(column - 4, tall, Left: left, Top: top + height - 4 - tall),
                Style = day.Restless > 0 ? _restless : _calm,
                Tooltip = ModText.Format("Day {1}: average volatility {2}, peak {3}", day.Day + 1, v.ToString("0.0"), day.Peak.ToString("0")),
                Pickable = true,
            });
        }
    }

    /// <summary>
    /// A day's cells.
    /// </summary>
    public static string[] DayCells(MoodDay day) =>
    [
        ModText.Format("Day {1}", day.Day + 1), day.Volatility?.ToString("0.0") ?? "", day.Volatility.HasValue ? day.Peak.ToString("0") : "",
        day.Resistance?.ToString("0.0") ?? "", day.Held.ToString(), day.Restless.ToString(), HoursText(day.Hours),
    ];

    /// <summary>
    /// One row of the day table; the top below it.
    /// </summary>
    float DayRow(UiNode scroll, DeskKit kit, float top, string[] cells, string? style)
    {
        for (int i = 0; i < cells.Length && i < DayColumns.Length; i++)
            scroll.Children.Add(kit.Label(cells[i], DayColumns[i].Left, top, DayColumns[i].Width, RowHeight, style));

        return top + RowHeight;
    }

    #endregion

    #region Rows and actions

    /// <summary>
    /// One row of cells in the overview's columns; the top below it.
    /// </summary>
    float Row(UiNode parent, DeskKit kit, float top, string[] cells, string? style, string[]? tips = null)
    {
        if (cells.Length == 1)
        {
            parent.Children.Add(kit.Label(cells[0], 8, top, Width - Margin * 4, RowHeight, style));
            return top + RowHeight;
        }

        for (int i = 0; i < cells.Length && i < Columns.Length; i++)
            parent.Children.Add(kit.Label(cells[i], Columns[i].Left, top, Columns[i].Width, RowHeight, style, tips?.ElementAtOrDefault(i) ?? ""));

        return top + RowHeight;
    }

    /// <summary>
    /// The window's one action: close, tab, desk, move-open, move-close or move.
    /// </summary>
    void Dispatch(UiActionContext action)
    {
        string[] parts = DeskKit.Parts(action.Argument);
        switch (parts[0])
        {
            case "close": Close(); break;
            case "tab" when int.TryParse(parts[1], out int tab): ShowTab((Tab)tab); break;
            case "desk": OpenDesk(parts[1]); break;
            case "move-open": _moving = parts[1]; break;
            case "move-close": _moving = null; break;
            case "move" when parts.Length > 2: Move(parts[1], parts[2]); break;
        }
    }

    /// <summary>
    /// Shows a tab, closing the Move list.
    /// </summary>
    void ShowTab(Tab tab)
    {
        _tab = tab;
        _moving = null;
    }

    /// <summary>
    /// Closes this window and opens a desk's.
    /// </summary>
    void OpenDesk(string site)
    {
        Close();
        _openDesk(site);
    }

    /// <summary>
    /// Hands a cage to a desk (the desk takes it from the one that runs it, settings and all) and closes the Move list.
    /// </summary>
    void Move(string cage, string desk)
    {
        Send(new AddPenCommand(desk, cage) { Tick = 0 });
        _moving = null;
    }

    #endregion
}
