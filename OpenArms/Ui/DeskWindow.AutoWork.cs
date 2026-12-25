using GutenStructure.Localisation;
using Meitou.Game.Ui;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The edits the auto-work screen makes to a pen's list (docs/open-arms.md "Auto-work"), kept apart for tests.
/// </summary>
public static class AutoList
{
    /// <summary>
    /// <paramref name="list"/> with <paramref name="site"/> put before the entry at <paramref name="before"/> (past the end: last), taken from
    /// where it was if it was there already.
    /// </summary>
    public static List<string> Insert(IReadOnlyList<string> list, string site, int before)
    {
        var result = list.ToList();
        int from = result.IndexOf(site);
        before = Math.Clamp(before, 0, result.Count);
        if (from >= 0)
        {
            result.RemoveAt(from);
            if (from < before) before--;
        }

        result.Insert(before, site);
        return result;
    }

    /// <summary>
    /// <paramref name="list"/> with <paramref name="site"/> added last when it is not there, else taken off.
    /// </summary>
    public static List<string> Toggle(IReadOnlyList<string> list, string site) =>
        list.Contains(site) ? [.. list.Where(s => s != site)] : [.. list, site];

    /// <summary>
    /// <paramref name="list"/> without <paramref name="site"/>.
    /// </summary>
    public static List<string> Remove(IReadOnlyList<string> list, string site) => [.. list.Where(s => s != site)];

    /// <summary>
    /// The workplaces whose caption has <paramref name="search"/> in it (any case; all for an empty search).
    /// </summary>
    public static List<WorkRow> Filter(IEnumerable<WorkRow> rows, string search) =>
        [.. rows.Where(r => search.Trim().Length == 0 || r.Caption.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))];
}

/// <summary>
/// The overseer desk window's auto-work screen (docs/open-arms.md "Auto-work"): the workplaces in the base on the left, searched by name, and the
/// cage's ordered auto-work list on the right. A workplace is dragged onto the list (before the entry it is dropped on, or last) or double-clicked
/// to add it; an entry is dragged to reorder it, dragged back to the left or double-clicked to take it off. The skills box tries the list best
/// skill first. Each change is sent at once.
/// </summary>
public sealed partial class DeskWindow
{
    /// <summary>
    /// The screen's size, pixels, and a row's step in its lists.
    /// </summary>
    const float AutoWidth = 1240, AutoHeight = 690, RowStep = ButtonHeight + 4;

    /// <summary>
    /// The node ids the drops are read by: the left panel, the list, and the prefix of an entry of the list (its index after it).
    /// </summary>
    const string PoolId = "openarms-auto-pool", ListId = "openarms-auto-list", EntryPrefix = "openarms-auto-entry-", SearchId = "openarms-auto-search";

    /// <summary>
    /// How far, pixels, the pointer must move with the button held for a press to be a drag, and how soon, milliseconds, a second press on the
    /// same row makes a double click.
    /// </summary>
    const float DragSlop = 6;

    /// <summary>
    /// How soon a second press on the same row makes a double click, milliseconds.
    /// </summary>
    const long DoubleClickMs = 450;

    /// <summary>
    /// The pen the screen is open for, its list as edited here, and whether it is tried best skill first; null while closed.
    /// </summary>
    (string Cage, List<string> Sites, bool BySkill)? _auto;

    /// <summary>
    /// The search typed.
    /// </summary>
    string _search = "";

    /// <summary>
    /// The row held: whether it is an entry of the list, and its workplace; null for none.
    /// </summary>
    (bool FromList, string Site)? _held;

    /// <summary>
    /// Whether the row held has moved far enough to be a drag, and the node under the pointer.
    /// </summary>
    bool _dragging;

    /// <summary>
    /// The node under the pointer while dragging.
    /// </summary>
    string _over = "";

    /// <summary>
    /// The last press on a row: its argument and when, for double clicks.
    /// </summary>
    (string Argument, long At) _lastPress;

