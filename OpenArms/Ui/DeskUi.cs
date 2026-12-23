using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using OpenArms.Network;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The overseer desk's interface (docs/open-arms.md "Overseer desk"): its building panel button, which opens or closes the desk's window, and Esc to
/// close it.
/// </summary>
public sealed class DeskUi : IUiExtension
{
    /// <summary>
    /// The extension's id: apart from the mod's other extension (the reboot panel uses the mod id).
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".desk";

    /// <summary>
    /// The view on screen.
    /// </summary>
    readonly Func<OpenArmsView> _view;

    /// <summary>
    /// The desk's window.
    /// </summary>
    readonly DeskWindow _window;

    /// <summary>
    /// The merged game data.
    /// </summary>
    readonly Meitou.Data.GameDatabase _data;

    /// <summary>
    /// The interface over <paramref name="view"/>.
    /// </summary>
    public DeskUi(Func<OpenArmsView> view, ModContext context)
    {
        _view = view;
        _window = new DeskWindow(view, context);
        _data = context.Data;
    }

    public string Id => ExtensionId;

    /// <summary>
    /// Opens the desk's window on <paramref name="site"/> (from the Prisoners window), unless it shows it already.
    /// </summary>
    public void Open(string site)
    {
        if (!_window.Shows(site)) _window.Toggle(site);
    }

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Actions);
        registration.AddBuildingActions(PoleActions);
        registration.AddBuildingActions(AssignActions);
        registration.AddBuildingActions(SlaveWorkActions);
        registration.AddBuildingRows(CageRows);
        registration.AddMenuVerbs(ReturnRows);
        registration.AddKeyInput(Key);
        _window.Register(registration);
    }

    /// <summary>
    /// The desk's panel button: none for another building or one the player does not own.
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != DeskRecords.Desk || building.SiteId is not { } site) return [];

        string caption = _window.Shows(site) ? "Close overseer desk" : "Manage overseer desk";
        return [new UiBuildingAction(caption, ModText.Mark("The desk's overseer, its cages and poles, each slave's workplaces and work hours."), () => _window.Toggle(site)).At(PanelOrder.Own)];
    }

    /// <summary>
    /// A travel pole's panel buttons: put the caravan's nearest slave on it, or take the one it holds off.
    /// </summary>
    IEnumerable<UiBuildingAction> PoleActions(UiBuildingContext context)
    {
        if (context.Building.SiteId is not { } site || !_view().Poles.TryGetValue(site, out var offer)) return [];

        var actions = new List<UiBuildingAction>();
        if (offer.CanPole)
            actions.Add(new UiBuildingAction(PoleCaption, ModText.Mark("Puts the caravan's slave nearest this pole on it, to keep it here a while. Its own cage stays its home."),
                () => context.Enqueue(new PoleCommand(site) { Tick = context.Tick })).At(PanelOrder.Own));
        if (offer.Holds)
            actions.Add(new UiBuildingAction(UnpoleCaption, ModText.Mark("Takes the caravan's slave off this pole to follow the overseer again."),
                () => context.Enqueue(new UnpoleCommand(site) { Tick = context.Tick })).At(PanelOrder.Own));
        return actions;
    }

    /// <summary>
    /// A machine's panel button while a selected character leads a caravan: it works the machine and its slaves with it.
    /// </summary>
    IEnumerable<UiBuildingAction> AssignActions(UiBuildingContext context)
    {
        if (context.Building is not { SiteId: { } site, Record: { } record } || !Workplaces.Operable(_data, record)) return [];
        if (_view().CaravanLeaders is not { Count: > 0 } leaders) return [];
        if (context.Snapshot.Characters.FirstOrDefault(c => c.Selected && leaders.Contains(c.Id)) is not { } overseer) return [];

        return [new UiBuildingAction(AssignCaption, ModText.Mark("The overseer works this and its caravan's slaves work it too, as long as the overseer does."),
            () => context.Enqueue(new AssignSlavesCommand(site, overseer.Id) { Tick = context.Tick }))];
    }

    /// <summary>
    /// A workplace's panel buttons in a base with an overseer desk of the player's: Enable Slave Work adds it to the end of every cage's auto-work
    /// list on those desks, Disable Slave Work takes it off every such list.
    /// </summary>
    IEnumerable<UiBuildingAction> SlaveWorkActions(UiBuildingContext context)
    {
        if (context.Building is not { Owned: true, SiteId: { } site, Record: { } record } || !Workplaces.Operable(_data, record)) return [];

        var pens = _view().Desks.Values.Where(d => d.Workplaces.Any(w => w.Id == site)).SelectMany(d => d.Pens).ToList();
        if (pens.Count == 0) return [];

        return
        [
            new UiBuildingAction(EnableCaption, ModText.Mark("Adds this workplace to the end of the auto-work list of every cage your overseer desks run in this base."),
                () => context.Enqueue(new SlaveWorkCommand(site, true) { Tick = context.Tick })).At(PanelOrder.Own),
            new UiBuildingAction(DisableCaption, ModText.Mark("Takes this workplace off the auto-work list of every cage your overseer desks run in this base."),
                () => context.Enqueue(new SlaveWorkCommand(site, false) { Tick = context.Tick })).At(PanelOrder.Own),
        ];
    }

    /// <summary>
    /// A workplace's slave work buttons.
    /// </summary>
    public static readonly string EnableCaption = ModText.Mark("Enable Slave Work"), DisableCaption = ModText.Mark("Disable Slave Work");

    /// <summary>
    /// A cage's or pole's bars: the overseer desk that runs it, its overseer and the slave it belongs to (<see cref="CageAssignment"/>).
    /// </summary>
    IEnumerable<UiBuildingRow> CageRows(UiBuildingContext context)
    {
        if (context.Building.SiteId is not { } site || _view().Assigned.GetValueOrDefault(site) is not { } assignment) return [];

        return assignment.Rows().Select(row => new UiBuildingRow(row.Name, 0, "", row.Tooltip));
    }

    /// <summary>
    /// A slave's Put Back in Cage row, when the selection right-clicks a slave of the player's out of its cage (<see cref="HomeCages"/>): greyed
    /// while someone else is in its cage.
    /// </summary>
    IEnumerable<UiMenuVerb> ReturnRows(UiMenuTargetContext context) =>
        ReturnRow(_view(), context.Target, context.Selected, context.Enqueue, context.Tick, () => context.Shift) is { } row ? [row] : [];

    /// <summary>
    /// The Put Back in Cage row for <paramref name="target"/>, or null when it is no slave of the player's out of its own cage; <paramref name="shift"/>
    /// is read as the row is chosen, and puts it behind the carrier's orders.
    /// </summary>
    public static UiMenuVerb? ReturnRow(OpenArmsView view, UiMenuTarget target, IReadOnlyList<Meitou.Simulation.CharacterId> selected,
        Action<Meitou.Simulation.SimCommand> enqueue, long tick, Func<bool>? shift = null)
    {
        if (target is not { Kind: UiMenuTargetKind.Character, Character.Id: var slave } || !view.Homes.TryGetValue(slave, out var home)) return null;
        if (selected.Count == 0 || selected.Contains(slave)) return null;

        var characters = selected.ToList();
        void Choose() => enqueue(new ReturnToCageCommand(characters, slave, shift?.Invoke() == true) { Tick = tick });
        return new UiMenuVerb(ModText.Format(HomeCages.Caption, home.Name), Choose) { Unavailable = !home.Free };
    }

    /// <summary>
    /// The machine's button.
    /// </summary>
    public static readonly string AssignCaption = ModText.Mark("Assign slaves");

    /// <summary>
    /// The travel pole's buttons.
    /// </summary>
    public static readonly string PoleCaption = ModText.Mark("Put a caravan slave on the pole"), UnpoleCaption = ModText.Mark("Take the slave off the pole");

    /// <summary>
    /// Esc closes the window.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !_window.IsOpen) return false;

        _window.Close();
        return true;
    }
}
