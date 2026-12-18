using System.Numerics;
using Meitou.Simulation;
using Meitou.Simulation.FirstAid;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using OpenArms.Overseeing;

namespace OpenArms.Capturing;

/// <summary>
/// What the Capture job reads of the world (docs/open-arms.md "Capturing"): the downed hostiles, shackled captives and hurt prisoners round a capturer,
/// the shackles it and the desks' drawers hold. Read only.
/// </summary>
public static class CaptureScan
{
    #region Scene

    /// <summary>
    /// What the capturer in <paramref name="slot"/> sees now from <paramref name="area"/>; <paramref name="cuffed"/> are the captives the job
    /// shackled itself (caged whatever their faction's standing), <paramref name="first"/> the player's chosen target, and <paramref name="taken"/>
    /// the cages other capturers are taking captives to.
    /// </summary>
    public static CaptureScene Of(World world, PopulationData data, int slot, CaptureArea area, IReadOnlySet<CharacterId> cuffed, CharacterId first,
        IReadOnlySet<string> taken)
    {
        var table = world.Characters;
        var me = table.Cold(slot)!;
        var at = table.Next[slot].Position;
        int side = Played.Faction(world, me.Faction) ? me.Faction : world.Player.Faction;
        var downed = new List<CaptureTarget>();
        var shackled = new List<CaptureTarget>();
        var hurt = new List<CaptureTarget>();
        foreach (var (id, c, where) in Around(world, area.Centre, area.Reach))
        {
            var target = new CaptureTarget(id, where, c.Race?.NoShoes == true);
            if (Downed(world, data, c, side)) downed.Add(target);
            else if (Shackled(world, data, c, cuffed.Contains(id), side)) shackled.Add(target);
            else if (HeldBy(world, c, side) && FirstAidSystem.NeedsFirstAid(world, c)) hurt.Add(target);
        }

        return new CaptureScene
        {
            At = at, Feet = Carries(me, false), Body = Carries(me, true), Kit = HoldsKit(me), Carrying = CarriesCaptive(world, data, me, cuffed, side),
            First = first, Downed = downed, Shackled = shackled, Hurt = hurt, Desks = Desks(world, area, side), Cages = Cages(world, area, taken, side),
        };
    }

    /// <summary>
    /// The living characters other than the player's within <paramref name="reach"/> of a point.
    /// </summary>
    static IEnumerable<(CharacterId Id, CharacterCold Cold, Vector3 At)> Around(World world, Vector3 at, float reach)
    {
        var table = world.Characters;
        for (int s = 0; s < table.HighWater; s++)
        {
            if (!table.Next[s].Alive || table.Cold(s) is not { IsPlayer: false, Medical.Dead: false } c || c.Animal is not null) continue;
            if (Vector3.Distance(table.Next[s].Position, at) > reach) continue;

            yield return (table.IdOf(s), c, table.Next[s].Position);
        }
    }

    #endregion

    #region Characters

    /// <summary>
    /// A downed hostile the job can shackle: out cold or crawling, free (not carried or caged), wearing no shackles, of a faction hostile to
    /// <paramref name="side"/> (-1: to any faction a human plays).
    /// </summary>
    public static bool Downed(World world, PopulationData data, CharacterCold c, int side = -1) =>
        c is { IsPlayer: false, Animal: null, IsImprisoned: false } && c.Medical is { Dead: false, Incapacitated: true }
            && LockSystem.CanBeShackled(c, alive: true) && Hostile(world, data, c, side);

    /// <summary>
    /// A shackled captive on the ground: down, free, wearing locked shackles, and shackled by the job or hostile.
    /// </summary>
    static bool Shackled(World world, PopulationData data, CharacterCold c, bool cuffed, int side) =>
        c.Medical is { Dead: false, Incapacitated: true } && c is { IsImprisoned: false, CarriedBy.IsNone: true }
            && LockSystem.WornShackles(c) is not null && (cuffed || Hostile(world, data, c, side));

    /// <summary>
    /// Whether a capturer carries a captive: someone not the player's, shackled by the job or hostile. An overseer carrying a slave of the
    /// player's on a trip carries no captive, whatever the slave's old faction.
    /// </summary>
    static bool CarriesCaptive(World world, PopulationData data, CharacterCold me, IReadOnlySet<CharacterId> cuffed, int side)
    {
        var table = world.Characters;
        if (me.Carrying.IsNone || !table.TryResolveNext(me.Carrying, out int s) || table.Cold(s) is not { IsPlayer: false } carried) return false;

        return cuffed.Contains(me.Carrying) || Hostile(world, data, carried, side);
    }

    /// <summary>
    /// Whether a character is a hostile the job takes: of a faction hostile to the player's, and not one of the player's slaves, who keep their old
    /// faction (<see cref="CaptureRules.Takes"/>).
    /// </summary>
    static bool Hostile(World world, PopulationData data, CharacterCold c, int side) =>
        CaptureRules.Takes(HostileFaction(world, data, c, side), PenSight.IsPlayersSlave(world, c));

