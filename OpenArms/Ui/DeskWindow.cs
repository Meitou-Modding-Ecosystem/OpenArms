using Meitou.Data.Gameplay.Ai;
using System.Globalization;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Network;
using OpenArms.Overseeing;
using OpenArms.Strength;

namespace OpenArms.Ui;

/// <summary>
/// The overseer desk's window (docs/open-arms.md "Overseer desk"): the desk's overseer and a large tile per pen, with the pen's name, cage, lock,
/// captive, whether it is enslaved, its numbers and their change, its workplaces, work hours, ration and caravan; Choose cages opens the cage
/// picker over every cage in the base and Help explains the window. It reads only the system's published views and changes the world only through
/// commands.
/// </summary>
public sealed partial class DeskWindow
{
    #region Window

    /// <summary>
    /// The window's width and its least height, pixels: it grows taller when a tile's wrapped lines need the room (<see cref="TileHeight"/>).
    /// </summary>
    public const float Width = 1474, Height = 716;

    /// <summary>
    /// The window's height this frame, for centring the screens drawn over it.
    /// </summary>
    float _height = Height;

    /// <summary>
    /// Where the tiles start below the window's top, the margin around them and the gap between them.
    /// </summary>
    const float BodyTop = 56, Margin = 12, Gap = 8;

    /// <summary>
    /// A line's height inside a tile, and a button's.
    /// </summary>
    const float LineHeight = 26, ButtonHeight = 30;

    /// <summary>
    /// The height of each line of a tile's text that wraps, and the most lines it wraps onto (the last is shrunk or cut to fit, its whole text in
    /// the tooltip).
    /// </summary>
    public const float WrapLineHeight = 20;

    /// <summary>
    /// The most lines a tile's text wraps onto.
    /// </summary>
    public const int MostLines = 3;

    /// <summary>
    /// The view on screen.
    /// </summary>
    readonly Func<OpenArmsView> _view;

    /// <summary>
    /// The mod's context: the command queue and the tick.
    /// </summary>
    readonly ModContext _context;

    /// <summary>
    /// The pen names being typed, by cage, until the view catches up. Host thread, as is everything below.
    /// </summary>
    readonly Dictionary<string, string> _names = [];

    /// <summary>
    /// The registered styles and action.
    /// </summary>
    DeskStyles _styles = null!;

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    bool _open;

    /// <summary>
    /// The desk shown, by site id.
    /// </summary>
    string _desk = "";

    /// <summary>
    /// The pen the primary work picker is open for, null while it is closed.
    /// </summary>
    string? _picking;

    /// <summary>
    /// The work picker's page.
    /// </summary>
    int _page;

    /// <summary>
    /// The work picker's search, typed into its search box.
    /// </summary>
    string _pickSearch = "";

    /// <summary>
    /// The work picker's search box.
    /// </summary>
    const string PickSearchId = "openarms-pick-search";

    /// <summary>
    /// Whether Fiefdom is loaded, so its guards run the cages no desk does.
    /// </summary>
    readonly bool _fiefdom;

    /// <summary>
    /// The window over <paramref name="view"/>'s desks.
    /// </summary>
    public DeskWindow(Func<OpenArmsView> view, ModContext context)
    {
        _view = view;
        _context = context;
        _fiefdom = context.HasDependency(OpenArmsMod.Fiefdom);
    }

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>
    /// Closes the window.
    /// </summary>
    public void Close()
    {
        _open = false;
        _picking = null;
        _choosing = false;
        _helping = false;
        _assigning = false;
        _auto = null;
        _caravanCage = null;
    }

    /// <summary>
    /// Whether the window shows <paramref name="desk"/>.
    /// </summary>
    public bool Shows(string desk) => _open && _desk == desk;

    /// <summary>
    /// Opens the window on <paramref name="desk"/>, or closes it when it already shows it.
    /// </summary>
    public void Toggle(string desk)
    {
        _open = !Shows(desk);
        _desk = desk;
        _names.Clear();
        _picking = null;
        _choosing = false;
        _helping = false;
        _assigning = false;
        _auto = null;
        _caravanCage = null;
    }

