using System.Numerics;

namespace OpenArms.Captivity;

/// <summary>
/// Who owns an enslaved player character, for the lines of earned freedom (docs/open-arms.md "Earned freedom").
/// </summary>
public enum OwnerGroup : byte
{
    /// <summary>
    /// Any faction not sorted below.
    /// </summary>
    Other = 0,

    /// <summary>
    /// Slave traders.
    /// </summary>
    Slavers = 1,

    /// <summary>
    /// Noble houses.
    /// </summary>
    Nobles = 2,

    /// <summary>
    /// Bandits.
    /// </summary>
    Bandits = 3,

    /// <summary>
    /// The Holy Nation.
    /// </summary>
    HolyNation = 4,
}

/// <summary>
/// What an enslaved player character finds when it scrounges.
/// </summary>
public enum Find : byte
{
    /// <summary>
    /// Nothing.
    /// </summary>
    Nothing = 0,

    /// <summary>
    /// A bandage: the cheapest first aid.
    /// </summary>
    Bandage = 1,

    /// <summary>
    /// A scrap of food: the cheapest food.
    /// </summary>
    Food = 2,

    /// <summary>
    /// A knife.
    /// </summary>
    Knife = 3,

    /// <summary>
    /// A hacksaw, the one tool that cuts shackles.
    /// </summary>
    Hacksaw = 4,

    /// <summary>
    /// A small bribe.
    /// </summary>
    Bribe = 5,
}

/// <summary>
/// The numbers and pure rules of playing as a slave (docs/open-arms.md "Playing as a slave"), tested without a world.
/// </summary>
public static class CaptivityRules
{
    #region Standing

    /// <summary>
    /// Standing's ceiling: at it the slave may ask for its master.
    /// </summary>
    public const double MaxStanding = 100;

    /// <summary>
    /// Standing for each hour of work for the master (doubled from the first draft's 1).
    /// </summary>
    public const double WorkHourGain = 2;

    /// <summary>
    /// Standing for each game day without trouble (doubled from the first draft's 2).
    /// </summary>
    public const double QuietDayGain = 4;

    /// <summary>
    /// Standing lost when caught picking a lock, sneaking, scrounging or out of place.
    /// </summary>
    public const double CaughtLoss = 20;

    /// <summary>
    /// Standing lost for offering a bribe to a guard who won't take one.
    /// </summary>
    public const double WrongBribeLoss = 10;

    /// <summary>
    /// Standing after <paramref name="delta"/>, kept within 0 and <see cref="MaxStanding"/>.
    /// </summary>
    public static double Add(double standing, double delta) => Math.Clamp(standing + delta, 0, MaxStanding);

    /// <summary>
    /// Whether a slave at this standing may ask for its master.
    /// </summary>
    public static bool MayAsk(double standing) => standing >= MaxStanding;

    /// <summary>
    /// The owner's relation to the player's faction once it frees a slave: below 0 goes to 0, otherwise it rises by 20.
    /// </summary>
    public static float RelationAfterRelease(float before) => before < 0 ? 0 : before + 20;

    #endregion

    #region Leash and work

    /// <summary>
    /// The leash's warning distance from the nearest guard: 200 m.
    /// </summary>
    public const float LeashWarning = 2000;

    /// <summary>
    /// The leash's chase distance: 350 m, inside the game's own escape distance of about 354 m.
    /// </summary>
    public const float LeashChase = 3500;

    /// <summary>
    /// How far the guards walk the slaves to a deposit: 2 km.
    /// </summary>
    public const float DigReach = 20000;

    /// <summary>
    /// Units a slave digs on its first day.
    /// </summary>
    public const int DigUnits = 2;

    /// <summary>
    /// Game hours the slaves clear rubbish when no deposit is within reach.
    /// </summary>
    public const double RubbishHours = 2;

    /// <summary>
    /// The game hour of roll call.
    /// </summary>
    public const double RollCallHour = 6;

    /// <summary>
    /// The game hour the guards lock the slaves in.
    /// </summary>
    public const double NightHour = 20;

    /// <summary>
    /// Hunger (0 to 3, the panel shows it x 100) below which breakfast feeds a slave: 150 nutrition.
    /// </summary>
    public const float FeedBelow = 1.5f;

    /// <summary>
    /// Hunger breakfast gives: 30 nutrition.
    /// </summary>
    public const float Breakfast = 0.3f;

    /// <summary>
    /// How far round its cage the guards look for a day's work: 300 m.
    /// </summary>
    public const float WorkReach = 3000;

    /// <summary>
    /// Game hours the dig lasts at most when the slave digs too little.
    /// </summary>
    public const double DigHours = 3;

    /// <summary>
    /// How far round the cage the rubbish round goes: 25 m.
    /// </summary>
    public const float RubbishRadius = 250;

