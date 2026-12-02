using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The overseer desk's window (docs/open-arms.md "Overseer desk"): the desk's overseer and a large tile per pen, with the pen's name, cage, lock,
/// slave, the slave's numbers and their change, its workplaces and work hours; an empty tile lists the cages and poles it can take. It reads only the
/// system's published views and changes the world only through commands.
/// </summary>
public sealed class DeskWindow
{
    #region Window

    /// <summary>
    /// The window's size, pixels.
    /// </summary>
    public const float Width = 1340, Height = 640;

    /// <summary>
    /// Where the tiles start below the window's top, the margin around them and the gap between them.
    /// </summary>
    const float BodyTop = 56, Margin = 12, Gap = 8;

    /// <summary>
    /// A line's height inside a tile, and a button's.
    /// </summary>
    const float LineHeight = 26, ButtonHeight = 30;

    /// <summary>
    /// The system of the running world.
    /// </summary>
    readonly Func<OverseerSystem?> _system;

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
    /// The window over <paramref name="system"/>'s views.
    /// </summary>
    public DeskWindow(Func<OverseerSystem?> system, ModContext context)
    {
        _system = system;
        _context = context;
    }

    /// <summary>
    /// Whether the window is open.
    /// </summary>
    public bool IsOpen => _open;

    /// <summary>
    /// Closes the window.
    /// </summary>
    public void Close() => _open = false;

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
    /// The window's node this frame: hidden while closed or before the first world.
    /// </summary>
    UiNode Window(UiFrameContext frame)
    {
        if (!_open || _system() is not { } system) return new UiNode("openarms-desk-window") { Visible = false };

        var kit = new DeskKit(_styles);
        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(-Height / 2, 0.5f));
        var window = new UiNode("openarms-desk-window") { Placement = placement, Style = _styles.Window };
        var view = system.Views.GetValueOrDefault(_desk);
        Header(window, kit, view);
        if (view is null) window.Children.Add(kit.Label("Looking over the desk… (it is read once it is built)", Margin, BodyTop, 600, LineHeight));
        else Tiles(window, kit, view);

