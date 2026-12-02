using Meitou.Game.Ui;
using Meitou.Simulation;
using OpenArms.Capturing;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The Capture jobs' menu rows (docs/open-arms.md "Capturing"): Capture on a downed hostile, Capture in Town on a cage, pole or overseer desk,
/// greyed while no selected character carries shackles. Choosing one gives the job to the selected characters carrying shackles; Shift gives it to
/// all of them, and they fetch shackles from a desk. Capture takes the downed hostile chosen on first; Capture in Town works round the building.
/// </summary>
/// <param name="system">The system of the running world.</param>
/// <param name="holding">The cage and pole records (<see cref="CaptureCages.Records"/>).</param>
public sealed class CaptureUi(Func<CaptureSystem?> system, IReadOnlySet<string> holding) : IUiExtension
{
    #region Registration

    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".capture";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration) => registration.AddMenuVerbs(Verbs);

    #endregion

    #region Row

    /// <summary>
    /// The row, when a selection right-clicks a downed hostile, or a cage, pole or desk.
    /// </summary>
    public IEnumerable<UiMenuVerb> Verbs(UiMenuTargetContext context)
    {
        var view = View;
        if (context.Selected.Count == 0 || Target(context.Target, view, holding) is not { } target) return [];

        var selected = context.Selected.ToList();
        void Choose() => context.Enqueue(new CaptureCommand(selected, target.Character, context.Shift, target.Site) { Tick = context.Tick });
        return [Row(view, selected, target.Site is null ? CaptureRules.Name : CaptureRules.TownName, Choose)];
    }

    /// <summary>
    /// The row for a selection: greyed while none of it carries shackles.
    /// </summary>
    public static UiMenuVerb Row(CaptureView view, IReadOnlyList<CharacterId> selected, string caption, Action choose) =>
        new(caption, choose) { Unavailable = !selected.Any(view.Armed.Contains) };

    /// <summary>
    /// What a row is on: the downed hostile right-clicked (Capture), or the cage, pole or desk (Capture in Town); null when it shows no row.
    /// </summary>
    public static (CharacterId Character, string? Site)? Target(UiMenuTarget target, CaptureView view, IReadOnlySet<string> holding) => target switch
    {
        { Kind: UiMenuTargetKind.Character, Character.Id: var id } when view.Downed.Contains(id) => (id, null),
        { Kind: UiMenuTargetKind.Building or UiMenuTargetKind.Furniture, Id: { } site, Record: { } record }
            when record == DeskRecords.Desk || holding.Contains(record) => (CharacterId.None, site),
        _ => null,
    };

    /// <summary>
    /// What the row reads now.
    /// </summary>
    CaptureView View => system()?.View ?? CaptureView.Empty;

    #endregion
}
