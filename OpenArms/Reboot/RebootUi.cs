using Meitou.Localisation;
using Meitou.Game.Ui;

namespace OpenArms.Reboot;

/// <summary>
/// Shows a robot's reboot code in its lines (<see cref="RebootAttempts.CodeToken"/>).
/// </summary>
public sealed class RebootUi(RebootAttempts attempts) : IUiExtension
{
    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".reboot";

    public string Id => ExtensionId;

    public void Register(UiRegistration registration) => registration.AddDialogueToken(Token);

    /// <summary>
    /// The code token's text for the robot saying the line.
    /// </summary>
    string? Token(DialogueTokenContext context) => attempts.Token(context.Token, context.Dialogue.Speaker.Character);
}
