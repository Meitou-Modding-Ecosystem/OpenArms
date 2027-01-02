using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace OpenArms.Slavery;

/// <summary>
/// Selling the player's slaves to a slaver (docs/open-arms.md "Selling slaves"): wherever the game lets the player sell to a slaver, the player can
/// also offer the slaves of theirs standing near it. The slaver pays by each one's combat skill, and they become its slaves.
/// </summary>
public static class SlaveSale
{
    /// <summary>
    /// The condition: how many slaves of the player's the subject could buy now, compared with the value.
    /// </summary>
    public const int SlavesNear = 5218;

    /// <summary>
    /// The effect: the speaker or target, a slaver, buys the player's slaves near it.
    /// </summary>
    public const int Sell = 5219;

    /// <summary>
    /// How near the slaver a slave of the player's must be to be sold: 50 m, so a cage in the yard counts.
    /// </summary>
    public const float Reach = 500;

    /// <summary>
    /// The price of a fresh recruit, the least a slave fetches, and the combat skill it stands for: each point of combat skill is worth a third of
    /// it, so a slave with combat skills around 30 fetches 4000 cats.
    /// </summary>
    public const int FloorPrice = 400, FloorSkill = 3;

    /// <summary>
    /// Prices are rounded to this many cats.
    /// </summary>
    const int Rounding = 10;

    /// <summary>
    /// The game's slave state.
    /// </summary>
    const byte SlaveState = 1;

    /// <summary>
    /// Registers the codes.
    /// </summary>
    public static void Register(ModContext context)
    {
        context.AddDialogueCondition(SlavesNear, check => check.Compare(Near(check.World, check.Subject, Seller(check.World, check.Speaker, check.Subject)).Count));
        context.AddDialogueEffect(Sell, Sold);
    }

    /// <summary>
    /// The price a slaver pays for a slave: its combat skill (the average of its best attack, melee or martial arts, melee defence, dodge, strength
    /// and toughness) times <see cref="FloorPrice"/> over <see cref="FloorSkill"/>, rounded to 10 cats, at least <see cref="FloorPrice"/>.
    /// </summary>
    public static long Price(float meleeAttack, float martialArts, float meleeDefence, float dodge, float strength, float toughness)
    {
        float skill = (Math.Max(meleeAttack, martialArts) + meleeDefence + dodge + strength + toughness) / 5;
        long price = (long)Math.Round(skill * FloorPrice / FloorSkill / Rounding) * Rounding;
        return Math.Max(FloorPrice, price);
    }

    /// <summary>
    /// Whether a character can be sold: a slave of the player's (not escaping, not a player character) that is alive and within
    /// <see cref="Reach"/> of the slaver.
    /// </summary>
    public static bool Sellable(bool isPlayer, byte slaveState, bool ownedByPlayer, bool alive, float distance) =>
        !isPlayer && slaveState == SlaveState && ownedByPlayer && alive && distance <= Reach;

    /// <summary>
    /// The price of one character.
    /// </summary>
    static long PriceOf(CharacterCold c)
    {
        if (c.Stats is not { } stats) return FloorPrice;

        return Price(stats[StatsEnumerated.MeleeAttack], stats[StatsEnumerated.MartialArts], stats[StatsEnumerated.MeleeDefence],
            stats[StatsEnumerated.Dodge], stats[StatsEnumerated.Strength], stats[StatsEnumerated.Toughness]);
    }

    /// <summary>
    /// The effect, with whichever side of the line is not the player's as the slaver.
    /// </summary>
    static void Sold(DialogueAct act)
    {
        var world = act.World;
        SellTo(world, Buyer(world, act.Speaker) is not null ? act.Speaker : act.Target, Played.SideOf(world, act.Speaker, act.Target));
    }

    /// <summary>
    /// The faction selling: the played side of the conversation (<see cref="Played.SideOf"/>), else the host's.
    /// </summary>
    static int Seller(World world, CharacterId a, CharacterId b) => Played.SideOf(world, a, b) is >= 0 and var f ? f : world.Player.Faction;