    /// <summary>
    /// The auto-work list copied, and its skills box; null before a copy.
    /// </summary>
    (List<string> Sites, bool BySkill)? _clipboard;

    /// <summary>
    /// The help at the screen's foot.
    /// </summary>
    public static readonly string AutoHelp = ModText.Mark("Drag a workplace from the left onto the list, or double-click it, to add it; drop it on an entry"
        + " to put it in front of that one. Drag entries to change their order; drag one back to the left, or double-click it, to take it off. The"
        + " slave works its primary work while that has work and a free place. Otherwise it goes down this list to the first workplace with work and"
        + " a free place, works there until that work is done or for at least an hour, then tries higher ones again. With no primary work it starts"
        + " here. Decide based on work skills tries the workplaces that use the slave's best skills first, in list order.");

    /// <summary>
    /// The skills box's tooltip.
    /// </summary>
    static readonly string SkillsTip = ModText.Mark("Ticked: the slave tries the workplaces that use its best skill first, then its next best, and so on, in"
        + " list order among equals. Unticked: it goes down the list as it is.");

    /// <summary>
    /// Opens the screen for a pen with its list as the view has it.
    /// </summary>
    void OpenAuto(PenView pen)
    {
        (_choosing, _picking, _helping, _assigning) = (false, null, false, false);
        _auto = (pen.Cage, [.. (pen.Auto ?? []).Select(c => c.Id)], pen.BySkill);
        _search = "";
        _held = null;
        _dragging = false;
    }

    /// <summary>
    /// The screen over the tiles while it is open for a pen the desk still has.
    /// </summary>
    void AutoWork(UiNode window, DeskKit kit, DeskView desk)
    {
        if (_auto is not { } auto || desk.Pens.FirstOrDefault(p => p.Cage == auto.Cage) is not { } pen) return;

        var box = kit.Box((Width - AutoWidth) / 2, (_height - AutoHeight) / 2, AutoWidth, AutoHeight, _styles.Window);
        string title = pen.Slave.Length > 0 ? ModText.Format("Auto-Work for {1} ({2})", pen.Name, pen.Slave) : ModText.Format("Auto-Work for {1}", pen.Name);
        box.Children.Add(kit.Label(title, Margin, 12, AutoWidth - Margin * 3 - 34, 30, _styles.Title));
        box.Children.Add(kit.Button("×", DeskKit.Args("auto-close"), AutoWidth - Margin - 34, 12, 34, 30));

        var rows = WorkPicker.Rows(desk.Workplaces, pen.Skills);
        var names = rows.ToDictionary(r => r.Id, r => r.Caption);
        float poolWidth = PoolWidth(rows), right = Margin + poolWidth + 24, rightWidth = AutoWidth - right - Margin;
        var help = DeskKit.Wrap(ModText.Get(AutoHelp), AutoWidth - Margin * 2);
        float helpTop = AutoHeight - Margin - help.Count * HelpLine, listHeight = helpTop - 8 - 90;

        Search(box, kit, poolWidth);
        Pool(box, kit, rows, pen, auto.Sites, poolWidth, listHeight);
        Order(box, kit, names, auto, right, rightWidth, listHeight);
        for (int i = 0; i < help.Count; i++) box.Children.Add(kit.Label(help[i], Margin, helpTop + i * HelpLine, AutoWidth - Margin * 2, HelpLine, _styles.Hint));
        window.Children.Add(box);
    }

    /// <summary>
    /// The left panel's width: wide enough for the longest workplace's caption, within bounds that leave the list room.
    /// </summary>
    static float PoolWidth(IEnumerable<WorkRow> rows)
    {
        float widest = rows.Select(r => ModText.Get(r.Caption).Length).DefaultIfEmpty(20).Max() * 7.2f * 0.9f;
        return Math.Clamp(widest + 40, 320, AutoWidth - Margin * 2 - 24 - 420);
    }

