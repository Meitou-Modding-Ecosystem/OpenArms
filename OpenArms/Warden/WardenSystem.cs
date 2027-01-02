using GutenStructure.Localisation;
using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Population;
using OpenArms.Slavery;
using OpenArms.Strength;

namespace OpenArms.Warden;

/// <summary>
/// Warden experience (docs/open-arms.md "Warden experience"): credits each prisoner sold or turned in to its seller's standing with the prisoner's
/// faction, holds that faction's captives above the standing's resistance floor, and, when a standing has earned its next tier, asks the faction
/// for one of its raids on the outpost holding most of its people. A raid held opens the tier; a raid lost costs experience.
/// </summary>
/// <param name="book">The standings it keeps.</param>
/// <param name="settings">The warden settings.</param>
/// <param name="strength">Each played faction's strength, for the credit's farming guard.</param>
/// <param name="population">The population's data: faction names and campaign lists.</param>
/// <param name="mod">The mod's id, in whose name staged raids hold their runners and bands (<see cref="RaidStage"/>).</param>
/// <param name="log">The mod's log: each reckoning's size sum.</param>
/// <param name="rivalry">Rivalry Core, for return hunts; null without it.</param>
public sealed class WardenSystem(WardenBook book, Func<WardenSettings> settings, FactionStrength strength, Func<PopulationData?> population,
    string mod = "open.arms", Action<string>? log = null, RivalryLink? rivalry = null)
    : IRaidObserver, IModSaveData
{
    /// <summary>
    /// What puts named leaders' raids on stage.
    /// </summary>
    readonly RaidStage _stage = new(mod, population, log);

    /// <summary>
    /// The named raid men's own words.
    /// </summary>
    readonly LeaderVoices _voices = new(population);

    /// <summary>
    /// What sends beaten leaders' men back for their holders.
    /// </summary>
    readonly ReturnHunts _hunts = new(mod, population, rivalry, Tell);

    #region Ticking

    /// <summary>
    /// Game hours between checks for reckonings due.
    /// </summary>
    public const double CheckHours = 1;

    /// <summary>
    /// The game hour of the last check; minus infinity before the first.
    /// </summary>
    double _lastCheck = double.NegativeInfinity;

    /// <summary>
    /// The book it keeps.
    /// </summary>
    public WardenBook Book => book;

    /// <summary>
    /// Credits the prisoners handed over since the last step, and once a game hour starts the reckonings due.
    /// </summary>
    public void SlowWorld(World world)
    {
        Credit(world);
        Escapes(world);
        Stage(world);
        _voices.Step(world, book);
        _hunts.Step(world, book);
        if (world.GameHours - _lastCheck < CheckHours) return;

        _lastCheck = world.GameHours;
        _hunts.Hourly(world, book);
        var rules = settings();
        if (!rules.On) return;

        foreach (var (holder, faction) in book.Stale(world.GameHours)) Reckon(world, holder, faction);
        foreach (var (holder, faction) in book.Due(rules, world.GameHours)) Reckon(world, holder, faction);
        foreach (var (holder, faction) in book.AwaitingLeader()) CatchUp(world, holder, faction);
    }

    public void Write(Stream stream) => book.Write(stream);

    public void Read(Stream stream)
    {
        book.Read(stream);
        _lastCheck = double.NegativeInfinity;
    }

    /// <summary>
    /// Credits each prisoner handed over since the last step to its holder's standing with its faction (<see cref="WardenRules.Credit"/>).
    /// </summary>
    void Credit(World world)
    {
        var notes = WardenNotes.Take(world);
        if (notes.Count == 0 || !settings().On) return;

        foreach (var (holder, faction, points) in notes)
            book.Earn(holder, faction, WardenRules.Credit(points, strength.Of(world, holder).BestFiveTypical));
    }

    /// <summary>
    /// Stirs each standing whose lost reckoning waits for a stir when one of its faction's people is running from its holder as an escaping slave
    /// (<see cref="WardenBook.Escaped"/>).
    /// </summary>
    void Escapes(World world)
    {
        var waiting = book.AwaitingStir().ToHashSet();
        if (waiting.Count == 0) return;

        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { SlaveState: CaptiveSystem.EscapingState } c) continue;

            var key = (CaptiveSystem.HolderOf(world, c), c.Faction);
            if (waiting.Contains(key)) book.Escaped(key.Item1, key.Item2);
        }
    }

    #endregion

    #region Reckoning

    /// <summary>
    /// Starts (or asks again for) the reckoning of <paramref name="holder"/>'s standing with <paramref name="faction"/>: the faction's raid on the
    /// outpost holding most of its people. A faction with no raid to send opens the tier at once; with no outpost to raid it waits.
    /// </summary>
    void Reckon(World world, int holder, int faction)
    {
        if (book.StagingOf(holder, faction) is not null) return;

        var leader = Leader(world, faction, book.TierOf(holder, faction));
        if ((leader?.Raid ?? Raid(world, faction)) is not { } campaign || Population(world) is not { } system)
        {
            Open(world, holder, faction);
            return;
        }

        if (TargetTown(world, holder, faction) is not { } town) return;
        var staging = leader is null ? null : _stage.Begin(world, leader, holder, faction, town);
        if (staging is not null) book.Stages.Add(staging);
        else if (!system.RequestCampaign(world, faction, campaign, CampaignTown.OfPlayer(town)))
        {
            Open(world, holder, faction);
            return;
        }
        else LogGathered(system, campaign, town);

        bool again = book.Find(holder, faction)?.Reckoning is not null;
        book.Ask(holder, faction, new Reckoning(campaign, town, world.GameHours));
        if (leader is { Last: true }) book.MeetLeader(holder, faction);
        if (!again) Tell(world, holder, ModText.Format(leader?.Coming ?? ComingNotice, FactionName(faction)));
    }

    /// <summary>
    /// Moves the staged raids on, and sends each in once its stage is over; one its faction can't send any more opens its tier.
    /// </summary>
    void Stage(World world)
    {
        if (book.Stages.Count == 0) return;

        foreach (var staging in book.Stages.ToList())
        {
            if (!_stage.Step(world, staging)) continue;

            _stage.Launch(world, staging);
            book.Stages.Remove(staging);
            var campaign = book.Find(staging.Holder, staging.Faction)?.Reckoning?.CampaignId;
            if (campaign is null || Population(world) is not { } system) continue;

            if (!system.RequestCampaign(world, staging.Faction, campaign, CampaignTown.OfPlayer(staging.Town))) Open(world, staging.Holder, staging.Faction);
        }
    }

    /// <summary>
    /// Logs the size of a reckoning the game gathers itself: its campaign's <c>num forces</c> times the raid size setting. It is not scaled to the
    /// outpost; only a staged band is (<see cref="ReckoningSize"/>).
    /// </summary>
    void LogGathered(PopulationSystem system, string campaign, int town)
    {
        if (log is null || system.CampaignOf(campaign) is not { } c) return;

        float raidSize = system.Settings.RaidSizeMult;
        log(FormattableString.Invariant($"reckoning size, {c.Name} at outpost {town}: num forces {c.NumForces} x raid size {raidSize}, gathered by the game, not scaled"));
    }

    /// <summary>
    /// Opens a standing's next tier with no raid, and says so.
    /// </summary>
    void Open(World world, int holder, int faction)
    {
        book.Open(holder, faction);
        Tell(world, holder, ModText.Format(OpenedNotice, FactionName(faction), book.TierOf(holder, faction).ToString()));
    }

    /// <summary>
    /// A raid on a player outpost ended: the reckoning it was, if any, opens its tier or costs experience.
    /// </summary>
    public void RaidEnded(World world, in RaidEnd raid)
    {
        if (raid.Town.PlayerTown <= 0) return;

        var result = book.Ended(settings(), raid.Faction, raid.CampaignId, raid.Town.PlayerTown, WardenRules.Held(raid.Outcome), world.GameHours);
        if (result == ReckoningResult.None) return;

        int holder = world.Buildings.FindTown(raid.Town.PlayerTown)?.Owner ?? world.Player.Faction;
        string name = FactionName(raid.Faction);
        if (result == ReckoningResult.Held) Beat(holder, raid.Faction, raid.CampaignId);
        if (result == ReckoningResult.Held) Tell(world, holder, ModText.Format(OpenedNotice, name, book.TierOf(holder, raid.Faction).ToString()));
        else Tell(world, holder, ModText.Format(LostNotice, name, Ui.CaptivePanel.Whole(settings().LossPercent)));
    }

    #endregion

    #region Leaders

    /// <summary>
    /// Notes the named leader whose raid <paramref name="campaign"/> is as beaten by <paramref name="holder"/>'s standing with <paramref name="faction"/>.
    /// </summary>
    void Beat(int holder, int faction, string campaign)
    {
        if (RaidLeaders.Every.FirstOrDefault(l => l.Raid == campaign) is { } leader) book.Find(holder, faction)?.Beaten.Add(leader.Key);
    }

    /// <summary>
    /// Sends a faction's named leader once to a standing that reached the top tier before he existed, as soon as its holder has the faction's
    /// people in its cages or on its poles again; a leader who is dead or held can't come any more. His raid opens and costs nothing.
    /// </summary>
    void CatchUp(World world, int holder, int faction)
    {
        if (LeaderOf(world, faction) is not { } leader || Population(world) is not { } system || system.CampaignOf(leader.Raid) is null) return;
        if (!world.Uniques.IsAlive(leader.Character))
        {
            book.MeetLeader(holder, faction);
            return;
        }

        if (HoldingTown(world, holder, faction) is not { } town) return;
        if (!system.RequestCampaign(world, faction, leader.Raid, CampaignTown.OfPlayer(town))) return;
        LogGathered(system, leader.Raid, town);

        book.MeetLeader(holder, faction);
        Tell(world, holder, ModText.Format(leader.Coming, FactionName(faction)));
    }

    /// <summary>
    /// The named leader who can lead a faction's reckoning at <paramref name="tier"/> now: one whose raid is in the game and who is free and alive;
    /// null for none.
    /// </summary>
    RaidLeader? Leader(World world, int faction, int tier) =>
        FactionId(faction) is { } id && RaidLeaders.Of(id, tier) is { } leader && Population(world)?.CampaignOf(leader.Raid) is not null
        && world.Uniques.IsAlive(leader.Character) && Free(world, leader) && (leader.Home is not null || HasTown(faction))
            ? leader
            : null;

    /// <summary>
    /// Whether a faction holds a town its homeless band (the hunt captains) can come from and go back to.
    /// </summary>
    bool HasTown(int faction) => population() is { } data && data.Sites.Any(s => data.FactionOfSite(s.Index) == faction);

    /// <summary>
    /// Whether a leader is free: not held in a cage, on a pole or as a slave, and not in a played faction.
    /// </summary>
    static bool Free(World world, RaidLeader leader)
    {
        if (world.Uniques.Find(leader.Character) is not { } unique) return true;
        if (unique.State == Meitou.Simulation.Factions.UniqueState.Imprisoned || unique.Player) return false;

        return !world.Characters.TryResolveNext(unique.Handle, out int slot) || world.Characters.Cold(slot) is not { IsPlayer: true };
    }

    /// <summary>
    /// A faction's leader of its last reckoning, alive or not; null for none.
    /// </summary>
    RaidLeader? LeaderOf(World world, int faction) => RaidLeaders.Of(FactionId(faction));

    /// <summary>
    /// A faction's record id; null for an unknown one.
    /// </summary>
    string? FactionId(int faction) =>
        population() is { } data && faction >= 0 && faction < data.Factions.Count ? data.Factions[faction].Id : null;

    #endregion

    #region Raids

    /// <summary>
    /// The raid a faction sends: the first town assault in its campaign list, or null when it has none.
    /// </summary>
    string? Raid(World world, int faction)
    {
        if (population() is not { } data || Population(world) is not { } system || faction < 0 || faction >= data.Factions.Count) return null;

        foreach (var link in data.FactionRecord(faction).Campaigns)
            if (system.CampaignOf(link.Id) is { Key: CampaignKey.AssaultTown } campaign) return campaign.Id;

        return null;
    }

    /// <summary>
    /// The population system of <paramref name="world"/>.
    /// </summary>
    static PopulationSystem? Population(World world) => world.Systems.OfType<PopulationSystem>().FirstOrDefault();

    /// <summary>
    /// The outpost a reckoning targets: the one of <paramref name="holder"/> holding most captives of <paramref name="faction"/> in cages and on
    /// poles, else <paramref name="holder"/>'s first outpost; null when it has none.
    /// </summary>
    public static int? TargetTown(World world, int holder, int faction) =>
        HoldingTown(world, holder, faction) ?? world.Buildings.Towns.FirstOrDefault(t => t.Owner == holder)?.Number;

    /// <summary>
    /// The outpost of <paramref name="holder"/> holding most captives of <paramref name="faction"/> in cages and on poles; null when it holds none.
    /// </summary>
    public static int? HoldingTown(World world, int holder, int faction)
    {
        var counts = new SortedDictionary<int, int>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { Medical.Dead: false } c || c.Faction != faction) continue;
            if (CaptiveSystem.HolderOf(world, c) != holder || TownOf(world, c) is not { } town) continue;

            counts[town] = counts.GetValueOrDefault(town) + 1;
        }

        return counts.Count > 0 ? counts.MaxBy(t => t.Value).Key : null;
    }

    /// <summary>
    /// The player outpost of the cage or pole a captive is in, by number; null when it is in none or the cage stands in no outpost.
    /// </summary>
    static int? TownOf(World world, CharacterCold c)
    {
        if (c.InWhat is not { } holder || world.Fixtures.Find(holder) is not { } fixture) return null;
        if (world.Buildings.Find(fixture.Building) is not { } site) return null;

        return TownLookup.MemberTown(world, site)?.Number;
    }

    #endregion

    #region Floors

    /// <summary>
    /// The lowest resistance <paramref name="captive"/> falls to with the faction holding it.
    /// </summary>
    public double FloorOf(World world, CharacterCold captive) =>
        book.FloorOf(settings(), CaptiveSystem.HolderOf(world, captive), captive.Faction);

    /// <summary>
    /// The warden part of <paramref name="captive"/>'s reading: its floor, its holder's tier and experience with its faction; null while warden
    /// experience is off or nobody holds it.
    /// </summary>
    public WardenReading? ReadingOf(World world, CharacterCold captive)
    {
        var rules = settings();
        int holder = CaptiveSystem.HolderOf(world, captive);
        if (!rules.On || holder < 0 || captive.Faction < 0) return null;

        var standing = book.Find(holder, captive.Faction);
        int tier = standing?.Tier ?? 0;
        return new WardenReading(WardenRules.Floor(rules, tier), tier, FactionName(captive.Faction), standing?.Experience ?? 0,
            WardenRules.Next(rules, tier), standing?.Reckoning is not null);
    }

    #endregion

    #region Words

    /// <summary>
    /// A faction's name, or "" for an unknown one.
    /// </summary>
    string FactionName(int faction) =>
        population() is { } data && faction >= 0 && faction < data.Factions.Count ? data.Factions[faction].Name : "";

    /// <summary>
    /// Posts <paramref name="text"/> to the messages of the played faction <paramref name="holder"/>.
    /// </summary>
    static void Tell(World world, int holder, string text)
    {
        if (world.Players.Of(holder) is { } played) world.Post(played, text);
        else if (holder == world.Player.Faction) world.Post(text);
    }

    /// <summary>
    /// A reckoning began; {1} is the faction.
    /// </summary>
    public static readonly string ComingNotice = ModText.Mark("{1} have heard how many of their people you hold. They are coming to take them back.");

    /// <summary>
    /// A tier opened; {1} is the faction, {2} the tier.
    /// </summary>
    public static readonly string OpenedNotice = ModText.Mark("Your hold over {1} prisoners grows: warden tier {2}.");

    /// <summary>
    /// A reckoning was lost; {1} is the faction, {2} the share of warden experience lost in percent.
    /// </summary>
    public static readonly string LostNotice = ModText.Mark("{1} broke your hold. You lost {2}% of your warden experience with them.");

    #endregion
}

/// <summary>
/// The warden part of a captive's reading (docs/open-arms.md "Warden experience").
/// </summary>
/// <param name="Floor">The lowest its resistance falls to.</param>
/// <param name="Tier">Its holder's tier with its faction.</param>
/// <param name="Faction">Its faction's name.</param>
/// <param name="Experience">Its holder's experience with its faction.</param>
/// <param name="Next">The experience of the next tier, null at the top.</param>
/// <param name="Reckoning">A reckoning with its faction is under way.</param>
public sealed record WardenReading(double Floor, int Tier, string Faction, double Experience, double? Next, bool Reckoning);