    /// <summary>
    /// Registers the styles, the action and the control, and puts the window in the HUD's overlay.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        _styles = DeskStyles.Register(registration, Dispatch);
        string control = registration.RegisterControl("desk", Window);
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 10);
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
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window(UiFrameContext frame)
    {
        if (!_open) return new UiNode("openarms-desk-window") { Visible = false };

        var kit = new DeskKit(_styles);
        var view = _view().Desks.GetValueOrDefault(_desk);
        float tilesTop = BodyTop + (view?.Problem is { Length: > 0 } ? ProblemHeight : 0);
        float tileHeight = view is null ? Height - BodyTop - Margin : TileHeight(view);
        float height = Math.Max(Height + tilesTop - BodyTop, tilesTop + tileHeight + Margin);
        _height = height;
        var placement = new UiPlacement(Width, height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(-height / 2, 0.5f));
        var window = new UiNode("openarms-desk-window") { Placement = placement, Style = _styles.Window, Layer = WindowLayer };
        Header(window, kit, view);
        if (view is null) window.Children.Add(kit.Label(ModText.Mark("Looking over the desk… (it is read once it is built)"), Margin, BodyTop, 600, LineHeight));
        else Tiles(window, kit, view, Problem(window, kit, view), tileHeight);

        if (view is not null) Picker(window, kit, view);
        if (view is not null) CagePicker(window, kit, view);
        if (view is not null) JobPicker(window, kit, view);
        if (view is not null) AutoWork(window, kit, view);
        if (view is not null) CaravanScreen(window, kit, view);
        Help(window, kit);
        return window;
    }

    /// <summary>
    /// The title, the overseer (or the button that gives the job) and the close button.
    /// </summary>
    void Header(UiNode window, DeskKit kit, DeskView? view)
    {
        window.Children.Add(kit.Label(ModText.Format("Overseer desk: {1}", view?.Name ?? "…"), Margin, 12, 480, 30, _styles.Title));
        if (view is { Overseer.Length: > 0 }) window.Children.Add(kit.Label(ModText.Format("Overseer: {1}", view.Overseer), UnstaffedX, 12, CagesX - Gap - UnstaffedX, 30, _styles.Head));
        else if (view is not null) Unstaffed(window, kit);

        if (view is not null) window.Children.Add(kit.Button(ModText.Mark("Choose cages"), DeskKit.Args("cages-open"), CagesX, 12, CagesWidth, 30, tooltip: ChooseTip));
        window.Children.Add(kit.Button(ModText.Mark("Help"), DeskKit.Args("help-open"), HelpX, 12, HelpWidth, 30, tooltip: ModText.Mark("What this window shows and the overseer jobs.")));
        window.Children.Add(kit.Button("×", DeskKit.Args("close"), Width - Margin - 34, 12, 34, 30));
    }

    /// <summary>
    /// A desk with no overseer: the button that gives the job to the selected character, and why nothing happens without one.
    /// </summary>
    void Unstaffed(UiNode window, DeskKit kit)
    {
        string tip = ModText.Mark("Lists the overseer jobs. The one you pick goes to the first selected character of yours. The desk's Work as rows do the same.");
        window.Children.Add(kit.Label(ModText.Mark("No overseer: nobody unlocks or locks the cages."), UnstaffedX, 12, AssignX - Gap - UnstaffedX, 30, _styles.Bad));
        window.Children.Add(kit.Button(ModText.Mark("Assign"), DeskKit.Args("jobs-open"), AssignX, 12, AssignWidth, 30, tooltip: tip));
    }

    /// <summary>
    /// The header's right side, laid out from the close button leftward: Help, Choose cages, then a desk without an overseer's Assign and the line
    /// before it.
    /// </summary>
    public const float HelpX = Width - Margin - 34 - Gap - HelpWidth, CagesWidth = 170, CagesX = HelpX - Gap - CagesWidth, AssignWidth = 90,
        AssignX = CagesX - Gap - AssignWidth, UnstaffedX = 520;

    /// <summary>
    /// The room the problem line takes above the tiles; the window grows by it.
    /// </summary>
    const float ProblemHeight = LineHeight + Gap;

    /// <summary>
    /// Why the desk's sale or loan has nowhere to go, in a line above the tiles; the top of the tiles below it.
    /// </summary>
    float Problem(UiNode window, DeskKit kit, DeskView view)
    {
        if (view.Problem is not { Length: > 0 } problem) return BodyTop;

        window.Children.Add(kit.Label(problem, Margin, BodyTop, Width - Margin * 2, LineHeight, _styles.Bad));
        return BodyTop + ProblemHeight;
    }

    /// <summary>
    /// A tile's width.
    /// </summary>
    public const float TileWidth = (Width - Margin * 2 - Gap * (Desk.MaxPens - 1)) / Desk.MaxPens;

    /// <summary>
    /// The tiles' height: the window's least, or the tallest tile's content when its wrapped lines need more.
    /// </summary>
    float TileHeight(DeskView view)
    {
        float least = Height - BodyTop - Margin;
        if (view.Pens.Count == 0) return least;

        // A trial layout of each tile in nodes thrown away after.
        float tallest = view.Pens.Max(pen => PenTile(new UiNode("openarms-desk-measure"), new DeskKit(_styles), view, pen, TileWidth - 16));
        return Math.Max(least, tallest + 8);
    }

    /// <summary>
    /// A tile per pen, then one to add a pen while the desk has room, from <paramref name="top"/> down, each <paramref name="height"/> tall.
    /// </summary>
    void Tiles(UiNode window, DeskKit kit, DeskView view, float top, float height)
    {
        const float width = TileWidth;
        for (int i = 0; i < Desk.MaxPens; i++)
        {
            var tile = kit.Box(Margin + i * (width + Gap), top, width, height, _styles.Tile);
            if (i < view.Pens.Count) PenTile(tile, kit, view, view.Pens[i], width - 16);
            else if (i == view.Pens.Count) AddTile(tile, kit, width - 16);

            window.Children.Add(tile);
        }
    }

    #endregion

    #region Pen tile

    /// <summary>
    /// One pen's tile, top to bottom: name, cage and lock, captive, bounty, enslaved with the auto-shackle box, status, numbers, workplaces, hours,
    /// ration, caravan, remove; the bottom of its last row.
    /// </summary>
    float PenTile(UiNode tile, DeskKit kit, DeskView desk, PenView pen, float width)
    {
        float top = 8;
        string name = _names.GetValueOrDefault(pen.Cage) ?? pen.Custom;
        tile.Children.Add(kit.TextBox("openarms-desk-name-" + Slot(desk, pen), name, DeskKit.Args("name", pen.Cage), 8, top, width, ButtonHeight));
        if (name.Length == 0) tile.Children.Add(kit.Label(pen.Name, 14, top, width - 12, ButtonHeight, _styles.Hint));

        top += ButtonHeight + 8;
        top = Line(tile, kit, pen.CageName, top, width, _styles.Head);
        top = Line(tile, kit, LockText(pen), top, width, pen.Sloppy ? _styles.Bad : _styles.Hint, LockTip(pen));
        top = Line(tile, kit, CaptiveText(pen.Slave), top + 6, width, _styles.Head);
        if (pen.Slave.Length > 0) top = Line(tile, kit, BountyText(pen), top, width, pen.Bounties.Count > 0 ? _styles.Bad : _styles.Hint, BountyTip(pen));
        if (pen.Strength is { } strength)
            top = Line(tile, kit, StrengthText(strength), top, width, strength.Refusal >= 50 ? _styles.Bad : _styles.Hint, StrengthTip(desk.Fighters, strength));
        top = Enslaved(tile, kit, pen, top, width);
        top = Line(tile, kit, DeskViews.Shown(pen.Status), top + 4, width, StatusStyle(pen.Status));
        top = Numbers(tile, kit, pen, top + 6, width);
        top = Work(tile, kit, desk, pen, top + 6, width);
        top = Hours(tile, kit, pen, top + 6, width);
        top = Food(tile, kit, pen, top + 6, width);
        top = CaravanButton(tile, kit, pen, top + 6, width);
        tile.Children.Add(kit.Button(ModText.Mark("Remove from desk"), DeskKit.Args("remove", pen.Cage), 8, top + 10, width, ButtonHeight,
            tooltip: ModText.Mark("The desk stops running this cage. The slave stays where it is.")));
        return top + 10 + ButtonHeight;
    }

    /// <summary>
    /// The captive's bounty line: the bounties on it added up, or none.
    /// </summary>
    public static string BountyText(PenView pen) => pen.Bounties.Count == 0
        ? ModText.Get(ModText.Mark("Bounty: none"))
        : ModText.Format("Bounty: c.{1}", pen.Bounties.Sum(b => b.Amount));

    /// <summary>
    /// The bounty line's tooltip: each faction with a bounty on the captive and how much, largest first.
    /// </summary>
    public static string BountyTip(PenView pen) => pen.Bounties.Count == 0
        ? ModText.Get(ModText.Mark("No faction has a bounty on this captive."))
        : string.Join("\n", pen.Bounties.Select(b => ModText.Format("{1}: c.{2}", b.Faction, b.Amount)).Prepend(ModText.Get(ModText.Mark("Wanted by:"))));

    /// <summary>
    /// The captive's strength line: its points.
    /// </summary>
    public static string StrengthText(CaptiveStrength strength) => ModText.Format("Strength: {1} points", CaptivePanel.Whole(strength.Points));

    /// <summary>
    /// The strength line's tooltip: what points are, the desk's faction's fighters when measured, and the captive's refusal chance while the check is on.
    /// </summary>
    public static string StrengthTip(FactionNumbers? fighters, CaptiveStrength strength)
    {
        var lines = new List<string> { ModText.Get(PointsTip) };
        if (fighters is not null) lines.Add(FightersText(fighters));
        if (strength.Refusal is { } refusal) lines.Add(ModText.Format(CaptivePanel.StrengthTip, CaptivePanel.Whole(refusal)));

        return string.Join("\n", lines);
    }

    /// <summary>
    /// What points measure.
    /// </summary>
    public static readonly string PointsTip = ModText.Mark("Fighting strength in points, with everyone priced in the same gear (an Edge Type 1 weapon and Standard medium armour),"
        + " so only training and race count. A typical Dust Bandit in its own gear is 100.");

    /// <summary>
    /// A faction's fighters: its champion, its best five as one squad and everyone who counts as one squad, in points.
    /// </summary>
    public static string FightersText(FactionNumbers fighters) => ModText.Format("Your fighters: champion {1}, best five {2}, whole faction {3} points",
        CaptivePanel.Whole(fighters.Champion), CaptivePanel.Whole(fighters.BestFive), CaptivePanel.Whole(fighters.Faction));

    /// <summary>
    /// The pen's place on the desk, for the name box's id (kept while the pens stay in order).
    /// </summary>
    static int Slot(DeskView desk, PenView pen)
    {
        for (int i = 0; i < desk.Pens.Count; i++)
        {
            if (desk.Pens[i].Cage == pen.Cage) return i;
        }

        return 0;
    }

    /// <summary>
    /// The cage's lock: its level, whether it holds and how the overseer's last lock came out.
    /// </summary>
    public static string LockText(PenView pen) =>
        ModText.Format(LockFormat(pen.Lock), pen.LockLevel, ModText.Get(pen.Locked ? ModText.Mark("locked") : ModText.Mark("open")));

    /// <summary>
    /// The lock line's tooltip: the cage's quality and the overseer's chance of locking it well.
    /// </summary>
    public static string LockTip(PenView pen) => pen.PassChance is { } chance
        ? ModText.Format("Cage quality {1}. The overseer locks it well {2}% of the time, more as its Engineering grows.", pen.Quality,
            Math.Round(chance).ToString("0"))
        : ModText.Format("Cage quality {1}. No overseer at the desk.", pen.Quality);

    /// <summary>
    /// The lock line's text for a lock result.
    /// </summary>
    static string LockFormat(LockResult result) => result switch
    {
        LockResult.Clean => ModText.Mark("Lock {1}, {2} (clean lock)"),
        LockResult.Sloppy => ModText.Mark("Lock {1}, {2} (sloppy lock)"),
        LockResult.Botched => ModText.Mark("Lock {1}, {2} (botched lock)"),
        _ => ModText.Mark("Lock {1}, {2}"),
    };

    /// <summary>
    /// A status's style: a slave at work reads well, one held back reads badly.
    /// </summary>
    string StatusStyle(string status) => status switch
    {
        DeskViews.Working or DeskViews.LockedIn or DeskViews.WithCaravan or DeskViews.OnPole or DeskViews.WorkingWithCaravan => _styles.Good,
        _ when status.StartsWith("On loan", StringComparison.Ordinal) => _styles.Good,
        DeskViews.NeedsIronsToWork or DeskViews.NeedsIronsToTravel or DeskViews.NoFood or DeskViews.RanAway or Rebellion.RebellionSystem.Rebelling
            or Rebellion.RebellionSystem.Whispering => _styles.Bad,
        _ => _styles.Text,
    };

    /// <summary>
    /// The slave's volatility and resistance, yesterday's change and the three day average.
    /// </summary>
    float Numbers(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        if (pen.Numbers is not { } now) return Line(tile, kit, ModText.Mark("No record of this slave yet"), top, width, _styles.Hint);

        top = Line(tile, kit, ModText.Format("Volatility {1}, resistance {2}", now.Volatility.ToString("0"), now.Resistance.ToString("0")), top, width,
            tooltip: ModText.Get(CaptivePanel.VolatilityTip));
        top = Line(tile, kit, ModText.Format("Yesterday: {1}", Change(pen.Yesterday)), top, width, _styles.Hint);
        return Line(tile, kit, ModText.Format("3 day average: {1}", Change(pen.Average)), top, width, _styles.Hint);
    }

    /// <summary>
    /// A day's change of both numbers, or that no full day has passed yet.
    /// </summary>
    public static string Change((double Volatility, double Resistance)? change) => change is { } c
        ? ModText.Format("volatility {1}, resistance {2}", Signed(c.Volatility), Signed(c.Resistance))
        : ModText.Get("no full day yet");

    /// <summary>
    /// A number with its sign, to one decimal when it has one.
    /// </summary>
    public static string Signed(double value)
    {
        double rounded = Math.Round(value, 1);
        string text = Math.Abs(rounded % 1) < 0.05 ? Math.Abs(rounded).ToString("0") : Math.Abs(rounded).ToString("0.0");
        return rounded > 0 ? "+" + text : rounded < 0 ? "-" + text : "0";
    }

    /// <summary>
    /// The work buttons: Set Primary Work (once set, the workplace's name) opens the work picker; Configure Auto-Work opens the auto-work screen,
    /// with the copy and paste icons beside it.
    /// </summary>
    float Work(UiNode tile, DeskKit kit, DeskView desk, PenView pen, float top, float width)
    {
        string tip = ModText.Mark("Click to pick the slave's primary work in the desk's base: a mine, farm, research bench, refinery, crafting bench or furnace.");
        bool any = desk.Workplaces.Count > 0;
        string caption = pen.Primary?.Name ?? ModText.Get(PrimaryCaption);
        tile.Children.Add(kit.Button(caption, DeskKit.Args("pick-open", pen.Cage), 8, top, width, ButtonHeight, any, tip));
        top += ButtonHeight + 4;

        float icon = ButtonHeight, configure = width - (icon + 4) * 2;
        int count = pen.Auto?.Count ?? 0;
        string auto = count == 0 ? ModText.Get(AutoCaption) : ModText.Format("Configure Auto-Work ({1})", count);
        tile.Children.Add(kit.Button(auto, DeskKit.Args("auto-open", pen.Cage), 8, top, configure, ButtonHeight, any, AutoTip));
        IconButton(tile, kit, "copy.png", DeskKit.Args("auto-copy", pen.Cage), 8 + configure + 4, top, icon, true,
            ModText.Mark("Copies this cage's auto-work list."));
        IconButton(tile, kit, "paste.png", DeskKit.Args("auto-paste", pen.Cage), 8 + width - icon, top, icon, _clipboard is not null,
            ModText.Mark("Pastes the copied auto-work list onto this cage."));
        top += ButtonHeight + 4;

        if (!any) top = Line(tile, kit, ModText.Mark("No workplace in this base"), top, width, _styles.Hint);
        return top;
    }

    /// <summary>
    /// The work buttons' captions.
    /// </summary>
    public static readonly string PrimaryCaption = ModText.Mark("Set Primary Work"), AutoCaption = ModText.Mark("Configure Auto-Work");

    /// <summary>
    /// The Configure Auto-Work button's tooltip.
    /// </summary>
    static readonly string AutoTip = ModText.Mark("The workplaces the slave falls back to, in order, while its primary work has nothing to do or no free place,"
        + " or when it has none.");

    /// <summary>
    /// A square button showing an icon from the mod's gui folder.
    /// </summary>
    void IconButton(UiNode parent, DeskKit kit, string icon, string argument, float left, float top, float size, bool enabled, string tooltip)
    {
        parent.Children.Add(kit.Button("", argument, left, top, size, size, enabled, tooltip));
        parent.Children.Add(new UiNode(kit.Id("icon"), UiNodeKind.Image)
        {
            Placement = new UiPlacement(size - 10, size - 10, Left: left + 5, Top: top + 5),
            Image = Path.Combine(_context.Folder, "gui", icon),
            Opacity = enabled ? 1 : 0.35f,
        });
    }

    /// <summary>
    /// The work hours, with a button each way for the start and the end.
    /// </summary>
    float Hours(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        string hours = pen.Start == pen.Stop ? ModText.Get("No work hours") : ModText.Format("Works {1} to {2}", Hour(pen.Start), Hour(pen.Stop));
        top = Line(tile, kit, hours, top, width);
        HourRow(tile, kit, ModText.Mark("Start"), "start", pen, top, width);
        HourRow(tile, kit, ModText.Mark("End"), "stop", pen, top + ButtonHeight + 4, width);
        return top + (ButtonHeight + 4) * 2;
    }

    /// <summary>
    /// One hour's row: its name and a button each way.
    /// </summary>
    void HourRow(UiNode tile, DeskKit kit, string caption, string verb, PenView pen, float top, float width)
    {
        float button = 44;
        tile.Children.Add(kit.Label(caption, 8, top, width - button * 2 - 8, ButtonHeight));
        tile.Children.Add(kit.Button("-1 h", DeskKit.Args(verb, pen.Cage, "-1"), 8 + width - button * 2 - 4, top, button, ButtonHeight));
        tile.Children.Add(kit.Button("+1 h", DeskKit.Args(verb, pen.Cage, "1"), 8 + width - button, top, button, ButtonHeight));
    }

    /// <summary>
    /// The ration button: each press moves to the next ration.
    /// </summary>
    float Food(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        string tip = ModText.Mark("Scraps: the overseer gives nothing and the slave goes malnourished. Meals: fed before it goes malnourished. Full: fed whenever"
            + " it is peckish. The overseer feeds from what it carries, then from your storages within 100 m of the desk.");
        string caption = pen.Hunger is { } hunger
            ? ModText.Format("Food: {1} (hunger {2})", RationName(pen.Ration), (hunger * 100).ToString("0"))
            : ModText.Format("Food: {1}", RationName(pen.Ration));
        tile.Children.Add(kit.Button(caption, DeskKit.Args("ration", pen.Cage), 8, top, width, ButtonHeight, tooltip: tip));
        return top + ButtonHeight;
    }

    /// <summary>
    /// The caravan button: opens the caravan behaviour screen; its tooltip says what the slave does now.
    /// </summary>
    float CaravanButton(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        string tip = ModText.Format("Now: {1}. Picks what this slave does with the overseer's caravan: stay home, go with the overseer, mine, be rented,"
            + " sold or turned in to the police.", KindName(pen.Caravan));
        tile.Children.Add(kit.Button(CaravanScreenCaption, DeskKit.Args("caravan-open", pen.Cage), 8, top, width, ButtonHeight, tooltip: tip));
        return top + ButtonHeight;
    }

    /// <summary>
    /// The caravan button's caption.
    /// </summary>
    public static readonly string CaravanScreenCaption = ModText.Mark("Configure Caravan Behavior");

    /// <summary>
    /// Whether the captive is enslaved, and beside it the auto-shackle check box: each press turns it on or off.
    /// </summary>
    float Enslaved(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        string tip = ModText.Mark("Ticked: the overseer goes to whoever is held in this cage. A prisoner's boots, armour and weapons are dropped in front of"
            + " the cage, then locked leg irons go on and it becomes your slave. A slave whose irons come off gets them locked on again. The irons"
            + " come from the overseer's pack, else from this desk's drawer.");
        float box = Math.Min(150, width / 2);
        tile.Children.Add(kit.Label(EnslavedText(pen), 8, top, width - box - 4, ButtonHeight, pen.Enslaved ? _styles.Good : _styles.Text));
        tile.Children.Add(kit.Button(AutoShackleCaption(pen.Irons), DeskKit.Args("irons", pen.Cage), 8 + width - box, top, box, ButtonHeight,
            tooltip: tip));
        return top + ButtonHeight;
    }

    /// <summary>
    /// The captive's line: its name, or that the cage is empty.
    /// </summary>
    public static string CaptiveText(string captive) => captive.Length > 0 ? ModText.Format("Prisoner: {1}", captive) : ModText.Get("Nobody in this cage");

    /// <summary>
    /// Whether the captive is enslaved, empty for an empty cage.
    /// </summary>
    public static string EnslavedText(PenView pen) => pen.Slave.Length == 0 ? "" : ModText.Format("Enslaved: {1}", ModText.Get(pen.Enslaved ? ModText.Mark("yes") : ModText.Mark("no")));

    /// <summary>
    /// The auto-shackle check box's caption.
    /// </summary>
    public static string AutoShackleCaption(bool on) => (on ? "[x] " : "[ ] ") + ModText.Get("Auto-shackle");

    /// <summary>
    /// A ration's name in the window.
    /// </summary>
    public static string RationName(Ration ration) => ration switch
    {
        Ration.Scraps => ModText.Get("scraps"),
        Ration.Full => ModText.Get("full"),
        _ => ModText.Get("meals"),
    };

    /// <summary>
    /// The ration after <paramref name="ration"/>, round to the first.
    /// </summary>
    public static Ration NextRation(Ration ration) => (Ration)(((int)ration + 1) % (Enum.GetValues<Ration>().Length));

    /// <summary>
    /// An hour of the day as a clock.
    /// </summary>
    public static string Hour(int hour) => $"{hour:00}:00";

    /// <summary>
    /// One line of text, wrapped onto up to <see cref="MostLines"/> lines when it is too wide (<see cref="Wrapped"/>); the top of the next.
    /// </summary>
    float Line(UiNode tile, DeskKit kit, string text, float top, float width, string? style = null, string tooltip = "")
    {
        var lines = Wrapped(ModText.Get(text), width);
        if (lines.Count == 1)
        {
            tile.Children.Add(kit.Label(lines[0], 8, top, width, LineHeight, style, tooltip));
            return top + LineHeight;
        }

        for (int i = 0; i < lines.Count; i++) tile.Children.Add(kit.Label(lines[i], 8, top + 3 + i * WrapLineHeight, width, WrapLineHeight, style, tooltip));
        return top + 6 + lines.Count * WrapLineHeight;
    }

    /// <summary>
    /// <paramref name="text"/> broken at spaces into lines that fit <paramref name="width"/>, at most <see cref="MostLines"/>: whatever is left goes
    /// on the last, which the label then shrinks or cuts.
    /// </summary>
    public static List<string> Wrapped(string text, float width)
    {
        var lines = DeskKit.Wrap(text, width);
        if (lines.Count <= MostLines) return lines.Count == 0 ? [""] : lines;

        return [.. lines.Take(MostLines - 1), string.Join(' ', lines.Skip(MostLines - 1))];
    }

    #endregion

    #region Add tile

    /// <summary>
    /// The tile where the desk has room: the button that opens the cage picker.
    /// </summary>
    void AddTile(UiNode tile, DeskKit kit, float width)
    {
        float top = Line(tile, kit, ModText.Mark("Add a cage or pole"), 8, width, _styles.Head);
        top = Line(tile, kit, ModText.Mark("Any of yours in this base,"), top, width, _styles.Hint);
        top = Line(tile, kit, ModText.Mark("even one another desk runs"), top, width, _styles.Hint);
        tile.Children.Add(kit.Button(ModText.Mark("Choose cages"), DeskKit.Args("cages-open"), 8, top + 8, width, ButtonHeight, tooltip: ChooseTip));
    }

    #endregion

    #region Cage picker

    /// <summary>
    /// The cage picker buttons' tooltip.
    /// </summary>
    static readonly string ChooseTip = ModText.Mark("Lists every cage and pole of yours in this base. Pick up to 5 for this desk; one another desk runs moves here with its"
        + " settings.");

    /// <summary>
    /// Whether the cage picker is open, and its page.
    /// </summary>
    bool _choosing;

    /// <summary>
    /// The cage picker's page.
    /// </summary>
    int _cagePage;

    /// <summary>
    /// The cage picker over the tiles while it is open: a button per cage in the base, saying who is in it and which desk runs it.
    /// </summary>
    void CagePicker(UiNode window, DeskKit kit, DeskView desk)
    {
        if (!_choosing) return;

        float left = (Width - PickerWidth) / 2, top = (_height - PickerHeight) / 2;
        var box = kit.Box(left, top, PickerWidth, PickerHeight, _styles.Window);
        string title = ModText.Format("Cages for {1} ({2} of {3})", desk.Name, desk.Pens.Count, Desk.MaxPens);
        box.Children.Add(kit.Label(title, Margin, 12, PickerWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("cages-close"), PickerWidth - Margin - 34, 12, 34, 30));
        CageButtons(box, kit, desk);
        CageFooter(box, kit, desk);
        window.Children.Add(box);
    }

    /// <summary>
    /// The picker's page of cages, in columns: one of this desk's takes it off, any other adds it while the desk has room.
    /// </summary>
    void CageButtons(UiNode box, DeskKit kit, DeskView desk)
    {
        int perPage = PickerColumns * PickerRows;
        _cagePage = Math.Clamp(_cagePage, 0, WorkPicker.Pages(desk.Cages.Count, perPage) - 1);
        float column = (PickerWidth - Margin * 2 - Gap * (PickerColumns - 1)) / PickerColumns;
        bool room = desk.Pens.Count < Desk.MaxPens;
        var page = desk.Cages.Skip(_cagePage * perPage).Take(perPage).ToList();
        for (int i = 0; i < page.Count; i++)
        {
            float left = Margin + i / PickerRows * (column + Gap), top = PickerRowsTop + i % PickerRows * (ButtonHeight + 4);
            var cage = page[i];
            string verb = cage.Here ? "cage-remove" : "cage-add";
            box.Children.Add(kit.Button(CageCaption(cage, _fiefdom), DeskKit.Args(verb, cage.Id), left, top, column, ButtonHeight,
                cage.Here || room, CageTip(cage, _fiefdom)));
        }

        if (desk.Cages.Count == 0) box.Children.Add(kit.Label(ModText.Mark("No cage or pole of yours in this base"), Margin, 52, column, LineHeight, _styles.Hint));
    }

    /// <summary>
    /// The picker's foot: the page buttons when the cages fill more than one page.
    /// </summary>
    void CageFooter(UiNode box, DeskKit kit, DeskView desk)
    {
        int pages = WorkPicker.Pages(desk.Cages.Count, PickerColumns * PickerRows);
        if (pages == 1) return;

        float top = PickerHeight - Margin - ButtonHeight, right = PickerWidth - Margin;
        box.Children.Add(kit.Button(ModText.Mark("Next"), DeskKit.Args("cages-page", "1"), right - 90, top, 90, ButtonHeight, _cagePage < pages - 1));
        box.Children.Add(kit.Label(ModText.Format("Page {1} of {2}", _cagePage + 1, pages), right - 260, top, 160, ButtonHeight, _styles.Hint));
        box.Children.Add(kit.Button(ModText.Mark("Previous"), DeskKit.Args("cages-page", "-1"), right - 360, top, 90, ButtonHeight, _cagePage > 0));
    }

    /// <summary>
    /// A cage's line in the picker: its name, who is in it and which desk runs it; one no desk runs is free, or Fiefdom's with
    /// <paramref name="fiefdom"/> loaded.
    /// </summary>
    public static string CageCaption(CageChoice cage, bool fiefdom = false)
    {
        string inside = cage.Occupant.Length > 0 ? cage.Occupant : ModText.Get("empty");
        string runs = cage.Here ? ModText.Get("on this desk") : cage.Desk.Length > 0 ? ModText.Format("on {1}", cage.Desk)
            : ModText.Get(fiefdom ? ModText.Mark("controlled by Fiefdom") : ModText.Mark("free"));
        return (cage.Here ? "[x] " : "[ ] ") + $"{cage.Name}, {inside}, {runs}";
    }

    /// <summary>
    /// What pressing a cage's line does.
    /// </summary>
    public static string CageTip(CageChoice cage, bool fiefdom = false) => cage.Here
        ? ModText.Get(fiefdom
            ? ModText.Mark("Takes this cage off the desk. Its settings are kept for when a desk takes it again. Fiefdom's guards may use it then.")
            : ModText.Mark("Takes this cage off the desk. Its settings are kept for when a desk takes it again."))
        : cage.Desk.Length > 0 ? ModText.Format("Moves this cage from {1} to this desk, with its settings.", cage.Desk)
        : ModText.Get(fiefdom ? ModText.Mark("Takes this cage from Fiefdom's guards and runs it from this desk.")
            : ModText.Mark("Runs this cage from this desk."));

    #endregion

    #region Help

    /// <summary>
    /// The Help button's width, and the help box's size, pixels.
    /// </summary>
    const float HelpWidth = 70, HelpBoxWidth = Width - Margin * 2, HelpBoxHeight = Height - 16;

    /// <summary>
    /// A help line's height.
    /// </summary>
    const float HelpLine = 20;

    /// <summary>
    /// Whether the help is open.
    /// </summary>
    bool _helping;

    /// <summary>
    /// The help's text: a heading (no text) or a row's name and what it does, in the window's order, then the overseer jobs.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, string Text)> HelpText =
    [
        (ModText.Mark("This window"), ""),
        (ModText.Mark("Tiles"), ModText.Mark("Each tile is a cage or pole this desk runs, up to 5. Choose cages adds or removes one. A cage keeps its settings wherever it goes.")),
        (ModText.Mark("Name"), ModText.Mark("Type to rename the cage. Under it are the cage's lock and whether the last lock was sloppy.")),
        (ModText.Mark("Prisoner"), ModText.Mark("Who is held in the cage, prisoner or slave. Enslaved says whether they are your slave.")),
        (ModText.Mark("Bounty"), ModText.Mark("What every faction's bounties on the captive add up to. Point at it to see each faction and how much.")),
        (ModText.Mark("Strength"), ModText.Mark("The captive's fighting strength in points, everyone priced in the same gear. Point at it for your own fighters and how"
            + " often it refuses you for being stronger.")),
        (ModText.Mark("Auto-shackle"), ModText.Mark("Ticked, the overseer drops a prisoner's boots, armour and weapons in front of the cage, locks irons on them and enslaves"
            + " them. It shackles a captive when it is caged and again before letting it out, never in between, so one who slips its irons can still"
            + " pick the cage. Irons come from the overseer's pack, the drawer or storage.")),
        (ModText.Mark("Numbers"), ModText.Mark("Volatility and resistance, with yesterday's change and the average of the last 3 days."
            + " Point at Slave on the slave's character panel to see what moves volatility.")),
        (ModText.Mark("Work"), ModText.Mark("Set Primary Work picks where the slave works. Configure Auto-Work lists, in order, where it works while that has"
            + " nothing to do or no free place; the icons copy and paste that list between cages. Start and End move its work hours. Only a slave in"
            + " locked leg irons is let out.")),
        (ModText.Mark("Food"), ModText.Mark("Scraps, Meals or Full. The overseer feeds from its pack, then from your storages near the desk.")),
        (ModText.Mark("Caravan"), ModText.Mark("Configure Caravan Behavior picks what the slave does with the caravan: stay home, go with the overseer, mine copper,"
            + " stone or iron, be rented, sold or turned in to the police, and to which town. The overseer runs one kind of trip a day in turn, with a"
            + " day of base work between them.")),
        (ModText.Mark("Remove from desk"), ModText.Mark("The desk stops running the cage. Whoever is inside stays there.")),
        (ModText.Mark("Overseer jobs (Work as on the desk's menu)"), ""),
        (ModText.Mark("Overseer"), ModText.Mark("Makes the rounds: feeds, shackles, lets slaves out to work, locks them in after and chases runaways. Once an hour it walks past"
            + " each cage and stops anyone it catches at the locks. Every overseer job below makes these rounds too, and a desk keeps one overseer.")),
        (ModText.Mark("Market overseer"), ModText.Mark("Takes the caravan slaves to the nearest slaver and sells them.")),
        (ModText.Mark("Rental overseer"), ModText.Mark("Takes the caravan slaves to a borrower within 11 km and rents them all out for 72 hours, 400 cats each, then brings"
            + " them back.")),
        (ModText.Mark("Copper, iron or stone overseer"), ModText.Mark("In the work hours, takes the caravan slaves to the nearest node of that kind and mines it with them.")),
        (ModText.Mark("Law enforcement"), ModText.Mark("Takes the caravan prisoners to the nearest police station or barracks of a lawful faction not hostile to you and"
            + " hands them in. A prisoner with that faction's bounty earns it. One without is jailed there for 100 hours, unpaid.")),
    ];

    /// <summary>
    /// How far down its box the help reaches with each text as <paramref name="shown"/> gives it (its translation), and the box's height.
    /// </summary>
    public static (float Used, float Room) HelpFit(Func<string, string> shown) =>
        (HelpTop + HelpText.Sum(h => h.Text.Length == 0 ? HelpLine + 12 : DeskKit.Wrap(shown(h.Text), HelpTextWidth).Count * HelpLine + 4), HelpBoxHeight);

    /// <summary>
    /// The first help row's top, the names' width and the texts', pixels.
    /// </summary>
    const float HelpTop = 52, HelpNameWidth = 230, HelpTextWidth = HelpBoxWidth - Margin * 3 - HelpNameWidth;

    /// <summary>
    /// The help over the tiles while it is open.
    /// </summary>
    void Help(UiNode window, DeskKit kit)
    {
        if (!_helping) return;

        var box = kit.Box((Width - HelpBoxWidth) / 2, (_height - HelpBoxHeight) / 2, HelpBoxWidth, HelpBoxHeight, _styles.Window);
        box.Children.Add(kit.Label(ModText.Mark("Overseer desk help"), Margin, 12, HelpBoxWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("help-close"), HelpBoxWidth - Margin - 34, 12, 34, 30));
        float top = HelpTop;
        foreach (var (name, text) in HelpText) top = HelpRow(box, kit, name, text, top);
        window.Children.Add(box);
    }

    /// <summary>
    /// One help row: a heading, or a name with its text wrapped beside it; the top of the next.
    /// </summary>
    float HelpRow(UiNode box, DeskKit kit, string name, string text, float top)
    {
        if (text.Length == 0)
        {
            box.Children.Add(kit.Label(name, Margin, top + 6, HelpBoxWidth - Margin * 2, HelpLine + 4, _styles.Head));
            return top + HelpLine + 12;
        }

        box.Children.Add(kit.Label(name, Margin, top, HelpNameWidth, HelpLine, _styles.Good));
        foreach (string line in DeskKit.Wrap(ModText.Get(text), HelpTextWidth))
        {
            box.Children.Add(kit.Label(line, Margin * 2 + HelpNameWidth, top, HelpTextWidth, HelpLine));
            top += HelpLine;
        }

        return top + 4;
    }

    #endregion

    #region Job picker

    /// <summary>
    /// The job picker's width, pixels.
    /// </summary>
    const float JobBoxWidth = 520;

    /// <summary>
    /// Whether the job picker is open.
    /// </summary>
    bool _assigning;

    /// <summary>
    /// The jobs the Assign button lists: the overseer's, then each mission's, by their names in the jobs panel.
    /// </summary>
    public static IReadOnlyList<(TaskType Type, string Name)> AssignJobs { get; } =
        [(OverseerJob.Type, OverseerJob.Name), .. Missions.Jobs.Select(j => (j.Type, j.Name))];

    /// <summary>
    /// The job picker over the tiles while it is open and the desk has no overseer: a button per overseer job.
    /// </summary>
    void JobPicker(UiNode window, DeskKit kit, DeskView desk)
    {
        if (!_assigning || desk.Overseer.Length > 0) return;

        float height = 52 + AssignJobs.Count * (ButtonHeight + 4) + Margin;
        var box = kit.Box((Width - JobBoxWidth) / 2, (_height - height) / 2, JobBoxWidth, height, _styles.Window);
        box.Children.Add(kit.Label(ModText.Mark("Assign the selected character as"), Margin, 12, JobBoxWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("jobs-close"), JobBoxWidth - Margin - 34, 12, 34, 30));
        for (int i = 0; i < AssignJobs.Count; i++)
        {
            var (type, name) = AssignJobs[i];
            float top = 52 + i * (ButtonHeight + 4);
            box.Children.Add(kit.Button(name, DeskKit.Args("assign", ((int)type).ToString(CultureInfo.InvariantCulture)), Margin, top,
                JobBoxWidth - Margin * 2, ButtonHeight));
        }

        window.Children.Add(box);
    }

    /// <summary>
    /// Gives the job picked to the first selected character, and closes the picker.
    /// </summary>
    void Assign(DeskView desk, TaskType job)
    {
        _assigning = false;
        Send(new AssignOverseerCommand(desk.Site, job) { Tick = 0 });
    }

    #endregion

    #region Work picker

    /// <summary>
    /// The work picker's size, pixels, and the rows a column holds.
    /// </summary>
    const float PickerWidth = 820, PickerHeight = 560;

    /// <summary>
    /// The work picker's columns, and the rows each holds.
    /// </summary>
    const int PickerColumns = 2, PickerRows = 12;

    /// <summary>
    /// The work picker over the tiles while it is open for a pen the desk still has.
    /// </summary>
    void Picker(UiNode window, DeskKit kit, DeskView desk)
    {
        if (_picking is not { } picking || desk.Pens.FirstOrDefault(p => p.Cage == picking) is not { } pen) return;

        float left = (Width - PickerWidth) / 2, top = (_height - PickerHeight) / 2;
        var box = kit.Box(left, top, PickerWidth, PickerHeight, _styles.Window);
        string title = pen.Slave.Length > 0 ? ModText.Format("Primary work for {1} ({2})", pen.Name, pen.Slave)
            : ModText.Format("Primary work for {1}", pen.Name);
        box.Children.Add(kit.Label(title, Margin, 12, PickerWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("pick-close"), PickerWidth - Margin - 34, 12, 34, 30));
        PickerSearch(box, kit);
        var rows = WorkPicker.Shown(desk.Workplaces, pen.Skills, _pickSearch);
        PickerRowButtons(box, kit, desk, pen, rows);
        PickerFooter(box, kit, pen, rows.Count);
        window.Children.Add(box);
    }

    /// <summary>
    /// The picker's search box under its title, with its hint while empty: the rows list only the workplaces whose caption has the text in it.
    /// </summary>
    void PickerSearch(UiNode box, DeskKit kit)
    {
        float width = PickerWidth - Margin * 2;
        box.Children.Add(new UiNode(PickSearchId, UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(width, ButtonHeight, Left: Margin, Top: 52),
            Style = _styles.Field,
            Text = _pickSearch,
            MaxLength = 40,
            Action = _styles.Action,
            Argument = DeskKit.Args("pick-search"),
        });
        if (_pickSearch.Length == 0) box.Children.Add(kit.Label(ModText.Mark("Search workbenches and jobs…"), Margin + 6, 52, width - 12, ButtonHeight, _styles.Hint));
    }

    /// <summary>
    /// The picker's page of the workplaces the search matches (<paramref name="rows"/>), in columns below the search box; the primary work now is
    /// greyed.
    /// </summary>
    void PickerRowButtons(UiNode box, DeskKit kit, DeskView desk, PenView pen, List<WorkRow> rows)
    {
        int perPage = PickerColumns * PickerRows;
        _page = Math.Clamp(_page, 0, WorkPicker.Pages(rows.Count, perPage) - 1);
        string? now = pen.Primary?.Id;
        float column = (PickerWidth - Margin * 2 - Gap * (PickerColumns - 1)) / PickerColumns;
        var page = rows.Skip(_page * perPage).Take(perPage).ToList();
        for (int i = 0; i < page.Count; i++)
        {
            float left = Margin + i / PickerRows * (column + Gap), top = 52 + i % PickerRows * (ButtonHeight + 4);
            var row = page[i];
            box.Children.Add(kit.Button(row.Caption, DeskKit.Args("pick", pen.Cage, row.Id), left, top, column, ButtonHeight, row.Id != now));
        }

        if (desk.Workplaces.Count == 0) box.Children.Add(kit.Label(ModText.Mark("No workplace in this base"), Margin, PickerRowsTop, column, LineHeight, _styles.Hint));
        else if (rows.Count == 0) box.Children.Add(kit.Label(ModText.Mark("Nothing matches the search"), Margin, PickerRowsTop, column, LineHeight, _styles.Hint));
    }

    /// <summary>
    /// Where the picker's rows start, below its search box.
    /// </summary>
    const float PickerRowsTop = 90;

    /// <summary>
    /// The picker's foot: the button that clears the primary work, and the page buttons when the workplaces fill more than one page.
    /// </summary>
    void PickerFooter(UiNode box, DeskKit kit, PenView pen, int shown)
    {
        float top = PickerHeight - Margin - ButtonHeight;
        box.Children.Add(kit.Button(ModText.Mark("No primary work"), DeskKit.Args("pick", pen.Cage), Margin, top, 260, ButtonHeight, pen.Primary is not null));

        int pages = WorkPicker.Pages(shown, PickerColumns * PickerRows);
        if (pages == 1) return;

        float right = PickerWidth - Margin;
        box.Children.Add(kit.Button(ModText.Mark("Next"), DeskKit.Args("pick-page", "1"), right - 90, top, 90, ButtonHeight, _page < pages - 1));
        box.Children.Add(kit.Label(ModText.Format("Page {1} of {2}", _page + 1, pages), right - 260, top, 160, ButtonHeight, _styles.Hint));
        box.Children.Add(kit.Button(ModText.Mark("Previous"), DeskKit.Args("pick-page", "-1"), right - 360, top, 90, ButtonHeight, _page > 0));
    }

    /// <summary>
    /// Opens the picker for a pen's primary work, on its first page.
    /// </summary>
    void OpenPicker(string cage)
    {
        _choosing = false;
        _helping = false;
        _assigning = false;
        _auto = null;
        _picking = cage;
        _page = 0;
        _pickSearch = "";
    }

    /// <summary>
    /// Sets a pen's primary work to the picked workplace (none: no site) and closes the picker.
    /// </summary>
    void Pick(DeskView desk, string cage, string? site)
    {
        Send(new SetWorkCommand(desk.Site, cage, site) { Tick = 0 });
        _picking = null;
    }

    #endregion

    #region Actions

    /// <summary>
    /// The window's one action.
    /// </summary>
    void Dispatch(UiActionContext action)
    {
        string[] parts = DeskKit.Parts(action.Argument);
        if (parts[0] == "close")
        {
            Close();
            return;
        }

        if (parts[0] == "pick-close")
        {
            _picking = null;
            return;
        }

        if (parts[0] == "pick-search")
        {
            _pickSearch = action.Text;
            _page = 0;
            return;
        }

        if (parts[0] == "pick-page")
        {
            _page += int.TryParse(parts[1], out int by) ? by : 0;
            return;
        }

        if (Choose(parts)) return;
        if (AutoAction(action, parts)) return;
        if (parts[0] == "caravan-close")
        {
            _caravanCage = null;
            return;
        }

        if (_view().Desks.GetValueOrDefault(_desk) is not { } desk) return;

        Act(parts, action.Text, desk);
    }

    /// <summary>
    /// A verb on the shown desk: assign, cage-add, remove or cage-remove, name, pick-open, pick, auto-open, auto-copy, auto-paste, start, stop,
    /// ration, caravan or irons (auto-shackle).
    /// </summary>
    void Act(string[] parts, string text, DeskView desk)
    {
        string cage = parts.Length > 1 ? parts[1] : "";
        var pen = desk.Pens.FirstOrDefault(p => p.Cage == cage);
        switch (parts[0])
        {
            case "assign" when int.TryParse(cage, out int job): Assign(desk, (TaskType)job); break;
            case "cage-add": Send(new AddPenCommand(desk.Site, cage) { Tick = 0 }); break;
            case "remove" or "cage-remove": Send(new RemovePenCommand(desk.Site, cage) { Tick = 0 }); break;
            case "name" when pen is not null: Rename(desk, pen, text); break;
            case "pick-open" when pen is not null: OpenPicker(cage); break;
            case "pick" when pen is not null: Pick(desk, cage, parts.Length > 2 ? parts[2] : null); break;
            case "auto-open" when pen is not null: OpenAuto(pen); break;
            case "caravan-open" when pen is not null: (_caravanCage, _picking, _choosing, _helping, _assigning, _auto) = (cage, null, false, false, false, null); break;
            case "caravan-set" when pen is not null && byte.TryParse(parts[2], out byte kind): Send(new SetCaravanCommand(desk.Site, cage, (CaravanKind)kind) { Tick = 0 }); break;
            case "caravan-town" when byte.TryParse(cage, out byte mission):
                Send(new SetTownCommand(desk.Site, (Mission)mission, parts.Length > 2 && parts[2].Length > 0 ? parts[2] : null) { Tick = 0 });
                break;
            case "auto-copy" when pen is not null: _clipboard = ([.. (pen.Auto ?? []).Select(c => c.Id)], pen.BySkill); break;
            case "auto-paste" when pen is not null && _clipboard is { } copied:
                Send(new SetAutoWorkCommand(desk.Site, cage, copied.Sites, copied.BySkill) { Tick = 0 });
                break;
            case "start" when pen is not null && int.TryParse(parts[2], out int by): Send(new SetHoursCommand(desk.Site, cage, pen.Start + by, pen.Stop) { Tick = 0 }); break;
            case "ration" when pen is not null: Send(new SetRationCommand(desk.Site, cage, NextRation(pen.Ration)) { Tick = 0 }); break;
            case "caravan" when pen is not null: Send(new SetFollowsCommand(desk.Site, cage, !pen.Follows) { Tick = 0 }); break;
            case "irons" when pen is not null: Send(new SetIronsCommand(desk.Site, cage, !pen.Irons) { Tick = 0 }); break;
            case "stop" when pen is not null && int.TryParse(parts[2], out int by): Send(new SetHoursCommand(desk.Site, cage, pen.Start, pen.Stop + by) { Tick = 0 }); break;
        }
    }

    /// <summary>
    /// The cage picker's and the help's own verbs, which need no desk view: open, close and turn the page. Answers whether it was one.
    /// </summary>
    bool Choose(string[] parts)
    {
        switch (parts[0])
        {
            case "cages-open":
                (_choosing, _cagePage, _picking, _helping, _assigning, _auto) = (true, 0, null, false, false, null);
                return true;
            case "help-open":
                (_helping, _choosing, _picking, _assigning, _auto) = (!_helping, false, null, false, null);
                return true;
            case "jobs-open":
                (_assigning, _choosing, _picking, _helping, _auto) = (true, false, null, false, null);
                return true;
            case "jobs-close":
                _assigning = false;
                return true;
            case "help-close":
                _helping = false;
                return true;
            case "cages-close":
                _choosing = false;
                return true;
            case "cages-page":
                _cagePage += int.TryParse(parts[1], out int by) ? by : 0;
                return true;
        }

        return false;
    }

    /// <summary>
    /// Keeps the name being typed and sends it.
    /// </summary>
    void Rename(DeskView desk, PenView pen, string text)
    {
        _names[pen.Cage] = text;
        Send(new RenamePenCommand(desk.Site, pen.Cage, text) { Tick = 0 });
    }

    #endregion
}
