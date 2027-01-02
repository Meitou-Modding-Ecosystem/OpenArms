using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using OpenArms.Captivity;
using OpenArms.Slavery;

namespace OpenArms.Warden;

/// <summary>
/// Where a named raid man stands with the players (<see cref="LeaderVoices"/>).
/// </summary>
public enum Plight : byte
{
    /// <summary>
    /// Nowhere the players hold him: free, with his band, or not in the world yet.
    /// </summary>
    Away,

    /// <summary>
    /// A prisoner in a cage or on a pole of a played faction.
    /// </summary>
    Caged,

    /// <summary>
    /// A slave a played faction owns.
    /// </summary>
    Slave,

    /// <summary>
    /// A member of a played faction.
    /// </summary>
    Joined,

    /// <summary>
    /// Dead.
    /// </summary>
    Dead,
}

/// <summary>
/// The named raid men's own words after their raid (docs/open-arms.md "Raid leaders"): each man the players hold or who joined them says a line of
/// his state now and then, reacts when another of his band is caged, dies or joins, and barks in a fight on the players' side, gleefully against his
/// old faction. Dust Bandit prisoners of a holder who beat a leader's raid talk about it now and then. Nothing of it is saved: after a load the men's
/// states are read again before anyone reacts.
/// </summary>
/// <param name="population">The population's data: his faction's index.</param>
public sealed class LeaderVoices(Func<PopulationData?> population)
{
    #region Pacing

    /// <summary>
    /// The chance, each game hour, that a man the players hold or who joined them says a line of his state. Cosmetic pacing, not a balance number.
    /// </summary>
    public const double IdleChance = 0.25;

    /// <summary>
    /// The chance, each game hour, that a holder who beat a leader's raid hears one of his faction's prisoners talk about it.
    /// </summary>
    public const double ChatterChance = 1 / 3.0;

    /// <summary>
    /// Game hours between a man's barks in a fight: about half a game minute.
    /// </summary>
    public const double FightGap = 0.25;

    /// <summary>
    /// The last whole game hour stepped; minus one before the first.
    /// </summary>
    long _hour = -1;

    /// <summary>
    /// Each man's state at the last step, by record id.
    /// </summary>
    readonly Dictionary<string, Plight> _last = [];

    /// <summary>
    /// The game hour of each man's last bark in a fight, by record id.
    /// </summary>
    readonly Dictionary<string, double> _fought = [];

    /// <summary>
    /// Reads each man's state, lets those it changed for be reacted to, barks in fights, and once a game hour says the idle lines and the chatter.
    /// </summary>
    public void Step(World world, WardenBook book)
    {
        if (RaidLeaders.Men.Length == 0) return;

        var now = RaidLeaders.Men.Select(m => PlightOf(world, m.Id)).ToArray();
        React(world, now);
        Fight(world, now);

        long hour = (long)Math.Floor(world.GameHours);
        if (hour == _hour) return;

        _hour = hour;
        Idle(world, now, hour);
        Chatter(world, book, hour);
    }

    #endregion

    #region States

    /// <summary>
    /// Where the man with record id <paramref name="record"/> stands now.
    /// </summary>
    static Plight PlightOf(World world, string record)
    {
        if (world.Uniques.Find(record) is not { } unique) return Plight.Away;
        if (!world.Uniques.IsAlive(record)) return Plight.Dead;
        if (Cold(world, unique.Handle) is not { } c) return Plight.Away;

        return PlightOf(c.Medical?.Dead == true, CaptiveSystem.BondOf(world, c), c.IsPlayer);
    }

    /// <summary>
    /// A man's state from what he is: dead, his bond with the players, and whether a played faction has him.
    /// </summary>
    public static Plight PlightOf(bool dead, Bond? bond, bool player) => (dead, bond, player) switch
    {
        (true, _, _) => Plight.Dead,
        (_, Bond.OwnedByPlayer, _) => Plight.Slave,
        (_, Bond.HeldByPlayer, _) => Plight.Caged,
        (_, _, true) => Plight.Joined,
        _ => Plight.Away,
    };

