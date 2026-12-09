using Meitou.Modding;

namespace OpenArms;

/// <summary>
/// Whose lines a prisoner hears when Recruit Prisoners covers it too.
/// </summary>
public enum PrisonerLines
{
    /// <summary>
    /// Open Arms' lines; Recruit Prisoners' prisoner lines stay quiet.
    /// </summary>
    OpenArms,

    /// <summary>
    /// Recruit Prisoners' lines for the characters it covers; Open Arms speaks for everyone else.
    /// </summary>
    RecruitPrisoners,
}

/// <summary>
/// The player's settings (docs/open-arms.md "Settings"), shown under the mod's row on the Settings screen.
/// </summary>
public sealed class OpenArmsSettings
{
    /// <summary>
    /// The list's choices, in <see cref="PrisonerLines"/> order.
    /// </summary>
    public const string OpenArmsChoice = "Open Arms", RecruitPrisonersChoice = "Recruit Prisoners";

    /// <summary>
    /// Whose lines a prisoner Recruit Prisoners also covers hears, as the list shows it.
    /// </summary>
    [Setting("Prisoner lines", Hint = "With Recruit Prisoners installed too: whose lines its prisoners speak. Open Arms always speaks for the rest.",
        Options = [OpenArmsChoice, RecruitPrisonersChoice])]
    public string Lines { get; set; } = OpenArmsChoice;

    /// <summary>
    /// <see cref="Lines"/> as the conditions read it (<see cref="PrisonerChecks"/>), as the conversation opens.
    /// </summary>
    public PrisonerLines Voice => Lines == RecruitPrisonersChoice ? PrisonerLines.RecruitPrisoners : PrisonerLines.OpenArms;

    /// <summary>
    /// How many symbols a robot's whole reboot code has; the first round shows three and each round one more.
    /// </summary>
    [Setting("Reboot code length", Hint = "Symbols in a robot's whole reboot code. The first round shows three, and each round adds one.",
        Min = 3, Max = 8, Step = 1)]
    public int CodeLength { get; set; } = 6;

    /// <summary>
    /// Whether Capture (given on a body) leaves captives where they lie while no cage or pole is free, instead of carrying them. Capture in Town
    /// always does (<see cref="Capturing.CaptureRules.NeedsCage"/>).
    /// </summary>
    [Setting("Capture only into a free cage", Hint = "Capture given on a body picks nobody up while no cage or prisoner pole in reach is free. Capture in Town always waits for one.")]
    public bool CaptureNeedsCage { get; set; }
}
