using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// An enslaved player character's gear (docs/open-arms.md "Capture"): the slaver's irons go on and the shoes go to the slaver; everything else the
/// player wore is tagged as theirs, so wherever processing puts it, the guard holding it carries it to the nearest container of the owner's within
/// 200 m and locks it in. When the player moves to a new cell a guard takes it out and locks it in again by the new cell.
/// </summary>
public static class Gear
{
    #region Fields

    /// <summary>
    /// How near a carrier the container must be: 200 m.
    /// </summary>
    public const float StoreReach = 2000;

    /// <summary>
    /// The tag on things a slave scrounged, which a search takes back.
    /// </summary>
    public const string ScroungedTag = "openarms scrounged";

    /// <summary>
    /// The tag on a player character's own gear.
    /// </summary>
    public static string Tag(ulong captive) => "openarms gear " + captive;

    #endregion

    #region Capture

    /// <summary>
    /// The capture's own changes, once: the slaver's irons in place of the game's shackles, the shoes to the slaver, the rest tagged.
    /// </summary>
    public static void Captured(CaptiveWorld cw, ulong id, Found who)
    {
        if (who.Cold.Inventory is not { } inventory) return;

        SwapIrons(cw, who.Cold, inventory, IronsTag(id));
        TagAll(inventory, Tag(id));
        ShoesToSlaver(cw, who, inventory);
    }

    /// <summary>
    /// A captive whose irons one of its owner's people took off it (the game's processing strips a slave's gear) gets them back on from that
    /// person, since the game takes a slave without irons for escaped at first sight. Irons the slave took off, cut or broke itself stay off.
    /// </summary>
    public static void Reiron(CaptiveWorld cw, Held held)
    {
        var c = held.Who.Cold;
        if (LockSystem.ShackleSlot(c) is not null || c.Inventory is not { } inventory) return;

        string tag = IronsTag(held.Id);
        if (inventory.Searched(true).Any(i => i.ModTag == tag)) return;

        foreach (var person in cw.All().Where(f => !f.Cold.IsPlayer && f.Cold.Faction == held.Owner))
        {
            if (TakenBy(person.Cold, tag) is not { } irons) continue;

            person.Cold.Inventory!.Remove(irons);
            if (!InventoryCommands.TryEquip(inventory, irons, c))
            {
                person.Cold.Inventory.Add(irons);
                return;
            }

            if (irons.Lock is { Broken: false } l) l.Locked = true;
            CharacterRefresh.Refresh(cw.Population, c, CharacterRefreshKind.Equipment);
            return;
        }
    }

    /// <summary>
    /// The tag on a captive's irons.
    /// </summary>
    public static string IronsTag(ulong captive) => "openarms irons " + captive;

    /// <summary>
    /// The captive's irons in a person's inventory, or null.
    /// </summary>
    static ItemInstance? TakenBy(CharacterCold person, string tag) =>
        person.Inventory?.Searched(true).FirstOrDefault(i => i.ModTag == tag && LockSystem.IsShackles(i));

    /// <summary>
    /// Puts the slaver's irons on in place of the game's shackles.
    /// </summary>
    static void SwapIrons(CaptiveWorld cw, CharacterCold c, Inventory inventory, string tag)
    {
        var worn = LockSystem.ShackleSlot(c);
        string record = CaptivityRecords.IronsFor(c.Race?.NoShoes == true);
        if (worn?.Record == record)
        {
            worn.ModTag = tag;
            return;
        }

        if (cw.Make(record) is not { } irons) return;

        irons.ModTag = tag;

        if (worn is not null) inventory.Remove(worn);
        if (!InventoryCommands.TryEquip(inventory, irons, c))
        {
            if (worn is not null) InventoryCommands.TryEquip(inventory, worn, c);
            return;
        }

        CharacterRefresh.Refresh(cw.Population, c, CharacterRefreshKind.Equipment);
    }

    /// <summary>
    /// Tags everything the player carries that no mod tagged, the irons aside.
    /// </summary>
    static void TagAll(Inventory inventory, string tag)
    {
        foreach (var item in inventory.Searched(true).Where(i => i.ModTag.Length == 0 && !LockSystem.IsShackles(i))) item.ModTag = tag;
    }