    /// <summary>
    /// Game hours between the guard's stops on the rubbish round.
    /// </summary>
    public const double RubbishStop = 0.25;

    /// <summary>
    /// Game hours between two lines of a speech: about 4 seconds.
    /// </summary>
    public const double LineHours = 4 / Meitou.Simulation.World.SecondsPerGameHour;

    /// <summary>
    /// What breakfast leaves a slave's hunger at.
    /// </summary>
    public static float Fed(float hunger) => hunger < FeedBelow ? Math.Min(3, hunger + Breakfast) : hunger;

    /// <summary>
    /// Whether a stage gets the morning ration: every stage but the first day and the daily work, which feed at their own breakfast.
    /// </summary>
    public static bool Rationed(Stage stage) => stage is Stage.Captured or Stage.Caged or Stage.Waiting or Stage.Travelling;

    /// <summary>
    /// Whether a captive last fed on <paramref name="lastDay"/> (null: not yet) is due its ration: once a game day, from roll call on.
    /// </summary>
    public static bool RationDue(long? lastDay, long today, double hourOfDay) => hourOfDay >= RollCallHour && lastDay != today;

    /// <summary>
    /// Whether the game hour is at or past the first <paramref name="hourOfDay"/> after <paramref name="since"/>.
    /// </summary>
    public static bool Reached(double since, double now, double hourOfDay)
    {
        double first = Math.Floor((since - hourOfDay) / 24) * 24 + 24 + hourOfDay;
        return now >= first;
    }

    /// <summary>
    /// The hour of the night a bought unlock comes: after the second watch.
    /// </summary>
    public const double UnlockHour = 22;

    /// <summary>
    /// Whether tonight's bought unlocks are due: from <see cref="UnlockHour"/> on the day of the bribe until the next roll call.
    /// </summary>
    public static bool UnlockDue(long bribeDay, double now)
    {
        if (bribeDay < 0) return false;

        double from = bribeDay * 24 + UnlockHour, until = (bribeDay + 1) * 24 + RollCallHour;
        return now >= from && now < until;
    }

    /// <summary>
    /// What the leash does at <paramref name="distance"/> from the nearest guard: 0 nothing, 1 a warning, 2 a chase.
    /// </summary>
    public static int Leash(float distance) => distance >= LeashChase ? 2 : distance >= LeashWarning ? 1 : 0;

    /// <summary>
    /// How far a captive out under guard is off its leash: from the nearest guard, or from the way between its place and the work the guards sent
    /// it to (<paramref name="from"/> to <paramref name="to"/>) when that is nearer. A slave walking to a dig up to 2 km off keeps to its way
    /// while guards that a town's own orders hold back fall behind.
    /// </summary>
    public static float LeashDistance(float fromGuard, Vector3 at, Vector3? from, Vector3? to) =>
        from is { } a && to is { } b ? Math.Min(fromGuard, FromWay(a, b, at)) : fromGuard;

    /// <summary>
    /// How far a point lies from the straight way between two points.
    /// </summary>
    public static float FromWay(Vector3 from, Vector3 to, Vector3 at)
    {
        var way = to - from;
        float length = way.LengthSquared();
        float t = length > 0 ? Math.Clamp(Vector3.Dot(at - from, way) / length, 0, 1) : 0;
        return Vector3.Distance(at, from + way * t);
    }

    /// <summary>
    /// How many guards go for a captive that ran: the caller and the nearest others, a squad's worth (<see cref="ReinforcementSize"/>), never a
    /// whole town's people.
    /// </summary>
    public const int Chasers = ReinforcementSize;

    /// <summary>
    /// The indices of the <paramref name="count"/> spots nearest <paramref name="at"/>, nearest first.
    /// </summary>
    public static List<int> NearestOf(IReadOnlyList<Vector3> spots, Vector3 at, int count) =>
        [.. Enumerable.Range(0, spots.Count).OrderBy(i => Vector3.DistanceSquared(spots[i], at)).Take(count)];

    /// <summary>
    /// Whether the slaves work at this game hour of the day.
    /// </summary>
    public static bool WorkHours(double hourOfDay) => hourOfDay >= RollCallHour && hourOfDay < NightHour;

    /// <summary>
    /// How long after roll call a captive down at roll call may still start its day (the first day, the road), in game hours: one up later waits
    /// for the next roll call. Started at whatever hour it came round, a slave was sent out to dig at dusk and chased in the dark.
    /// </summary>
    public const double LateStartHours = 2;

    /// <summary>
    /// Whether the hour is one a captive's day may start in: from roll call for <see cref="LateStartHours"/>.
    /// </summary>
    public static bool StartHours(double hourOfDay) => hourOfDay >= RollCallHour && hourOfDay < RollCallHour + LateStartHours;

    #endregion

    #region Guards

