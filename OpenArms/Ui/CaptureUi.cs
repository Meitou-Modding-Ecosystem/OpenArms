using Meitou.Game.Ui;
using Meitou.Simulation;
using OpenArms.Capturing;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// The Capture menu rows (docs/open-arms.md "Capturing"): Capture on a downed hostile, Capture in Town on a cage, pole or overseer desk, both
/// greyed while no selected character carries shackles. Choosing one gives the job to the selected characters carrying shackles; Shift gives it to
/// all of them, and they fetch shackles from a desk. Capture takes the downed hostile chosen on first; Capture in Town works round the building.
/// Take Out shows on a prisoner in one of the player's cages or poles, or on that cage, and sends the nearest selected carrier to lift it out.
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
        if (context.Selected.Count == 0) return [];

        var selected = context.Selected.ToList();
        var rows = new List<UiMenuVerb>();
        if (Target(context.Target, view, holding) is { } target)
        {
            void Choose() => context.Enqueue(new CaptureCommand(selected, target.Character, context.Shift, target.Site) { Tick = context.Tick });
            rows.Add(Row(view, selected, target.Site is null ? CaptureRules.Name : CaptureRules.TownName, Choose));
        }

        if (TakeOutTarget(context.Target, view) is { } prisoner)
        {
            void Take() => context.Enqueue(new TakeOutCommand(selected, prisoner.Character, prisoner.Site) { Tick = context.Tick });
            rows.Add(new UiMenuVerb(TakeOut.Name, Take));
        }

        return rows;
    }

    /// <summary>
    /// What Take Out is on: a prisoner in one of the player's cages or poles, or such an occupied cage, pole or its building; null when it shows no
    /// row.
    /// </summary>
    public static (CharacterId Character, string? Site)? TakeOutTarget(UiMenuTarget target, CaptureView view) => target switch
    {
        { Kind: UiMenuTargetKind.Character, Character.Id: var id } when view.Caged.Contains(id) => (id, null),
        { Kind: UiMenuTargetKind.Building or UiMenuTargetKind.Furniture, Id: { } site } when view.Occupied.Contains(site) => (CharacterId.None, site),
        _ => null,
    };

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
