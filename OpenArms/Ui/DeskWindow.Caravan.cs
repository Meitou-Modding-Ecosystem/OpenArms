using GutenStructure.Localisation;
using Meitou.Game.Ui;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The overseer desk window's caravan behaviour screen (docs/open-arms.md "Caravan behaviour"): what a cage's slave does with the overseer's
/// caravan, the town picked for the desk's sales, rentals and hand-ins, and how the overseer takes the desk's caravan missions in turn.
/// </summary>
public sealed partial class DeskWindow
{
    /// <summary>
    /// The screen's size, pixels, and its left column's width.
    /// </summary>
    const float CaravanWidth = 1000, CaravanHeight = 640, KindsWidth = 330;

    /// <summary>
    /// The pen the screen is open for; null while closed.
    /// </summary>
    string? _caravanCage;

    /// <summary>
    /// The behaviours the screen offers, in its order.
    /// </summary>
    public static readonly IReadOnlyList<CaravanKind> Kinds =
    [
        CaravanKind.Home, CaravanKind.Follow, CaravanKind.MineCopper, CaravanKind.MineStone, CaravanKind.MineIron, CaravanKind.Rent, CaravanKind.Sell,
        CaravanKind.Police,
    ];

    /// <summary>
    /// A behaviour's name on the screen.
    /// </summary>
    public static string KindName(CaravanKind kind) => ModText.Get(kind switch
    {
        CaravanKind.Follow => ModText.Mark("Go with the Overseer"),
        CaravanKind.MineCopper => ModText.Mark("Mine Nearby Copper"),
        CaravanKind.MineStone => ModText.Mark("Mine Nearby Stone"),
        CaravanKind.MineIron => ModText.Mark("Mine Nearby Iron"),
        CaravanKind.Rent => ModText.Mark("Rent"),
        CaravanKind.Sell => ModText.Mark("Sell"),
        CaravanKind.Police => ModText.Mark("Turn in to Police"),
        _ => ModText.Mark("Stay Home"),
    });

    /// <summary>
    /// A mission's name in the rotation line; none is a day of base work.
    /// </summary>
    public static string MissionName(Mission mission) => ModText.Get(mission switch
    {
        Mission.Market => ModText.Mark("sell"),
        Mission.Rent => ModText.Mark("rent"),
        Mission.MineCopper => ModText.Mark("mine copper"),
        Mission.MineIron => ModText.Mark("mine iron"),
        Mission.MineStone => ModText.Mark("mine stone"),
        Mission.LawEnforcement => ModText.Mark("turn in to police"),
        _ => ModText.Mark("base work"),
    });

    /// <summary>
    /// The rotation as the screen writes it: base work between each caravan mission when the pens have base work, then today's.
    /// </summary>
    public static string RotationText(IReadOnlyList<Mission> rotation, bool baseWork)
    {
        if (rotation.Count == 0) return ModText.Get(ModText.Mark("No cage of this desk goes on a caravan mission: every day is base work."));

        var days = rotation.SelectMany(m => baseWork ? (Mission[])[Mission.None, m] : [m]).Select(MissionName);
        return ModText.Format("Rotation: {1}, then again.", string.Join(", ", days));
    }

    /// <summary>
    /// How the overseer runs a desk's caravan missions, at the screen's foot.
    /// </summary>
    public static readonly string CaravanHelp = ModText.Mark("Each cage picks its own caravan behaviour. When one overseer runs cages with different caravan"
        + " missions, or caravan missions and slave work at the base, it runs one mission a day, taking the missions in the order of the cages on the"
        + " desk, and between missions it keeps every slave at the base for a day of its primary or auto-work. On a mission's day only the slaves of"
        + " that mission go; the rest work at the base. A trip that takes longer than a day finishes before the next day is planned. Go with the Overseer"
        + " follows the mission of the overseer's job, or goes wherever you send the overseer.");