    /// <summary>
    /// The search box at the top left, with its hint while empty.
    /// </summary>
    void Search(UiNode box, DeskKit kit, float width)
    {
        box.Children.Add(new UiNode(SearchId, UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(width, ButtonHeight, Left: Margin, Top: 52),
            Style = _styles.Field,
            Text = _search,
            MaxLength = 40,
            Action = _styles.Action,
            Argument = DeskKit.Args("auto-search"),
        });
        if (_search.Length == 0) box.Children.Add(kit.Label(ModText.Mark("Search workbenches and jobs…"), Margin + 6, 52, width - 12, ButtonHeight, _styles.Hint));
    }

    /// <summary>
    /// The left panel: every workplace in the base the search matches, by name; those on the list ticked, the primary work greyed.
    /// </summary>
    void Pool(UiNode box, DeskKit kit, List<WorkRow> rows, PenView pen, List<string> sites, float width, float height)
    {
        var pool = new UiNode(PoolId, UiNodeKind.ScrollView) { Placement = new UiPlacement(width, height, Left: Margin, Top: 90), Style = _styles.Tile };
        var shown = AutoList.Filter(rows, _search);
        for (int i = 0; i < shown.Count; i++)
        {
            var row = shown[i];
            bool primary = row.Id == pen.Primary?.Id;
            string caption = primary ? ModText.Format("{1} (primary work)", row.Caption) : (sites.Contains(row.Id) ? "[x] " : "[ ] ") + row.Caption;
            pool.Children.Add(kit.Button(caption, DeskKit.Args("auto-pool", row.Id), 4, 4 + i * RowStep, width - 26, ButtonHeight, !primary,
                id: "openarms-auto-pool-" + i, pointer: UiPointerEvents.Drag | UiPointerEvents.Release));
        }

        if (rows.Count == 0) pool.Children.Add(kit.Label(ModText.Mark("No workplace in this base"), 8, 4, width - 26, LineHeight, _styles.Hint));
        else if (shown.Count == 0) pool.Children.Add(kit.Label(ModText.Mark("Nothing matches the search"), 8, 4, width - 26, LineHeight, _styles.Hint));
        box.Children.Add(pool);
    }

    /// <summary>
    /// The right side: its heading (or what is being dragged), the skills box and the ordered list, with a marker where a drop would go.
    /// </summary>
    void Order(UiNode box, DeskKit kit, Dictionary<string, string> names, (string Cage, List<string> Sites, bool BySkill) auto, float left, float width,
        float height)
    {
        const float skills = 300;
        string head = _dragging && _held is { } held ? ModText.Format("Moving {1}", names.GetValueOrDefault(held.Site, held.Site))
            : ModText.Get(ModText.Mark("Work order (tried from the top)"));
        box.Children.Add(kit.Label(head, left, 52, width - skills - Gap, ButtonHeight, _styles.Head));
        box.Children.Add(kit.Button((auto.BySkill ? "[x] " : "[ ] ") + ModText.Get(SkillsCaption), DeskKit.Args("auto-skills"), left + width - skills, 52, skills,
            ButtonHeight, tooltip: SkillsTip));

        var list = new UiNode(ListId, UiNodeKind.ScrollView) { Placement = new UiPlacement(width, height, Left: left, Top: 90), Style = _styles.Tile };
        for (int i = 0; i < auto.Sites.Count; i++)
        {
            string site = auto.Sites[i];
            string caption = $"{i + 1}. {names.GetValueOrDefault(site, ModText.Get(ModText.Mark("(gone)")))}";
            list.Children.Add(kit.Button(caption, DeskKit.Args("auto-entry", site), 4, 4 + i * RowStep, width - 26, ButtonHeight,
                id: EntryPrefix + i, pointer: UiPointerEvents.Drag | UiPointerEvents.Release));
        }

        if (DropAt(auto.Sites.Count) is { } at)
            list.Children.Add(new UiNode(kit.Id("marker")) { Placement = new UiPlacement(width - 26, 3, Left: 4, Top: 1 + at * RowStep), Style = _styles.Marker, Pickable = false });
        if (auto.Sites.Count == 0)
            list.Children.Add(kit.Label(ModText.Mark("Drag workplaces here"), 8, 4, width - 26, LineHeight, _styles.Hint));
        box.Children.Add(list);
    }

