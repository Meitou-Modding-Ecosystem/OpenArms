using Meitou.Game.Ui;
using Meitou.Localisation;
using OpenArms.Network;
using OpenArms.Overseeing;

namespace OpenArms.Ui;

/// <summary>
/// A caravan on a mission's trip in the interface (docs/open-arms.md "Missions"): the overseer's status in its character panel names what it is
/// doing and the town it heads for, and its slaves' lines name that town through <c>/OPENARMS_TOWN/</c>.
/// </summary>
/// <param name="view">The view on screen, for the status.</param>
/// <param name="errands">The errands the overseers' system published last, for the token: lines are worked out where the world runs.</param>
public sealed class CaravanUi(Func<OpenArmsView> view, Func<CaravanErrands> errands) : IUiExtension
{
    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".caravan";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration)
    {
        registration.AddCharacterStatus(context => view().Errands.StatusOf(context.Id));
        registration.AddDialogueToken(Token);
    }

    /// <summary>
    /// The town token's text for the slave saying the line.
    /// </summary>
    string? Token(DialogueTokenContext context) => errands().Token(context.Token, context.Dialogue.Speaker.Character);
}