    /// <summary>
    /// The screen over the tiles while it is open for a pen the desk still has.
    /// </summary>
    void CaravanScreen(UiNode window, DeskKit kit, DeskView desk)
    {
        if (_caravanCage is not { } cage || desk.Pens.FirstOrDefault(p => p.Cage == cage) is not { } pen) return;

        var box = kit.Box((Width - CaravanWidth) / 2, (_height - CaravanHeight) / 2, CaravanWidth, CaravanHeight, _styles.Window);
        string title = pen.Slave.Length > 0 ? ModText.Format("Caravan behavior for {1} ({2})", pen.Name, pen.Slave) : ModText.Format("Caravan behavior for {1}", pen.Name);
        box.Children.Add(kit.Label(title, Margin, 12, CaravanWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("caravan-close"), CaravanWidth - Margin - 34, 12, 34, 30));

        float top = 52;
        for (int i = 0; i < Kinds.Count; i++)
        {
            var kind = Kinds[i];
            string caption = (pen.Caravan == kind ? "[x] " : "[ ] ") + KindName(kind);
            box.Children.Add(kit.Button(caption, DeskKit.Args("caravan-set", pen.Cage, ((byte)kind).ToString()), Margin, top + i * (ButtonHeight + 4),
                KindsWidth, ButtonHeight, pen.Caravan != kind));
        }

        float right = Margin * 2 + KindsWidth, rightWidth = CaravanWidth - right - Margin;
        var help = DeskKit.Wrap(ModText.Get(CaravanHelp), CaravanWidth - Margin * 2);
        float footTop = CaravanHeight - Margin - (help.Count + 2) * HelpLine;
        Towns(box, kit, desk, pen, right, rightWidth, footTop - 8 - top);

        bool baseWork = desk.Pens.Any(p => p.Primary is not null || p.Auto is { Count: > 0 });
        box.Children.Add(kit.Label(RotationText(desk.Rotation, baseWork), Margin, footTop, CaravanWidth - Margin * 2, HelpLine, _styles.Head));
        box.Children.Add(kit.Label(ModText.Format("Today: {1}", MissionName(desk.Today)), Margin, footTop + HelpLine, CaravanWidth - Margin * 2, HelpLine,
            _styles.Good));
        for (int i = 0; i < help.Count; i++)
            box.Children.Add(kit.Label(help[i], Margin, footTop + (i + 2) * HelpLine, CaravanWidth - Margin * 2, HelpLine, _styles.Hint));
        window.Children.Add(box);
    }

    /// <summary>
    /// The right side: for a sale, rental or hand-in, the towns the desk's trips may go to, the default (nearest) first; for another behaviour,
    /// where it goes.
    /// </summary>
    void Towns(UiNode box, DeskKit kit, DeskView desk, PenView pen, float left, float width, float height)
    {
        var mission = Missions.MissionOf(pen.Caravan);
        if (!Missions.Deals(mission))
        {
            string where = pen.Caravan switch
            {
                CaravanKind.Home => ModText.Mark("Stays at the base and does its primary or auto-work."),
                CaravanKind.Follow => ModText.Mark("Goes on the mission of the overseer's job, or wherever you send the overseer."),
                _ => ModText.Mark("Mines the nearest node of that ore, yours or nobody's, through its work hours."),
            };
            foreach (var (line, i) in DeskKit.Wrap(ModText.Get(where), width).Select((l, i) => (l, i)))
                box.Children.Add(kit.Label(line, left, 52 + i * HelpLine, width, HelpLine, _styles.Hint));
            return;
        }

        var offered = desk.Destinations.FirstOrDefault(d => d.Mission == mission);
        box.Children.Add(kit.Label(ModText.Get(ModText.Mark("Town to go to (for every cage of this desk with this behavior)")), left, 52, width,
            ButtonHeight, _styles.Head));
        var list = new UiNode("openarms-caravan-towns", UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(width, height - ButtonHeight - 4, Left: left, Top: 52 + ButtonHeight + 4),
            Style = _styles.Tile,
        };
        string arg = ((byte)mission).ToString();
        string? picked = offered?.Picked;
        bool known = picked is not null && offered!.Towns.Any(t => t.Id == picked);
        list.Children.Add(kit.Button((known ? "[ ] " : "[x] ") + ModText.Get(ModText.Mark("Nearest (default)")), DeskKit.Args("caravan-town", arg, ""), 4, 4,
            width - 26, ButtonHeight, known));
        var towns = offered?.Towns ?? [];
        for (int i = 0; i < towns.Count; i++)
        {
            bool on = towns[i].Id == picked;
            list.Children.Add(kit.Button((on ? "[x] " : "[ ] ") + towns[i].Name, DeskKit.Args("caravan-town", arg, towns[i].Id), 4, 4 + (i + 1) * RowStep,
                width - 26, ButtonHeight, !on));
        }

        if (towns.Count == 0)
            list.Children.Add(kit.Label(ModText.Mark("No town that deals in this is known near the desk yet."), 8, 4 + RowStep, width - 26, LineHeight, _styles.Hint));
        box.Children.Add(list);
    }
}
