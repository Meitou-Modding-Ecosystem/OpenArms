using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Modding;
using OpenArms.Network;
using OpenArms.Prisoners;

namespace OpenArms.Ui;

/// <summary>
/// The Prisoners window's way in (docs/open-arms.md "Prisoners window"): a line on the town panel of each of the player's bases with an overseer
/// desk, saying how many captives it holds and how many are restless, whose button opens the window; Esc closes it.
/// </summary>
public sealed class PrisonerUi : IUiExtension
{
    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".prisoners";

    /// <summary>
    /// The records on screen.
    /// </summary>
    readonly Func<PrisonerView> _records;

    /// <summary>
    /// The window.
    /// </summary>
    readonly PrisonerWindow _window;

    /// <summary>
    /// The interface over the desks' and the records' views; <paramref name="openDesk"/> opens a desk's own window.
    /// </summary>
    public PrisonerUi(Func<OpenArmsView> view, Func<PrisonerView> records, ModContext context, Action<string> openDesk)
    {
        _records = records;
        _window = new PrisonerWindow(view, records, context, openDesk);
    }

    public string Id => ExtensionId;

    public void Register(UiRegistration registration)
    {
        registration.AddTownPanelLines(Lines);
        registration.AddKeyInput(Key);
        _window.Register(registration);
    }

    /// <summary>
    /// The town panel's line: for a base of the player's with a desk, its counts and the button that opens or closes the window.
    /// </summary>
    IEnumerable<UiTownLine> Lines(UiTownContext context)
    {
        if (Line(_records(), context.Town.Number, context.Owned) is not { } history) return [];

        var town = context.Town;
        string value = ModText.Get(_window.Shows(town.Number) ? CloseCaption : OpenCaption);
        string tip = ModText.Format("{1}. Opens the overview of this base's desks and cages, the slaves' work and income, and volatility trends.",
            PrisonerWindow.Counts(history.Held, history.Restless));
        return [new UiTownLine(ModText.Get(Label), value, tip, () => _window.Toggle(town.Number, town.Owner, town.Name))];
    }

    /// <summary>
    /// The base's history when the panel shows a base of the player's that has a desk, else null (no line).
    /// </summary>
    public static TownHistory? Line(PrisonerView records, int town, bool owned) =>
        owned && town > 0 && records.Towns.GetValueOrDefault(town) is { Desks.Count: > 0 } history ? history : null;

    /// <summary>
    /// The line's label and its button's captions.
    /// </summary>
    public static readonly string Label = ModText.Mark("Prisoners"), OpenCaption = ModText.Mark("Open overview"), CloseCaption = ModText.Mark("Close overview");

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
