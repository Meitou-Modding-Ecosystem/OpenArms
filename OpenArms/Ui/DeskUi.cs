using Meitou.Game.Ui;
using Meitou.Modding;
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
    /// The system of the running world.
    /// </summary>
    readonly Func<OverseerSystem?> _system;

    /// <summary>
    /// The desk's window.
    /// </summary>
    readonly DeskWindow _window;

    /// <summary>
    /// The interface over <paramref name="system"/>.
    /// </summary>
    public DeskUi(Func<OverseerSystem?> system, ModContext context)
    {
        _system = system;
        _window = new DeskWindow(system, context);
    }

    public string Id => ExtensionId;

    public void Register(UiRegistration registration)
    {
        registration.AddBuildingActions(Actions);
        registration.AddBuildingActions(PoleActions);
        registration.AddKeyInput(Key);
        _window.Register(registration);
    }

    /// <summary>
    /// The desk's panel button: none for another building or one the player does not own.
    /// </summary>
    IEnumerable<UiBuildingAction> Actions(UiBuildingContext context)
    {
        var building = context.Building;
        if (!building.Owned || building.Record != DeskRecords.Desk || building.SiteId is not { } site || _system() is null) return [];

        string caption = _window.Shows(site) ? "Close overseer desk" : "Manage overseer desk";
        return [new UiBuildingAction(caption, "The desk's overseer, its cages and poles, each slave's workplaces and work hours.", () => _window.Toggle(site))];
    }

    /// <summary>
    /// A travel pole's panel buttons: put the caravan's nearest slave on it, or take the one it holds off.
    /// </summary>
    IEnumerable<UiBuildingAction> PoleActions(UiBuildingContext context)
    {
        if (context.Building.SiteId is not { } site || _system()?.Poles.GetValueOrDefault(site) is not { } offer) return [];

        var actions = new List<UiBuildingAction>();
        if (offer.CanPole)
            actions.Add(new UiBuildingAction(PoleCaption, "Puts the caravan's slave nearest this pole on it, to keep it here a while. Its own cage stays its home.",
                () => context.Enqueue(new PoleCommand(site) { Tick = context.Tick })));
        if (offer.Holds)
            actions.Add(new UiBuildingAction(UnpoleCaption, "Takes the caravan's slave off this pole to follow the overseer again.",
                () => context.Enqueue(new UnpoleCommand(site) { Tick = context.Tick })));
        return actions;
    }

    /// <summary>
    /// The travel pole's buttons.
    /// </summary>
    public const string PoleCaption = "Put a caravan slave on the pole", UnpoleCaption = "Take the slave off the pole";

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