    /// <summary>
    /// The shoes the game took off for the shackles go into the slaver's inventory: the carrier's, else the nearest guard's.
    /// </summary>
    static void ShoesToSlaver(CaptiveWorld cw, Found who, Inventory inventory)
    {
        var shoes = inventory.Items.Where(i => i.EquipmentSection == "boots" && !LockSystem.IsShackles(i) && i.Section == "main").ToList();
        if (shoes.Count == 0) return;

        var slaver = cw.Resolve(who.Cold.CarriedBy) ?? CaptiveWorld.Nearest(cw.Guards(who.Cold.SlaveOwner, who.At, CaptiveWorld.UseReach * 5), who.At);
        if (slaver?.Cold.Inventory is { } pack) CaptiveWorld.Move(inventory, pack, shoes);
    }

    #endregion

    #region Storage

    /// <summary>
    /// Each of the owner's people near the place who holds some of the player's gear walks it to the owner's nearest container within 200 m,
    /// puts it in and locks it; with no container in reach they keep it.
    /// </summary>
    public static void Store(CaptiveWorld cw, ulong id, PlayerCaptive captive, int owner)
    {
        string tag = Tag(id);
        foreach (var carrier in cw.All().Where(f => !f.Cold.IsPlayer && f.Cold.Faction == owner && Carries(f.Cold, tag)))
        {
            if (System.Numerics.Vector3.Distance(carrier.At, captive.Place) > CaptivityRules.GuardReach * 2) continue;

            var chest = Chest(cw, captive, owner, carrier);
            if (chest is null) continue;
            if (System.Numerics.Vector3.Distance(carrier.At, chest.Position) > CaptiveWorld.UseReach * 2)
            {
                cw.Walk(carrier.Id, chest.Position);
                continue;
            }

            Deposit(cw, captive, carrier, chest, tag);
        }
    }

    /// <summary>
    /// Takes the player's gear out of its chest into a carrier's pack, to carry it to the new cell.
    /// </summary>
    public static void Pack(CaptiveWorld cw, ulong id, PlayerCaptive captive, Found carrier)
    {
        if (captive.Chest.Length == 0 || cw.World.Fixtures.Find(captive.Chest) is not { Contents: { } contents }) return;
        if (carrier.Cold.Inventory is not { } pack) return;

        CaptiveWorld.Move(contents, pack, CaptiveWorld.Tagged(contents, Tag(id)));
        captive.Chest = "";
    }

    /// <summary>
    /// Puts the player's gear a carrier holds straight into the nearest container of <paramref name="owner"/> by the new cell (anyone's when the
    /// owner has none there), locked.
    /// </summary>
    public static void Unpack(CaptiveWorld cw, ulong id, PlayerCaptive captive, int owner, Found carrier)
    {
        string tag = Tag(id);
        if (!Carries(carrier.Cold, tag)) return;
        if ((cw.Container(owner, captive.Place, StoreReach) ?? cw.AnyContainer(captive.Place, StoreReach)) is not { } chest) return;

        Deposit(cw, captive, carrier, chest, tag);
    }

    /// <summary>
    /// A guard's search takes back everything the slave scrounged.
    /// </summary>
    public static int Confiscate(Found slave)
    {
        if (slave.Cold.Inventory is not { } inventory) return 0;

        var found = CaptiveWorld.Tagged(inventory, ScroungedTag);
        foreach (var item in found) inventory.Remove(item);
        return found.Count;
    }

    /// <summary>
    /// Whether a character carries some of the tagged gear.
    /// </summary>
    static bool Carries(CharacterCold c, string tag) => c.Inventory?.Searched(false).Any(i => i.ModTag == tag) == true;

    /// <summary>
    /// The container for the gear: the one already holding some, else the owner's nearest to the carrier within 200 m.
    /// </summary>
    static Fixture? Chest(CaptiveWorld cw, PlayerCaptive captive, int owner, Found carrier)
    {
        if (captive.Chest.Length > 0 && cw.World.Fixtures.Find(captive.Chest) is { Contents: not null } kept) return kept;

        return cw.Container(owner, carrier.At, StoreReach);
    }

    /// <summary>
    /// Moves the carrier's tagged gear into the chest and locks it.
    /// </summary>
    static void Deposit(CaptiveWorld cw, PlayerCaptive captive, Found carrier, Fixture chest, string tag)
    {
        if (carrier.Cold.Inventory is not { } pack || chest.Contents is not { } contents) return;

        CaptiveWorld.Move(pack, contents, CaptiveWorld.Tagged(pack, tag));
        if (chest.Lock is not null) cw.World.Fixtures.SetLocked(chest, true);
        captive.Chest = chest.Id;
    }

    #endregion
}
