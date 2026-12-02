using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms.Slavery;

/// <summary>
/// The player's offer of their own slaves to a slaver (docs/open-arms.md "Selling slaves"), made in the late data phase: wherever any mod's dialogue
/// lets the player choose to trade slaves with a character (a line carrying DA 41 CHOOSE_SLAVES_SELLING or DA 42 CHOOSE_SLAVES_BUYING), the same
/// choice list gets the offer, and the slaver's answer sells the slaves near it (<see cref="SlaveSale"/>). Records <c>4800-OpenArms.mod</c> onwards.
/// </summary>
public static class SlaverLines
{
    /// <summary>
    /// The game's slave window actions (MeitouClient docs/game/dialogue.md "Enums").
    /// </summary>
    public const int ChooseSlavesSelling = 41, ChooseSlavesBuying = 42;

    /// <summary>
    /// The offer.
    /// </summary>
    static readonly ChoiceOffer Choice = new(4800, SlaveSale.SlavesNear, SlaveSale.Sell, Lines.SellSlaves, Lines.SlaverBuys, Lines.SlaverSeesNone);

    /// <summary>
    /// The actions whose choice lists get the offer.
    /// </summary>
    static readonly HashSet<int> Actions = [ChooseSlavesSelling, ChooseSlavesBuying];

    /// <summary>
    /// The player's offer.
    /// </summary>
    public static string Offer => Choice.OfferId;

    /// <summary>
    /// The offer's records, then one change per choice list it joins; none when no dialogue trades slaves.
    /// </summary>
    public static List<FcsRecord> Build(GameDatabase db) => Choice.Build(db, Actions);

    /// <summary>
    /// The lines whose choices include trading slaves, in record id order.
    /// </summary>
    public static List<GameRecord> Menus(GameDatabase db) => ChoiceOffer.Menus(db, Actions);
}
