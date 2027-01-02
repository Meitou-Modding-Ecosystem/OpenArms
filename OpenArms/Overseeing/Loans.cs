using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// Lending the caravan's slaves to another faction (docs/open-arms.md "Loans"): wherever any mod's dialogue lets the player trade, clear a bounty,
/// sell prisoners, conscript or hire with a character, the player can lend it the caravan's slaves near it for 72 game hours, for 400 cats and +1
/// relation each. They stay the player's, but obey the borrower's squad and keep by the borrower until the loan is over and their overseer comes to
/// take them back.
/// </summary>
public static class Loans
{
    #region Rules

    /// <summary>
    /// The condition: how many slaves of the player's caravans the subject could borrow now, compared with the value.
    /// </summary>
    public const int SlavesNear = 5222;

    /// <summary>
    /// The effect: the speaker or target, of another faction, borrows the caravan's slaves near it.
    /// </summary>
    public const int Lend = 5223;

    /// <summary>
    /// How near the borrower a slave of the caravan must be: 50 m.
    /// </summary>
    public const float Reach = 500;

    /// <summary>
    /// How near its overseer a slave must be to be taken back once the loan is over: 10 m.
    /// </summary>
    public const float CollectReach = 100;

    /// <summary>
    /// A loan's length in game hours, and what the borrower pays and how much its faction's relation toward the player's rises, per slave.
    /// </summary>
    public const double LoanHours = 72;

    /// <summary>
    /// What the borrower pays per slave, and how much its faction's relation toward the player's rises per slave.
    /// </summary>
    public const int Pay = 400, Relation = 1;

    /// <summary>
    /// Whether a loan can be taken back: it is over and the overseer stands near the slave.
    /// </summary>
    public static bool Collectable(double now, double until, float overseerDistance) => now >= until && overseerDistance <= CollectReach;

    /// <summary>
    /// Whether a pen's slave can be lent now: out with the caravan and not on loan already.
    /// </summary>
    public static bool Lends(Pen pen) => pen.Away && !pen.OnLoan;

    #endregion

    #region Lending

    /// <summary>
    /// Registers the codes; <paramref name="board"/> gives the running world's desks and <paramref name="relations"/> its factions' relations.
    /// </summary>
    public static void Register(ModContext context, Func<OverseerBoard?> board, Func<FactionRelations?> relations)
    {
        context.AddDialogueCondition(SlavesNear, check => check.Compare(board() is { } b
            ? Loanable(check.World, b, check.Subject, Lender(check.World, check.Speaker, check.Subject)).Count
            : 0));
        context.AddDialogueEffect(Lend, act =>
        {
            if (board() is { } b) Lent(act, b, relations());
        });
    }

    /// <summary>
    /// The effect, with whichever side of the line is of another faction as the borrower: each slave keeps by it until the loan is over, the player
    /// is paid and the borrower's faction likes the player's better.
    /// </summary>
    static void Lent(DialogueAct act, OverseerBoard board, FactionRelations? relations)
    {
        var world = act.World;
        LendTo(world, board, Borrower(world, act.Speaker) is not null ? act.Speaker : act.Target, relations, Lender(world, act.Speaker, act.Target));
    }

    /// <summary>
    /// The faction lending: the played side of the conversation (<see cref="Played.SideOf"/>), else the host's.
    /// </summary>
    static int Lender(World world, CharacterId a, CharacterId b) => Played.SideOf(world, a, b) is >= 0 and var f ? f : world.Player.Faction;

    /// <summary>
    /// Lends the caravan slaves of <paramref name="lender"/> (a played faction, -1: the host's) near <paramref name="borrower"/>, of a faction no
    /// human plays, to it: each keeps by it until the loan is over, the lender is paid and the borrower's faction likes the lender's better.
    /// Answers how many were lent.
    /// </summary>
    public static int LendTo(World world, OverseerBoard board, CharacterId borrower, FactionRelations? relations, int lender = -1)
    {
        if (lender < 0) lender = world.Player.Faction;
        if (Borrower(world, borrower) is not { } them) return 0;

        var lent = Loanable(world, board, borrower, lender);
        ulong id = world.LastingIds.GetOrGive(borrower).Value;
        foreach (var (pen, slot) in lent) Hand(world, pen, slot, them, id);

        if (lent.Count == 0) return 0;

        Played.Pay(world, lender, Pay * lent.Count);
        Prisoners.Earnings.Add(world, lender, Prisoners.Income.Rent, Pay * lent.Count);
        relations?.Add(them.Faction, lender, Relation * lent.Count);
        return lent.Count;
    }

    /// <summary>
    /// Lends one slave: it obeys the borrower's squad (so the game doesn't take it for escaped far from its overseer) and its duty keeps it by the
    /// borrower until the loan is over.
    /// </summary>
    static void Hand(World world, Pen pen, int slot, CharacterCold borrower, ulong borrowerId)
    {
        if (world.Characters.Cold(slot) is not { } c) return;

        c.SlaveMaster = borrower.SquadId;
        pen.LoanUntil = world.GameHours + LoanHours;
        pen.Borrower = borrowerId;
        pen.Away = false;
    }