    /// <summary>
    /// Members of the reinforcement squad.
    /// </summary>
    public const int ReinforcementSize = 4;

    /// <summary>
    /// The reinforcement squad's spawn ring: just past what the camera shows.
    /// </summary>
    public const float SpawnNear = 3600, SpawnFar = 4400;

    /// <summary>
    /// How near the place a character of the owner faction must be to count as one of its guards: 60 m.
    /// </summary>
    public const float GuardReach = 600;

    /// <summary>
    /// How many of a place's guards take bribes: a third, never fewer than two (all of them when there are fewer).
    /// </summary>
    public static int Bribable(int guards) => Math.Min(guards, Math.Max(2, (int)Math.Ceiling(guards / 3.0)));

    /// <summary>
    /// The question a loyal guard answers vaguely: 1 or 2 (the boss or the slaves), or -1 for none. It never answers both vaguely, so asking all
    /// three always settles it.
    /// </summary>
    public static int VagueQuestion(ulong guard) => (guard % 3) switch { 0 => -1, 1 => 1, _ => 2 };

    /// <summary>
    /// A guard's answer to question <paramref name="question"/> (0 pay, 1 boss, 2 slaves) and whether it tells: a defence of the boss or a mock of
    /// the slaves marks a loyal guard.
    /// </summary>
    public static (string Text, bool Loyal) Answer(bool bribable, int question, ulong guard)
    {
        int wording = (int)(guard / 3 % 3);
        if (bribable) return (CaptivityLines.BribableAnswers[question][wording], false);
        if (question == VagueQuestion(guard)) return (CaptivityLines.Vague[wording], false);

        return (CaptivityLines.LoyalAnswers[question][wording], question > 0);
    }

    /// <summary>
    /// The squad a captive in <paramref name="stage"/> answers to: its <paramref name="escort"/> on the road once it is <paramref name="escortHere"/>
    /// to take the captive (handed to an escort still 600 m off, the game took the slave for escaping), else its <paramref name="place"/>'s guards
    /// (none while only captured). Where the game has no owner characters (<paramref name="ownerCharacters"/> false) the
    /// <paramref name="minder"/>'s squad, when there is one, is its master off the road instead, so the game measures from the minder. -1 for none.
    /// </summary>
    public static int MasterOf(Stage stage, int escort, int minder, int place, bool ownerCharacters, bool escortHere = true) => stage switch
    {
        Stage.Travelling when escortHere => escort,
        Stage.Travelling => place,
        _ when !ownerCharacters && minder >= 0 => minder,
        Stage.Captured => -1,
        _ => place,
    };

    #endregion

    #region Fellow slaves

    /// <summary>
    /// Trust from a day's talk.
    /// </summary>
    public const double TalkGain = 20;

    /// <summary>
    /// Trust for the tip, the lesson, the blade, and a certain rise.
    /// </summary>
    public const double TipAt = 40, LessonAt = 60, BladeAt = 80, CertainAt = 100;

    /// <summary>
    /// Game hours the lesson doubles lockpicking and stealth training.
    /// </summary>
    public const double LessonHours = 24;

    /// <summary>
    /// How near a rebel a guard must be knocked out to win the revolt: 100 m.
    /// </summary>
    public const float RiseReach = 1000;

    /// <summary>
    /// How far from every guard a rebel must get to be free: 600 m.
    /// </summary>
    public const float FreeDistance = 6000;

    /// <summary>
    /// How near the player a freed slave must come to offer to join: 30 m.
    /// </summary>
    public const float MeetReach = 300;

    /// <summary>
    /// The chance a fellow slave agrees to rise: 50 percent with no trust, certain at 100.
    /// </summary>
    public static double JoinChance(double trust) => Math.Clamp(0.5 + trust / 200, 0, 1);

    /// <summary>
    /// The answer a fellow slave gives a talk at this trust.
    /// </summary>
    public static string TalkAnswer(double trust) => CaptivityLines.SlaveTalk[Math.Clamp((int)(trust / 30), 0, CaptivityLines.SlaveTalk.Length - 1)];

    /// <summary>
    /// What a talk that raised trust from <paramref name="before"/> to <paramref name="after"/> unlocks: the thresholds crossed.
    /// </summary>
    public static IEnumerable<double> Crossed(double before, double after) =>
        new[] { TipAt, LessonAt, BladeAt }.Where(t => before < t && after >= t);

    #endregion

    #region Scrounge

    /// <summary>
    /// Game hours a search takes: about ten seconds.
    /// </summary>
    public const double ScroungeHours = 10 / Meitou.Simulation.World.SecondsPerGameHour;

    /// <summary>
    /// The chance a search finds anything.
    /// </summary>
    public const double FindChance = 0.1;