    /// <summary>
    /// Whether a man in <paramref name="plight"/> is with the players, and so speaks.
    /// </summary>
    public static bool WithPlayers(Plight plight) => plight is Plight.Caged or Plight.Slave or Plight.Joined;

    #endregion

    #region Reactions

    /// <summary>
    /// Each man whose state changed to caged, dead or joined since the last step is reacted to by the others of his band with the players.
    /// </summary>
    void React(World world, Plight[] now)
    {
        var before = RaidLeaders.Men.Select(m => _last.TryGetValue(m.Id, out var p) ? p : (Plight?)null).ToArray();
        for (int i = 0; i < now.Length; i++) _last[RaidLeaders.Men[i].Id] = now[i];

        foreach (var (about, by) in Reactions(RaidLeaders.Men.Select(m => m.Leader).ToArray(), before, now))
        {
            var man = RaidLeaders.Men[by];
            var lines = now[about] switch
            {
                Plight.Caged => man.Voice.OtherCaged,
                Plight.Dead => man.Voice.OtherDead,
                _ => man.Voice.OtherJoined,
            };
            Say(world, man, Pick(lines, Key(man.Id, about, world.Tick)), RaidLeaders.Men[about].Name);
        }
    }

    /// <summary>
    /// Who reacts to whom: for each man whose state was known and changed to caged, dead or joined, each other man of the same band (the same
    /// entry of <paramref name="leaders"/>) who is with the players now, as (the man reacted to, the one reacting).
    /// </summary>
    public static IEnumerable<(int About, int By)> Reactions(RaidLeader[] leaders, Plight?[] before, Plight[] now)
    {
        for (int about = 0; about < now.Length; about++)
        {
            if (before[about] is not { } was || was == now[about] || now[about] is not (Plight.Caged or Plight.Dead or Plight.Joined)) continue;

            for (int by = 0; by < now.Length; by++)
                if (by != about && leaders[by] == leaders[about] && WithPlayers(now[by])) yield return (about, by);
        }
    }

    #endregion

    #region Lines

    /// <summary>
    /// Once a game hour each man with the players who is awake and not fighting may say a line of his state.
    /// </summary>
    void Idle(World world, Plight[] now, long hour)
    {
        for (int i = 0; i < now.Length; i++)
        {
            var man = RaidLeaders.Men[i];
            if (!WithPlayers(now[i]) || !Speaks(Key(man.Id, 0, hour), IdleChance)) continue;
            if (Cold(world, Handle(world, man.Id)) is not { InCombat: false } c || CaptiveWorld.Down(c)) continue;

            Say(world, man, Pick(IdleLines(man.Voice, now[i]), Key(man.Id, 1, hour)));
        }
    }

    /// <summary>
    /// The lines a man says now and then in <paramref name="plight"/>.
    /// </summary>
    public static string[] IdleLines(Voice voice, Plight plight) => plight switch
    {
        Plight.Caged => voice.Caged,
        Plight.Slave => voice.Slave,
        Plight.Joined => voice.Squad,
        _ => [],
    };

    /// <summary>
    /// Each man who joined the players and is fighting barks, no more often than <see cref="FightGap"/>: against his old faction gleefully.
    /// </summary>
    void Fight(World world, Plight[] now)
    {
        for (int i = 0; i < now.Length; i++)
        {
            var man = RaidLeaders.Men[i];
            if (now[i] != Plight.Joined || world.GameHours - _fought.GetValueOrDefault(man.Id, double.NegativeInfinity) < FightGap) continue;
            if (Cold(world, Handle(world, man.Id)) is not { InCombat: true } c || CaptiveWorld.Down(c)) continue;

            _fought[man.Id] = world.GameHours;
            bool brethren = TargetFaction(world, c) is int target && target >= 0 && target == FactionIndex(man.Leader.Faction);
            Say(world, man, Pick(brethren ? man.Voice.Brethren : man.Voice.Combat, Key(man.Id, 2, world.Tick)));
        }
    }