    /// <summary>
    /// Whether a character is of a faction hostile to <paramref name="side"/> (-1: to any faction a human plays).
    /// </summary>
    static bool HostileFaction(World world, PopulationData data, CharacterCold c, int side)
    {
        if (c.Faction < 0 || Played.Faction(world, c.Faction)) return false;
        if (side >= 0) return data.Relations.IsHostile(side, c.Faction);

        return Played.All(world).Any(f => data.Relations.IsHostile(f, c.Faction));
    }

    /// <summary>
    /// Whether a character is a prisoner in a cage or on a pole <paramref name="side"/> owns.
    /// </summary>
    static bool HeldBy(World world, CharacterCold c, int side) =>
        c.IsImprisoned && c.InWhat is { } holder && world.Fixtures.Find(holder) is { } fixture && side >= 0 && fixture.Owner == side;

    #endregion

    #region Shackles

    /// <summary>
    /// The unworn, unbroken pairs of shackles in an inventory (and its bags).
    /// </summary>
    public static IEnumerable<ItemInstance> Pairs(Inventory? inventory) => inventory?.All()
        .Where(i => i.IsLocked && !InventoryCommands.IsEquipmentSection(i.Section) && i.Lock is { Broken: false } && i.Quantity == 1) ?? [];

    /// <summary>
    /// A pair a character carries that fits a race with or without shoes, leg irons first (<see cref="Best"/>), or null.
    /// </summary>
    public static ItemInstance? Fitting(CharacterCold c, bool noShoes) => Best(Pairs(c.Inventory), noShoes);

    /// <summary>
    /// The pair of <paramref name="pairs"/> to use on a race with or without shoes: one that fits it (<see cref="CaptureRules.Fits"/>), leg irons
    /// before body irons (<see cref="CaptureRules.Preference"/>); null when none fits.
    /// </summary>
    public static ItemInstance? Best(IEnumerable<ItemInstance> pairs, bool noShoes) => pairs
        .Where(i => CaptureRules.Fits(noShoes, i.EquipmentSection))
        .OrderBy(i => CaptureRules.Preference(i.EquipmentSection))
        .FirstOrDefault();

    /// <summary>
    /// Whether a character carries a pair fitting a race with or without shoes.
    /// </summary>
    static bool Carries(CharacterCold c, bool noShoes) => Fitting(c, noShoes) is not null;

    /// <summary>
    /// Whether a character carries any shackles at all.
    /// </summary>
    public static bool CarriesAny(CharacterCold c) => Pairs(c.Inventory).Any();

    /// <summary>
    /// The planner's first aid kit test: an ITEM of the first aid kit function in the character's items or its backpack's.
    /// </summary>
    static bool HoldsKit(CharacterCold c) =>
        c.Inventory?.Searched(false).Any(i => i.Type == Meitou.Data.Fcs.FcsRecordType.Item && i.ItemFunction == ItemInfo.FirstAidKitFunction) == true;

    #endregion

    #region Desks and cages

    /// <summary>
    /// The capturer's faction's standing desks within the area's cage reach whose drawers hold shackles.
    /// </summary>
    static List<CaptureDesk> Desks(World world, CaptureArea area, int side)
    {
        var desks = new List<CaptureDesk>();
        if (side < 0) return desks;

        foreach (var b in world.Buildings.All)
        {
            if (b is not { Record: DeskRecords.Desk, Complete: true, Destroyed: false } || b.Owner != side) continue;
            if (Vector3.Distance(b.Position, area.Centre) > area.CageReach || Drawer(world, b.Id) is not { } drawer) continue;

            var pairs = Pairs(drawer).ToList();
            bool feet = pairs.Any(i => CaptureRules.Fits(false, i.EquipmentSection));
            bool body = pairs.Any(i => CaptureRules.Fits(true, i.EquipmentSection));
            if (feet || body) desks.Add(new CaptureDesk(b.Id, b.Position, feet, body));
        }

        return desks;
    }

    /// <summary>
    /// The capturer's faction's free cages and poles within the area's cage reach that no other capturer is taking a captive to.
    /// </summary>
    static List<CaptureCage> Cages(World world, CaptureArea area, IReadOnlySet<string> taken, int side)
    {
        var cages = new List<CaptureCage>();
        if (side < 0) return cages;

        foreach (var f in world.Fixtures.All)
        {
            if (f.Kind != FixtureKind.Cage || f.Owner != side || !area.Holds(f.RecordId) || taken.Contains(f.Id)) continue;
            if (Vector3.Distance(f.Position, area.Centre) > area.CageReach || !FixtureRegistry.IsFree(world.Characters, f)) continue;

            cages.Add(new CaptureCage(f.Id, f.Position));
        }

        return cages;
    }

    /// <summary>
    /// A desk's drawer, if it has one.
    /// </summary>
    public static Inventory? Drawer(World world, string site) => world.Machines.Find(site) is { Data.IsStorage: true, Storage: { } grid } ? grid : null;

    #endregion
}