    /// <summary>
    /// Whether a slave may be lent: one missing a leg never is.
    /// </summary>
    public static bool Lendable(CharacterCold slave) => slave.Medical is not { MissingLeg: true };

    /// <summary>
    /// The pens and slots of <paramref name="lender"/>'s caravan slaves ticked to rent out (<see cref="Lends"/>) out of their cages within
    /// <see cref="Reach"/> of the borrower. A slave missing a leg is never lent.
    /// </summary>
    static List<(Pen Pen, int Slot)> Loanable(World world, OverseerBoard board, CharacterId borrower, int lender)
    {
        var table = world.Characters;
        if (Borrower(world, borrower) is null || !table.TryResolveNext(borrower, out int b)) return [];

        var at = table.Next[b].Position;
        var near = new List<(Pen, int)>();
        var pens = board.Desks.Values.Where(d => Missions.FactionOf(world, d) == lender).SelectMany(d => d.Pens).Where(Lends);
        foreach (var pen in pens)
        {
            if (SlaveSlot(world, pen) is not { } slot || table.Cold(slot) is not { IsImprisoned: false } c || !PenSight.IsSlaveOf(world, c, lender)) continue;
            if (!Lendable(c)) continue;
            if (Vector3.Distance(table.Next[slot].Position, at) <= Reach) near.Add((pen, slot));
        }

        return near;
    }

    /// <summary>
    /// A character's cold record when no human plays its faction, so it can borrow.
    /// </summary>
    static CharacterCold? Borrower(World world, CharacterId character) =>
        world.Characters.TryResolveNext(character, out int slot)
        && world.Characters.Cold(slot) is { IsPlayer: false, SlaveState: 0 } c && c.Faction >= 0 && !Played.Faction(world, c.Faction) ? c : null;

    #endregion

    #region Taking back

    /// <summary>
    /// Ends each loan that is over where the desk's overseer stands by the slave: it obeys the overseer's squad again and rejoins the caravan. A
    /// slave dead, gone or no longer the desk's faction's ends its loan, and so does a borrower dead or gone: the slave obeys the overseer again at once.
    /// </summary>
    public static void Collect(World world, OverseerBoard board)
    {
        foreach (var desk in board.Desks.Values)
        {
            foreach (var pen in desk.Pens.Where(p => p.OnLoan)) CollectOne(world, desk, pen);
        }
    }

    /// <summary>
    /// One pen's loan.
    /// </summary>
    static void CollectOne(World world, Desk desk, Pen pen)
    {
        if (SlaveSlot(world, pen) is not { } slot || world.Characters.Cold(slot) is not { } c || !PenSight.IsSlaveOf(world, c, Missions.FactionOf(world, desk)))
        {
            End(pen);
            return;
        }

        var overseer = Caravan.OverseerOf(world, desk.Site);
        bool borrowerGone = BorrowerOf(world, pen) is null;
        if (overseer.IsNone || !world.Characters.TryResolveNext(overseer, out int o) || world.Characters.Cold(o) is not { } oc)
        {
            if (borrowerGone) End(pen);
            return;
        }

        float distance = Vector3.Distance(world.Characters.Next[o].Position, world.Characters.Next[slot].Position);
        if (!borrowerGone && !Collectable(world.GameHours, pen.LoanUntil, distance)) return;

        c.SlaveMaster = oc.SquadId;
        End(pen);
        if (!borrowerGone) world.Bark(overseer, ModText.Get(Lines.LoanCollected[(int)((ulong)world.Tick % (ulong)Lines.LoanCollected.Length)]));
    }

    /// <summary>
    /// What the desk shows for a slave on loan: the hours left, or that the overseer can fetch it.
    /// </summary>
    public static string Status(double now, double until) =>
        now < until ? $"On loan for {Math.Ceiling(until - now):0} more hour" + (until - now > 1 ? "s" : "") : LoanOver;

    /// <summary>
    /// The desk's status of a slave whose loan is over, waiting for its overseer.
    /// </summary>
    public const string LoanOver = "Loan over, waiting for the overseer";

    /// <summary>
    /// Ends a pen's loan.
    /// </summary>
    static void End(Pen pen)
    {
        pen.LoanUntil = double.NaN;
        pen.Borrower = 0;
    }

    /// <summary>
    /// The borrower of a pen's slave on loan, if it is in the world.
    /// </summary>
    public static CharacterId? BorrowerOf(World world, Pen pen)
    {
        if (!pen.OnLoan || pen.Borrower == 0) return null;

        var who = world.LastingIds.Find(new LastingId(pen.Borrower));
        return !who.IsNone && world.Characters.TryResolveNext(who, out int slot) && world.Characters.Next[slot].Alive ? who : null;
    }

    /// <summary>
    /// The living slot of a pen's slave, whoever owns it now.
    /// </summary>
    public static int? SlaveSlot(World world, Pen pen)
    {
        if (pen.Slave == 0) return null;

        var who = world.LastingIds.Find(new LastingId(pen.Slave));
        if (who.IsNone || !world.Characters.TryResolveNext(who, out int slot) || !world.Characters.Next[slot].Alive) return null;

        return world.Characters.Cold(slot) is { Medical.Dead: false } ? slot : null;
    }

    #endregion
}