        return window;
    }

    /// <summary>
    /// The title, the overseer (or the button that gives the job) and the close button.
    /// </summary>
    void Header(UiNode window, DeskKit kit, DeskView? view)
    {
        window.Children.Add(kit.Label("Overseer desk: " + (view?.Name ?? "…"), Margin, 12, 480, 30, _styles.Title));
        if (view is { Overseer.Length: > 0 }) window.Children.Add(kit.Label("Overseer: " + view.Overseer, 520, 12, 560, 30, _styles.Head));
        else if (view is not null) Unstaffed(window, kit);

        window.Children.Add(kit.Button("×", DeskKit.Args("close"), Width - Margin - 34, 12, 34, 30));
    }

    /// <summary>
    /// A desk with no overseer: the button that gives the job to the selected character, and why nothing happens without one.
    /// </summary>
    void Unstaffed(UiNode window, DeskKit kit)
    {
        const string tip = "Gives the first selected character of yours the Overseer job here. Work as: Overseer on the desk's menu does the same.";
        window.Children.Add(kit.Label("No overseer: nobody unlocks or locks the cages.", 520, 12, 420, 30, _styles.Bad));
        window.Children.Add(kit.Button("Assign selected", DeskKit.Args("assign"), 950, 12, 180, 30, tooltip: tip));
    }

    /// <summary>
    /// A tile per pen, then one to add a pen while the desk has room.
    /// </summary>
    void Tiles(UiNode window, DeskKit kit, DeskView view)
    {
        float width = (Width - Margin * 2 - Gap * (Desk.MaxPens - 1)) / Desk.MaxPens, height = Height - BodyTop - Margin;
        for (int i = 0; i < Desk.MaxPens; i++)
        {
            var tile = kit.Box(Margin + i * (width + Gap), BodyTop, width, height, _styles.Tile);
            if (i < view.Pens.Count) PenTile(tile, kit, view, view.Pens[i], width - 16);
            else if (i == view.Pens.Count) AddTile(tile, kit, view, width - 16, height);

            window.Children.Add(tile);
        }
    }

    #endregion

    #region Pen tile

    /// <summary>
    /// One pen's tile, top to bottom: name, cage and lock, slave and status, numbers, workplaces, hours, ration, caravan, remove.
    /// </summary>
    void PenTile(UiNode tile, DeskKit kit, DeskView desk, PenView pen, float width)
    {
        float top = 8;
        string name = _names.GetValueOrDefault(pen.Cage) ?? pen.Custom;
        tile.Children.Add(kit.TextBox("openarms-desk-name-" + Slot(desk, pen), name, DeskKit.Args("name", pen.Cage), 8, top, width, ButtonHeight));
        if (name.Length == 0) tile.Children.Add(kit.Label(pen.Name, 14, top, width - 12, ButtonHeight, _styles.Hint));

        top += ButtonHeight + 8;
        top = Line(tile, kit, pen.CageName, top, width, _styles.Head);
        top = Line(tile, kit, LockText(pen), top, width, pen.Sloppy ? _styles.Bad : _styles.Hint);
        top = Line(tile, kit, pen.Slave.Length > 0 ? "Slave: " + pen.Slave : "No slave in this pen yet", top + 6, width);
        top = Line(tile, kit, pen.Status, top, width, StatusStyle(pen.Status));
        top = Numbers(tile, kit, pen, top + 6, width);
        top = Work(tile, kit, desk, pen, top + 6, width);
        top = Hours(tile, kit, pen, top + 6, width);
        top = Food(tile, kit, pen, top + 6, width);
        top = CaravanButton(tile, kit, pen, top + 6, width);
        tile.Children.Add(kit.Button("Remove from desk", DeskKit.Args("remove", pen.Cage), 8, top + 10, width, ButtonHeight,
            tooltip: "The desk stops running this cage. The slave stays where it is."));
    }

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
    /// The cage's lock: its level, whether it holds and whether the last lock was sloppy.
    /// </summary>
    public static string LockText(PenView pen) =>
        $"Lock {pen.LockLevel}, " + (pen.Locked ? "locked" : "open") + (pen.Sloppy ? " (sloppy lock)" : "");

    /// <summary>
    /// A status's style: a slave at work reads well, one held back reads badly.
    /// </summary>
    string StatusStyle(string status) => status switch
    {
        "Working" or "Locked in" or DeskViews.WithCaravan or DeskViews.OnPole or DeskViews.WorkingWithCaravan => _styles.Good,
        _ when status.StartsWith("On loan", StringComparison.Ordinal) => _styles.Good,
        "Needs locked leg irons to work" or "Needs locked leg irons to travel" or DeskViews.RanAway or Rebellion.RebellionSystem.Rebelling
            or Rebellion.RebellionSystem.Whispering => _styles.Bad,
        _ => _styles.Text,
    };

    /// <summary>
    /// The slave's volatility and resistance, yesterday's change and the three day average.
    /// </summary>
    float Numbers(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        if (pen.Numbers is not { } now) return Line(tile, kit, "No record of this slave yet", top, width, _styles.Hint);

        top = Line(tile, kit, $"Volatility {now.Volatility:0}, resistance {now.Resistance:0}", top, width);
        top = Line(tile, kit, "Yesterday: " + Change(pen.Yesterday), top, width, _styles.Hint);
        return Line(tile, kit, "3 day average: " + Change(pen.Average), top, width, _styles.Hint);
    }

    /// <summary>
    /// A day's change of both numbers, or that no full day has passed yet.
    /// </summary>
    public static string Change((double Volatility, double Resistance)? change) => change is { } c
        ? $"volatility {Signed(c.Volatility)}, resistance {Signed(c.Resistance)}"
        : "no full day yet";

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
    /// The workplace buttons: each press moves to the next workplace in reach, then to none.
    /// </summary>
    float Work(UiNode tile, DeskKit kit, DeskView desk, PenView pen, float top, float width)
    {
        const string tip = "Click for the next workplace within reach of the desk: a mine, farm, research bench, refinery, crafting bench or furnace.";
        for (int i = 0; i < pen.Work.Count; i++)
        {
            string caption = $"Work {i + 1}: " + (pen.Work[i]?.Name ?? "none");
            bool any = desk.Workplaces.Count > 0;
            tile.Children.Add(kit.Button(caption, DeskKit.Args("work", pen.Cage, i.ToString()), 8, top, width, ButtonHeight, any, tip));
            top += ButtonHeight + 4;
        }

        if (desk.Workplaces.Count == 0) top = Line(tile, kit, "No workplace within 100 m of the desk", top, width, _styles.Hint);
        return top;
    }

    /// <summary>
    /// The work hours, with a button each way for the start and the end.
    /// </summary>
    float Hours(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        string hours = pen.Start == pen.Stop ? "No work hours" : $"Works {Hour(pen.Start)} to {Hour(pen.Stop)}";
        top = Line(tile, kit, hours, top, width);
        HourRow(tile, kit, "Start", "start", pen, top, width);
        HourRow(tile, kit, "End", "stop", pen, top + ButtonHeight + 4, width);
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
        const string tip = "Scraps: the overseer gives nothing and the slave goes malnourished. Meals: fed before it goes malnourished. Full: fed whenever"
            + " it is peckish. The overseer feeds from what it carries, then from your storages within 100 m of the desk.";
        string caption = "Food: " + RationName(pen.Ration) + (pen.Hunger is { } hunger ? $" (hunger {hunger * 100:0})" : "");
        tile.Children.Add(kit.Button(caption, DeskKit.Args("ration", pen.Cage), 8, top, width, ButtonHeight, tooltip: tip));
        return top + ButtonHeight;
    }

    /// <summary>
    /// The caravan button: each press sends the slave with the overseer or calls it home.
    /// </summary>
    float CaravanButton(UiNode tile, DeskKit kit, PenView pen, float top, float width)
    {
        const string tip = "Goes with the overseer: the overseer lets it out in locked leg irons and it follows in formation, eating from the overseer's"
            + " pack. Called home, it follows the overseer back to the desk. Its cage and work stay its own.";
        tile.Children.Add(kit.Button(CaravanCaption(pen.Follows), DeskKit.Args("caravan", pen.Cage), 8, top, width, ButtonHeight, tooltip: tip));
        return top + ButtonHeight;
    }

    /// <summary>
    /// The caravan button's caption.
    /// </summary>
    public static string CaravanCaption(bool follows) => "Caravan: " + (follows ? "goes with the overseer" : "stays home");

    /// <summary>
    /// A ration's name in the window.
    /// </summary>
    public static string RationName(Ration ration) => ration switch
    {
        Ration.Scraps => "scraps",
        Ration.Full => "full",
        _ => "meals",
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
    /// One line of text; the top of the next.
    /// </summary>
    float Line(UiNode tile, DeskKit kit, string text, float top, float width, string? style = null)
    {
        tile.Children.Add(kit.Label(text, 8, top, width, LineHeight, style));
        return top + LineHeight;
    }

    #endregion

    #region Add tile

    /// <summary>
    /// The tile that adds a pen: a button per cage or pole within reach that no desk runs.
    /// </summary>
    void AddTile(UiNode tile, DeskKit kit, DeskView desk, float width, float height)
    {
        float top = Line(tile, kit, "Add a cage or pole", 8, width, _styles.Head);
        if (desk.Cages.Count == 0)
        {
            Line(tile, kit, "No free cage or pole of yours", top, width, _styles.Hint);
            Line(tile, kit, "within 100 m of the desk", top + LineHeight, width, _styles.Hint);
            return;
        }

        int fits = (int)((height - top - 16) / (ButtonHeight + 4));
        foreach (var cage in desk.Cages.Take(fits))
        {
            tile.Children.Add(kit.Button(cage.Name, DeskKit.Args("add", cage.Id), 8, top, width, ButtonHeight, tooltip: "Run this cage from the desk."));
            top += ButtonHeight + 4;
        }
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
            _open = false;
            return;
        }

        if (_system()?.Views.GetValueOrDefault(_desk) is not { } desk) return;

        Act(parts, action.Text, desk);
    }

    /// <summary>
    /// A verb on the shown desk: assign, add, remove, name, work, start, stop, ration or caravan.
    /// </summary>
    void Act(string[] parts, string text, DeskView desk)
    {
        string cage = parts.Length > 1 ? parts[1] : "";
        var pen = desk.Pens.FirstOrDefault(p => p.Cage == cage);
        switch (parts[0])
        {
            case "assign": Send(new AssignOverseerCommand(desk.Site) { Tick = 0 }); break;
            case "add": Send(new AddPenCommand(desk.Site, cage) { Tick = 0 }); break;
            case "remove": Send(new RemovePenCommand(desk.Site, cage) { Tick = 0 }); break;
            case "name" when pen is not null: Rename(desk, pen, text); break;
            case "work" when pen is not null && int.TryParse(parts[2], out int index): Send(NextWork(desk, pen, index)); break;
            case "start" when pen is not null && int.TryParse(parts[2], out int by): Send(new SetHoursCommand(desk.Site, cage, pen.Start + by, pen.Stop) { Tick = 0 }); break;
            case "ration" when pen is not null: Send(new SetRationCommand(desk.Site, cage, NextRation(pen.Ration)) { Tick = 0 }); break;
            case "caravan" when pen is not null: Send(new SetFollowsCommand(desk.Site, cage, !pen.Follows) { Tick = 0 }); break;
            case "stop" when pen is not null && int.TryParse(parts[2], out int by): Send(new SetHoursCommand(desk.Site, cage, pen.Start, pen.Stop + by) { Tick = 0 }); break;
        }
    }

    /// <summary>
    /// Keeps the name being typed and sends it.
    /// </summary>
    void Rename(DeskView desk, PenView pen, string text)
    {
        _names[pen.Cage] = text;
        Send(new RenamePenCommand(desk.Site, pen.Cage, text) { Tick = 0 });
    }

    /// <summary>
    /// The command that moves a workplace slot to the next workplace in reach after the one it has, then to none.
    /// </summary>
    public static SetWorkCommand NextWork(DeskView desk, PenView pen, int index)
    {
        string? now = (uint)index < (uint)pen.Work.Count ? pen.Work[index]?.Id : null;
        int at = now is null ? -1 : desk.Workplaces.ToList().FindIndex(w => w.Id == now);
        string? next = at + 1 < desk.Workplaces.Count ? desk.Workplaces[at + 1].Id : null;
        return new SetWorkCommand(desk.Site, pen.Cage, index, next) { Tick = 0 };
    }

    #endregion
}
