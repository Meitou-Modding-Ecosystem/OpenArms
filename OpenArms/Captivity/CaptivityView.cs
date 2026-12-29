using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// One enslaved player character as the interface reads it, made after each step (the interface must not touch the world).
/// </summary>
public sealed record CaptiveView
{
    /// <summary>
    /// The player character.
    /// </summary>
    public required CharacterId Player { get; init; }

    /// <summary>
    /// The owner faction's index.
    /// </summary>
    public required int Owner { get; init; }

    /// <summary>
    /// Standing with the owners, 0 to 100.
    /// </summary>
    public required double Standing { get; init; }

    /// <summary>
    /// Where it is in its story.
    /// </summary>
    public required Stage Stage { get; init; }

    /// <summary>
    /// Whether the owner is the Holy Nation, for the slave's own words.
    /// </summary>
    public bool HolyNation { get; init; }

    /// <summary>
    /// The master who came to free it; none until sent for.
    /// </summary>
    public CharacterId Master { get; init; } = CharacterId.None;

    /// <summary>
    /// Whether it may ask for its master.
    /// </summary>
    public bool MayAsk { get; init; }

    /// <summary>
    /// How many small bribes it carries.
    /// </summary>
    public int Bribes { get; init; }

    /// <summary>
    /// The guards of its place (its escort on the road) and the owner's people near it.
    /// </summary>
    public IReadOnlySet<CharacterId> Guards { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The questions not yet asked today of each guard.
    /// </summary>
    public IReadOnlyDictionary<CharacterId, int[]> Unasked { get; init; } = new Dictionary<CharacterId, int[]>();

    /// <summary>
    /// The owner's slaves near it.
    /// </summary>
    public IReadOnlySet<CharacterId> Slaves { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The slaves it talked with today.
    /// </summary>
    public IReadOnlySet<CharacterId> Talked { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The slaves it asked to rise today, or who agreed.
    /// </summary>
    public IReadOnlySet<CharacterId> Whispered { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// The slaves who agreed to rise.
    /// </summary>
    public IReadOnlySet<CharacterId> Agreed { get; init; } = new HashSet<CharacterId>();

    /// <summary>
    /// Whether the revolt's hour is set.
    /// </summary>
    public bool HourSet { get; init; }

    /// <summary>
    /// Its last changes of standing, oldest first.
    /// </summary>
    public IReadOnlyList<StandingChange> Changes { get; init; } = [];
}

/// <summary>
/// Everything the interface reads of playing as a slave, replaced whole after each step.
/// </summary>
/// <param name="Captives">The enslaved player characters.</param>
/// <param name="Runaways">The slaves who escaped with the player and found it again, each with the player character it escaped with.</param>
public sealed record CaptivityView(IReadOnlyDictionary<CharacterId, CaptiveView> Captives, IReadOnlyDictionary<CharacterId, CharacterId> Runaways)
{
    /// <summary>
    /// Nothing to show.
    /// </summary>
    public static CaptivityView Empty { get; } = new(new Dictionary<CharacterId, CaptiveView>(), new Dictionary<CharacterId, CharacterId>());
}