    /// <summary>
    /// What a draw in 0 to 1 finds: one search in ten finds something, mostly a bandage or food, rarely a knife, very rarely a hacksaw or a
    /// small bribe.
    /// </summary>
    public static Find Roll(double draw)
    {
        if (draw >= FindChance) return Find.Nothing;

        double within = draw / FindChance;
        return within switch
        {
            < 0.45 => Find.Bandage,
            < 0.85 => Find.Food,
            < 0.95 => Find.Knife,
            < 0.98 => Find.Hacksaw,
            _ => Find.Bribe,
        };
    }

    /// <summary>
    /// The game day of a game hour, turning at midnight.
    /// </summary>
    public static long Day(double gameHours) => (long)Math.Floor(gameHours / 24);

    #endregion

    #region Sold on

    /// <summary>
    /// The longest leg between two towns on the road: about a day's walk in irons, 15 km.
    /// </summary>
    public const float LegReach = 150000;

    /// <summary>
    /// How near a town's centre the escort must come to stop there.
    /// </summary>
    public const float TownArrival = 1500;

    /// <summary>
    /// The Holy Nation's prison camp, the last stop for its captives.
    /// </summary>
    public const string Rebirth = "Rebirth";

    /// <summary>
    /// The slave market every other captor sells at.
    /// </summary>
    public const string Eyesocket = "Eyesocket";

    /// <summary>
    /// The town freed slaves make for.
    /// </summary>
    public const string Hub = "The Hub";

    /// <summary>
    /// The next town on the road from <paramref name="from"/> to <paramref name="to"/>: the town nearest the end among those within
    /// <see cref="LegReach"/> that bring it closer; the end itself when it is in reach or no town brings it closer.
    /// </summary>
    public static int NextStop(Vector2 from, int to, IReadOnlyList<(int Site, Vector2 At)> towns)
    {
        var end = towns.First(t => t.Site == to).At;
        float left = Vector2.Distance(from, end);
        if (left <= LegReach) return to;

        int best = to;
        float bestLeft = left;
        foreach (var (site, at) in towns)
        {
            if (Vector2.Distance(from, at) > LegReach) continue;

            float remaining = Vector2.Distance(at, end);
            if (remaining < bestLeft) (best, bestLeft) = (site, remaining);
        }

        return best;
    }

    /// <summary>
    /// Whether the Holy Nation keeps a captive: its owner is the Holy Nation, or it is held at Rebirth.
    /// </summary>
    public static bool HolyNationKeeps(bool ownerHolyNation, string? town) => ownerHolyNation || town == Rebirth;

    /// <summary>
    /// The last stop for a captive of this owner: Rebirth for the Holy Nation, which buys no slaves, Eyesocket for everyone else; the nearest
    /// slave trading town to <paramref name="from"/> stands in for a missing one, and none (-1) means there is nowhere else to go.
    /// </summary>
    public static int Destination(bool holyNation, Vector2 from, IReadOnlyList<(int Site, string Name, Vector2 At, bool Trades)> towns, int here)
    {
        string wanted = holyNation ? Rebirth : Eyesocket;
        var named = towns.FirstOrDefault(t => t.Name == wanted);
        if (named.Name is not null) return named.Site == here ? -1 : named.Site;

        var trading = towns.Where(t => t.Trades && t.Site != here).OrderBy(t => Vector2.DistanceSquared(t.At, from)).ToList();
        return trading.Count > 0 ? trading[0].Site : -1;
    }

    #endregion

    #region Freedom

    /// <summary>
    /// The races the Holy Nation counts as human.
    /// </summary>
    static readonly string[] HumanRaces = ["Greenlander", "Scorchlander"];

    /// <summary>
    /// Whether a race is human to the Holy Nation: a Greenlander or Scorchlander, never a Shek, Hiver, Skeleton or modded race.
    /// </summary>
    public static bool IsHuman(string? raceName) => raceName is not null && HumanRaces.Any(r => raceName.StartsWith(r, StringComparison.Ordinal));

    /// <summary>
    /// The owner group of a faction by its name and kind.
    /// </summary>
    public static OwnerGroup GroupOf(string factionName, Meitou.Data.Gameplay.FundamentalType type, bool slavers, bool bandits)
    {
        if (factionName.Contains("Holy Nation", StringComparison.OrdinalIgnoreCase)) return OwnerGroup.HolyNation;
        if (factionName.Contains("Noble", StringComparison.OrdinalIgnoreCase) || factionName.Contains("United Cities", StringComparison.OrdinalIgnoreCase))
            return OwnerGroup.Nobles;
        if (slavers || type == Meitou.Data.Gameplay.FundamentalType.Slaver) return OwnerGroup.Slavers;
        if (bandits || type == Meitou.Data.Gameplay.FundamentalType.Bandit) return OwnerGroup.Bandits;

        return OwnerGroup.Other;
    }

    #endregion
}