    /// <summary>
    /// Sells the slaves of <paramref name="seller"/> (a played faction, -1: the host's) near <paramref name="slaver"/> to it, pays the seller and has
    /// the slaver say the total; answers the cats paid (0 when it can't buy or none stands near).
    /// </summary>
    public static long SellTo(World world, CharacterId slaver, int seller = -1)
    {
        if (seller < 0) seller = world.Player.Faction;
        if (Buyer(world, slaver) is not { } buyer) return 0;

        long paid = 0;
        foreach (int slot in Near(world, slaver, seller)) paid += Hand(world, slot, buyer, seller);

        if (paid == 0) return 0;

        Played.Pay(world, seller, paid);
        Prisoners.Earnings.Add(world, seller, Prisoners.Income.Sale, paid);
        world.Bark(slaver, ModText.Get(Lines.SlaverPaid(paid)));
        return paid;
    }

    /// <summary>
    /// Hands one slave to the slaver, let go of when carried (<see cref="Overseeing.SlaveCarry.Free"/>): its slave, obeying its squad, out of the player's cage if it was in one; answers its price.
    /// </summary>
    static long Hand(World world, int slot, CharacterCold buyer, int seller)
    {
        if (world.Characters.Cold(slot) is not { } c) return 0;

        long price = PriceOf(c);
        Warden.WardenNotes.Add(world, seller, c);
        Overseeing.SlaveCarry.Free(world, c);
        FixtureRegistry.Enslave(world, c, buyer.Faction, buyer.SquadId);
        if (buyer.SquadId < 0) Unmaster(c);
        if (c.IsImprisoned) world.Fixtures.Release(world, world.Characters.IdOf(slot), seller);

        return price;
    }

    /// <summary>
    /// A slave sold to a slaver with no squad keeps no master: the game's slave hand-over keeps the old master squad and owner character (the
    /// seller's overseer) when the new master is none, and the slave went on following the overseer as its Obedient Slave job.
    /// </summary>
    static void Unmaster(CharacterCold c)
    {
        c.SlaveMaster = -1;
        c.SlaveOwnerCharacter = CharacterId.None;
    }

    /// <summary>
    /// Sells one captive the player plays (a player character a faction enslaved, docs/open-arms.md "Sold on") to a slaver, as the overseer's market
    /// trip sells the player's slaves: it becomes the slaver faction's slave, obeying the slaver's squad, out of any cage, and the slaver says the
    /// price. The seller, an NPC faction, is paid nothing. Answers the price, 0 when the slaver can't buy.
    /// </summary>
    public static long SellCaptive(World world, int slot, CharacterId slaver, int seller)
    {
        if (Buyer(world, slaver) is not { } buyer) return 0;

        long paid = Hand(world, slot, buyer, seller);
        if (paid > 0) world.Bark(slaver, ModText.Get(Lines.SlaverPaid(paid)));
        return paid;
    }

    /// <summary>
    /// Whether a character buys slaves: its dialogue carries the sale (<see cref="Sell"/>), as the dealers the overseer's market trip sells to.
    /// </summary>
    public static bool Buys(World world, PopulationData pop, CharacterCold c, int slot) => DialogueOf(world, pop, c, slot).HasEffect(Sell);

    /// <summary>
    /// A character's dialogue (its record, its squad's template and its role, MeitouClient docs/game/dialogue.md "Who has which dialogue").
    /// </summary>
    public static DialogueSet DialogueOf(World world, PopulationData pop, CharacterCold c, int slot)
    {
        var squad = c.SquadId >= 0 ? world.Squads.Find(c.SquadId) : null;
        bool leader = squad is not null && squad.Leader == world.Characters.IdOf(slot);
        return pop.Dialogue.SetFor(c.RecordId, squad?.TemplateId, leader, player: false, animal: false);
    }

    /// <summary>
    /// A character's cold record when no human plays it, so it can be the buyer.
    /// </summary>
    static CharacterCold? Buyer(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot) && world.Characters.Cold(slot) is { IsPlayer: false } c
        && !Played.Faction(world, c.Faction) ? c : null;

    /// <summary>
    /// The slots of <paramref name="seller"/>'s slaves the slaver could buy now.
    /// </summary>
    static List<int> Near(World world, CharacterId slaver, int seller)
    {
        var table = world.Characters;
        if (seller < 0 || !table.TryResolveNext(slaver, out int s)) return [];

        var at = table.Next[s].Position;
        var near = new List<int>();
        for (int slot = 0; slot < table.HighWater; slot++)
        {
            if (table.Cold(slot) is not { } c) continue;

            float distance = Vector3.Distance(table.Next[slot].Position, at);
            if (Sellable(c.IsPlayer, c.SlaveState, c.SlaveOwner == seller, table.Next[slot].Alive, distance)) near.Add(slot);
        }

        return near;
    }
}