    /// <summary>
    /// The skills box's caption.
    /// </summary>
    public static readonly string SkillsCaption = ModText.Mark("Decide based on work skills");

    /// <summary>
    /// Where a drop now would put the row dragged on a list of <paramref name="count"/> entries: before the entry under the pointer, last over the
    /// list's empty space; null when not dragging over the list.
    /// </summary>
    int? DropAt(int count)
    {
        if (!_dragging || _held is null) return null;
        if (_over == ListId) return count;
        if (_over.StartsWith(EntryPrefix, StringComparison.Ordinal) && int.TryParse(_over[EntryPrefix.Length..], out int i)) return Math.Clamp(i, 0, count);

        return null;
    }

    /// <summary>
    /// The screen's verbs: close, search, the skills box, and the rows' presses, drags and releases. Answers whether it was one.
    /// </summary>
    bool AutoAction(UiActionContext action, string[] parts)
    {
        switch (parts[0])
        {
            case "auto-close":
                _auto = null;
                return true;
            case "auto-search":
                _search = action.Text;
                return true;
            case "auto-skills" when _auto is { } a:
                Save(a.Sites, !a.BySkill);
                return true;
            case "auto-pool" or "auto-entry" when _auto is not null && parts.Length > 1:
                Row(action, parts[0] == "auto-entry", parts[1]);
                return true;
        }

        return false;
    }

    /// <summary>
    /// A row's pointer event: a press holds it (a second soon after on the same row adds or takes it off), a drag past the slop moves it, a
    /// release drops it.
    /// </summary>
    void Row(UiActionContext action, bool fromList, string site)
    {
        if (_auto is not { } auto) return;

        switch (action.Kind)
        {
            case UiEventKind.Press:
                long now = Environment.TickCount64;
                bool twice = _lastPress.Argument == action.Argument && now - _lastPress.At <= DoubleClickMs;
                _lastPress = twice ? ("", 0) : (action.Argument, now);
                (_held, _dragging, _over) = (twice ? null : (fromList, site), false, "");
                if (twice) Save(fromList ? AutoList.Remove(auto.Sites, site) : AutoList.Toggle(auto.Sites, site), auto.BySkill);
                break;
            case UiEventKind.Drag when _held is not null:
                _dragging |= System.Numerics.Vector2.Distance(action.Position, action.Start) >= DragSlop;
                _over = action.Over;
                break;
            case UiEventKind.Release when _held is { } held:
                if (_dragging) Drop(auto, held, action.Over);
                (_held, _dragging, _over) = (null, false, "");
                break;
        }
    }

    /// <summary>
    /// Drops the row held on <paramref name="over"/>: onto the list (before an entry, or last) or, from the list, back onto the left panel.
    /// </summary>
    void Drop((string Cage, List<string> Sites, bool BySkill) auto, (bool FromList, string Site) held, string over)
    {
        _over = over;
        _dragging = true;
        if (DropAt(auto.Sites.Count) is { } at) Save(AutoList.Insert(auto.Sites, held.Site, at), auto.BySkill);
        else if (held.FromList && (over == PoolId || over.StartsWith(PoolId + "-", StringComparison.Ordinal))) Save(AutoList.Remove(auto.Sites, held.Site), auto.BySkill);
    }

    /// <summary>
    /// Keeps the edited list and sends it.
    /// </summary>
    void Save(List<string> sites, bool bySkill)
    {
        if (_auto is not { } auto || _view().Desks.GetValueOrDefault(_desk) is not { } desk) return;

        _auto = (auto.Cage, sites, bySkill);
        Send(new SetAutoWorkCommand(desk.Site, auto.Cage, sites, bySkill) { Tick = 0 });
    }
}