    /// <summary>
    /// Once a game hour, each holder who beat a leader's raid may hear one of that faction's prisoners it holds talk about it.
    /// </summary>
    void Chatter(World world, WardenBook book, long hour)
    {
        foreach (var ((holder, faction), standing) in book.Standings)
        {
            foreach (var key in standing.Beaten)
            {
                if (RaidLeaders.All.FirstOrDefault(l => l.Key == key) is not { Chatter.Length: > 0 } leader) continue;
                if (!Speaks(Key(key, holder, hour), ChatterChance)) continue;

                var held = Prisoners(world, holder, faction);
                if (held.Count == 0) continue;

                ulong pick = Key(key, holder + 1, hour);
                world.Bark(held[(int)(pick % (ulong)held.Count)], ModText.Get(Pick(leader.Chatter, pick >> 8)));
            }
        }
    }

    /// <summary>
    /// The awake prisoners of <paramref name="faction"/> that <paramref name="holder"/> holds in cages and on poles, the named men left out.
    /// </summary>
    static List<CharacterId> Prisoners(World world, int holder, int faction)
    {
        var found = new List<CharacterId>();
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { } c || c.Faction != faction || CaptiveWorld.Down(c)) continue;
            if (CaptiveSystem.BondOf(world, c) != Bond.HeldByPlayer || CaptiveSystem.HolderOf(world, c) != holder) continue;
            if (RaidLeaders.ManNumber(c.RecordId) != 0) continue;

            found.Add(table.IdOf(s));
        }

        return found;
    }

    #endregion

    #region Helpers

    /// <summary>
    /// Whether a roll keyed by <paramref name="key"/> comes up under <paramref name="chance"/>.
    /// </summary>
    public static bool Speaks(ulong key, double chance) => (key >> 11) * (1.0 / (1UL << 53)) < chance;

    /// <summary>
    /// The line of <paramref name="lines"/> that <paramref name="key"/> picks; "" for none.
    /// </summary>
    public static string Pick(string[] lines, ulong key) => lines.Length == 0 ? "" : lines[(int)(key % (ulong)lines.Length)];

    /// <summary>
    /// A well mixed key of a name and two numbers, the same in every run.
    /// </summary>
    public static ulong Key(string name, long a, long b)
    {
        ulong h = 1469598103934665603UL;
        foreach (char ch in name) h = (h ^ ch) * 1099511628211UL;
        return Mix(Mix(h ^ (ulong)a) ^ (ulong)b);
    }

    /// <summary>
    /// SplitMix64's finaliser.
    /// </summary>
    static ulong Mix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    /// <summary>
    /// The man says <paramref name="line"/> in the game's language; {1} is <paramref name="other"/>.
    /// </summary>
    static void Say(World world, RaidMan man, string line, string other = "")
    {
        if (line.Length == 0) return;

        var handle = Handle(world, man.Id);
        if (Cold(world, handle) is null) return;

        world.Bark(handle, ModText.Format(line, ModText.Get(other)));
    }

    /// <summary>
    /// The character of the unique with record id <paramref name="record"/>; default when it has none.
    /// </summary>
    static CharacterId Handle(World world, string record) => world.Uniques.Find(record)?.Handle ?? default;

    /// <summary>
    /// The character behind <paramref name="id"/> now, or null.
    /// </summary>
    static CharacterCold? Cold(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Cold(slot) : null;

    /// <summary>
    /// The faction of whoever <paramref name="c"/> is fighting, or null.
    /// </summary>
    static int? TargetFaction(World world, CharacterCold c) => c.Running is { } running && Cold(world, running.Target) is { } target ? target.Faction : null;

    /// <summary>
    /// The index of the faction with record id <paramref name="id"/>; -1 for none.
    /// </summary>
    int FactionIndex(string id) => population()?.FactionIndex(id) ?? -1;

    #endregion
}
