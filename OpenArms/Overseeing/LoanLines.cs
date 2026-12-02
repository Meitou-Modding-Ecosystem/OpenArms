using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Overseeing;

/// <summary>
/// The player's offer to lend the caravan's slaves (docs/open-arms.md "Loans"), made in the late data phase: wherever any mod's dialogue lets the
/// player trade (DA 1 TRADE), clear a bounty (DA 49 CLEAR_BOUNTY), sell prisoners (DA 50 PLAYER_SELL_PRISONERS), conscript (DA 44
/// CHOOSE_CONSCRIPTION) or hire (DA 46 CHOOSE_HIRING_CONTRACT) with a character, the same choice list gets the offer, and the character's answer
/// borrows the caravan's slaves near it (<see cref="Loans"/>). Records <c>4810-OpenArms.mod</c> onwards.
/// </summary>
public static class LoanLines
{
    /// <summary>
    /// The game's dialogue actions of merchants, police and barracks (MeitouClient docs/game/dialogue.md "Enums").
    /// </summary>
    public const int Trade = 1, ChooseConscription = 44, ChooseHiringContract = 46, ClearBounty = 49, PlayerSellPrisoners = 50;

    /// <summary>
    /// The offer.
    /// </summary>
    static readonly ChoiceOffer Choice = new(4810, Loans.SlavesNear, Loans.Lend, Lines.LoanSlaves, Lines.BorrowerTakes, Lines.BorrowerSeesNone);

    /// <summary>
    /// The actions whose choice lists get the offer.
    /// </summary>
    static readonly HashSet<int> Actions = [Trade, ChooseConscription, ChooseHiringContract, ClearBounty, PlayerSellPrisoners];

    /// <summary>
    /// The player's offer.
    /// </summary>
    public static string Offer => Choice.OfferId;

    /// <summary>
    /// The offer's records, then one change per choice list it joins; none when no dialogue trades, hires or keeps the law.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db) => Choice.Build(db, Actions);

    /// <summary>
    /// The lines whose choices include trading, hiring or the law's business, in record id order.
    /// </summary>
    public static List<GameRecord> Menus(GameDatabase db) => ChoiceOffer.Menus(db, Actions);
}
