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

    /// <summary>
    /// Whether a capturer shackles a downed hostile while no cage or pole in reach is free for it (on by default); off, the downed hostiles wait
    /// for a free one, so no pair goes on a captive left on the ground or carried.
    /// </summary>
    [Setting("Shackle with no free cage", Hint = "Capturers shackle downed hostiles even while no cage or prisoner pole in reach is free. Off, they wait for a free one and spend no shackles on captives left lying or carried.")]
    public bool ShackleUncaged { get; set; } = true;

    /// <summary>
    /// The Capture settings as the job reads them.
    /// </summary>
    public Capturing.CaptureSettings Capture => new(CaptureNeedsCage, ShackleUncaged);

    /// <summary>
    /// The Engineering an overseer's lock trains, in percent of one lockpicking roll's training of Lockpicking.
    /// </summary>
    [Setting("Locking XP", Hint = "How much Engineering an overseer gains for each cage it locks, in percent. At 100 a lock trains as much as one lockpicking try.",
        Min = 0, Max = 300, Step = 25)]
    public int LockingXp { get; set; } = 100;

    /// <summary>
    /// How much a better cage lowers an overseer's chance of locking it well, in percent of the usual.
    /// </summary>
    [Setting("Lock check difficulty", Hint = "How much a better cage makes an overseer's lock check harder, in percent. At 0 every cage is as easy to lock well as a Prisoner Cage.",
        Min = 0, Max = 200, Step = 25)]
    public int LockDifficulty { get; set; } = 100;

    /// <summary>
    /// The lock settings as the overseers read them.
    /// </summary>
    public Overseeing.LockSettings Locking => new(LockingXp, LockDifficulty);

    /// <summary>
    /// How much a captive's best combat stat lowers its chance of accepting the offer to join, in percent of the stat (docs/open-arms.md
    /// "Volatility and resistance"). 0 leaves the chance at 100 minus resistance.
    /// </summary>
    [Setting("Recruit difficulty from combat skill",
        Hint = "How much a captive's best combat stat lowers its chance of accepting the offer to join, in percent of the stat. "
            + "At 100 a fighter whose best stat is 60 has a 60 points lower chance. At 0 combat skill makes no difference.",
        Min = 0, Max = 300, Step = 25)]
    public int RecruitCombatScale { get; set; }

    /// <summary>
    /// Whether captives the game marks as unique characters can be offered a place (docs/open-arms.md "Unique characters").
    /// </summary>
    [Setting("Recruit unique characters",
        Hint = "Off: captives the game marks as unique characters, such as named bosses, get no offer to join. "
            + "Prisoner lines of their own from the game or another mod still work.")]
    public bool RecruitUniques { get; set; } = true;

    /// <summary>
    /// How often a captive stronger than the player's fighters refuses the offer to join, in percent of its odds of beating them (docs/open-arms.md
    /// "Strength"). 0 turns the check off.
    /// </summary>
    [Setting("Strong captives refuse",
        Hint = "How often a captive stronger than your fighters refuses to join, in percent of its odds of beating them. "
            + "At 100 a captive as strong as your fighters refuses half the time. At 0 strength makes no difference.",
        Min = 0, Max = 200, Step = 25)]
    public int StrengthRefusal { get; set; } = 100;

    /// <summary>
    /// The choices of <see cref="StrengthMeasure"/>.
    /// </summary>
    public const string BestFiveChoice = "Best five", ChampionChoice = "Champion", FactionChoice = "Whole faction";

    /// <summary>
    /// Which of the faction's numbers a captive measures itself against.
    /// </summary>
    [Setting("Captives compare themselves with",
        Hint = "Best five: the typical fighter among your five strongest. Champion: your one strongest fighter. "
            + "Whole faction: everyone able to fight, together.",
        Options = [BestFiveChoice, ChampionChoice, FactionChoice])]
    public string StrengthMeasure { get; set; } = BestFiveChoice;

    /// <summary>
    /// The resistance floor at warden tier 0 (docs/open-arms.md "Warden experience"); 0 turns warden experience off.
    /// </summary>
    [Setting("Warden floor",
        Hint = "The lowest a captive's resistance falls until you earn warden experience with its faction by selling its people or turning them in. "
            + "Each of four warden tiers lowers it by a quarter, to 0. At 0 warden experience is off.",
        Min = 0, Max = 100, Step = 5)]
    public int WardenFloor { get; set; } = 80;

    /// <summary>
    /// The warden experience of the first tier, in strength points; each later tier needs twice the last step.
    /// </summary>
    [Setting("Warden experience for the first tier",
        Hint = "The strength points of prisoners of one faction you must sell or turn in to reach warden tier 1 with it. "
            + "Tiers 2, 3 and 4 need 3, 7 and 15 times as much.",
        Min = 250, Max = 5000, Step = 250)]
    public int WardenFirstTier { get; set; } = 1000;

    /// <summary>
    /// The share of a faction's warden experience a lost reckoning costs, in percent.
    /// </summary>
    [Setting("Warden experience lost to a raid",
        Hint = "When a faction's raid to take its people back beats your outpost, you lose this share of your warden experience with it.",
        Min = 0, Max = 100, Step = 5)]
    public int WardenLoss { get; set; } = 25;

    /// <summary>
    /// The warden settings as warden experience reads them.
    /// </summary>
    public Warden.WardenSettings Warden => new(WardenFloor, WardenFirstTier, WardenLoss);

    /// <summary>
    /// The strength settings as the offer reads them.
    /// </summary>
    public OpenArms.Strength.StrengthSettings StrengthCheck => new(StrengthRefusal, StrengthMeasure switch
    {
        ChampionChoice => OpenArms.Strength.Measure.Champion,
        FactionChoice => OpenArms.Strength.Measure.Faction,
        _ => OpenArms.Strength.Measure.BestFive,
    });

    /// <summary>
    /// With KenZzz loaded, the least stamina an overseer leads a caravan out with (docs/open-arms.md "With KenZzz").
    /// </summary>
    [Setting("Overseer Caravan Minimum Stamina", Hint = "With KenZzz: an overseer with less stamina than this stays home instead of leading a caravan out.",
        Min = 0, Max = 100, Step = 5, VisibleWhen = nameof(KenZzzLoaded))]
    public int CaravanStamina { get; set; } = Overseeing.Missions.DefaultCaravanStamina;

    /// <summary>
    /// Whether KenZzz is loaded, in either load order: shows <see cref="CaravanStamina"/>.
    /// </summary>
    public bool KenZzzLoaded => Overseeing.KenZzzLink.Loaded is not null;

    /// <summary>
    /// The mod version whose What's new window the player closed ("" for none; GutenStructure docs/whats-new.md). Never shown in the menu.
    /// </summary>
    [Setting("What's new seen at", VisibleWhen = nameof(HideSeenVersion))]
    public string SeenVersion { get; set; } = "";

    /// <summary>
    /// Whether the player closed the thank-you window (docs/open-arms.md "Thank you"). Never shown in the menu.
    /// </summary>
    [Setting("Thank you seen", VisibleWhen = nameof(HideSeenVersion))]
    public bool ThanksSeen { get; set; }

    /// <summary>
    /// Always false: hides <see cref="SeenVersion"/> and <see cref="ThanksSeen"/> from the settings page.
    /// </summary>
    public bool HideSeenVersion => false;
}
