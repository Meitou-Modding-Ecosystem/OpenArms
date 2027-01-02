using Meitou.Simulation;

// The members of Rivalry Core (0.6.6 to 0.6.x) that OpenArms.Warden.RivalryLink calls by reflection, with their real names and signatures
// (RivalryCore IRivalryApi.cs, HuntQueue.cs, Parties.cs, Notoriety.cs), so the link's lookups are checked without the framework.
namespace Rivalry;

public enum PartyKind
{
    None,
    Hostile,
    Friendly,
}

public sealed record HostileCandidate(string Source, string Key, int Faction, float Grudge, double TravelHours, double ClaimHours = 6);

public sealed record PartyClaim(string Source, PartyKind Kind, string Key, double Hours, int Faction = -1);

public sealed class NotorietyLedger
{
    public Dictionary<(int, CharacterId), float> Grudges { get; } = [];

    public float Grudge(int faction, CharacterId who) => Grudges.GetValueOrDefault((faction, who));
}

public interface IRivalryState
{
    NotorietyLedger Notoriety { get; }

    bool ClaimParty(PartyClaim claim);

    bool ReleaseParty(string source, string key);

    bool Propose(HostileCandidate candidate);

    double TravelHours(int faction, CharacterId target);
}

public interface IRivalryApi
{
    IRivalryState? In(World world);
}

public sealed class FakeState : IRivalryState
{
    public NotorietyLedger Notoriety { get; } = new();

    public Dictionary<(int, CharacterId), float> Grudges => Notoriety.Grudges;

    public HostileCandidate? Proposed { get; private set; }

    public PartyClaim? Claimed { get; private set; }

    public (string, string)? Released { get; private set; }

    public bool ClaimParty(PartyClaim claim)
    {
        Claimed = claim;
        return true;
    }

    public bool ReleaseParty(string source, string key)
    {
        Released = (source, key);
        return true;
    }

    public bool Propose(HostileCandidate candidate)
    {
        Proposed = candidate;
        return true;
    }

    public double TravelHours(int faction, CharacterId target) => 7.5;
}

public sealed class FakeApi : IRivalryApi
{
    public FakeState State { get; } = new();

    public bool Off { get; init; }

    public IRivalryState? In(World world) => Off ? null : State;
}
