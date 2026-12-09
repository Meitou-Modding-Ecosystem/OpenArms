using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// Lending the caravan's slaves (docs/open-arms.md "Loans"): when a loan can be taken back, what the desk shows, and where the offer joins the
/// game's trading, hiring and bounty choices.
/// </summary>
public sealed class LoanTests
{
    #region Rules

    [Theory]
    [InlineData(100, 172, 0, false)]
    [InlineData(172, 172, 0, true)]
    [InlineData(180, 172, Loans.CollectReach, true)]
    [InlineData(180, 172, Loans.CollectReach + 1, false)]
    [InlineData(171.9, 172, 10, false)]
    public void A_loan_is_taken_back_once_it_is_over_and_the_overseer_stands_by_the_slave(double now, double until, float distance, bool collectable)
    {
        Assert.Equal(collectable, Loans.Collectable(now, until, distance));
    }

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(true, true, true, false)]
    public void Only_a_caravan_slave_ticked_to_rent_out_and_not_on_loan_is_lent(bool away, bool onLoan, bool rent, bool lends)
    {
        var pen = new Pen("cage") { Away = away, Rent = rent, LoanUntil = onLoan ? 100 : double.NaN };
        Assert.Equal(lends, Loans.Lends(pen));
    }

    [Theory]
    [InlineData(Mission.Rent, true, false, true, true)]
    [InlineData(Mission.Rent, true, false, false, false)]
    [InlineData(Mission.Market, true, false, false, true)]
    [InlineData(Mission.Rent, false, false, true, false)]
    [InlineData(Mission.Rent, true, true, true, false)]
    public void A_rent_mission_sets_out_only_for_slaves_ticked_to_rent_out(Mission mission, bool follows, bool onLoan, bool rent, bool ready)
    {
        var pen = new Pen("cage") { Follows = follows, Rent = rent, LoanUntil = onLoan ? 100 : double.NaN };
        Assert.Equal(ready, Missions.Readies(mission, pen));
    }

    [Fact]
    public void A_carry_ends_once_its_slave_is_lent()
    {
        var slave = new CharacterId(3, 1);
        var other = new CharacterId(4, 1);

        Assert.True(Missions.Lent([(other, false), (slave, true)], slave));
        Assert.False(Missions.Lent([(slave, false), (other, true)], slave));
        Assert.False(Missions.Lent([], slave));
    }

    [Fact]
    public void A_loan_lasts_three_days_and_pays_400_and_one_relation_a_slave()
    {
        Assert.Equal((72.0, 400, 1), (Loans.LoanHours, Loans.Pay, Loans.Relation));
    }

    [Fact]
    public void The_desk_counts_down_the_loan_then_waits_for_the_overseer()
    {
        Assert.Equal("On loan for 72 more hours", Loans.Status(100, 172));
        Assert.Equal("On loan for 1 more hour", Loans.Status(171.5, 172));
        Assert.Equal(Loans.LoanOver, Loans.Status(172, 172));
    }

    [Fact]
    public void The_codes_are_listed_in_the_readme()
    {
        Assert.Subset(NumbersTests.Listed(), new HashSet<int> { Loans.SlavesNear, Loans.Lend });
    }

    #endregion

    #region Records

    /// <summary>
    /// A town's talk: a trader whose choice opens trade (DA 1), a policeman whose answer clears a bounty (DA 49), a recruiter whose choice
    /// hires (DA 46), a slaver whose choice opens the slave window (DA 41) and a barman with nothing to offer.
    /// </summary>
    static GameDatabase Game()
    {
        var trade = Action("10-base", LoanLines.Trade);
        var bounty = Action("11-base", LoanLines.ClearBounty);
        var hire = Action("12-base", LoanLines.ChooseHiringContract);
        var slaves = Action("13-base", SlaverLines.ChooseSlavesSelling);

        var file = new FcsFile();
        file.Records.AddRange([trade, bounty, hire, slaves]);
        file.Records.AddRange(Menu("20-base", "21-base", effect: trade.StringId));
        var cleared = Line("22-base", PrisonerDialogue.Me, effect: bounty.StringId);
        file.Records.AddRange([cleared, .. Menu("23-base", "24-base", children: [cleared.StringId])]);
        file.Records.AddRange(Menu("25-base", "26-base", effect: hire.StringId));
        file.Records.AddRange(Menu("27-base", "28-base", effect: slaves.StringId));
        file.Records.AddRange(Menu("29-base", "30-base"));

        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    [Fact]
    public void The_offer_joins_every_choice_list_that_trades_hires_or_keeps_the_law()
    {
        var menus = LoanLines.Menus(Game()).Select(m => m.StringId);

        Assert.Equal(["21-base", "24-base", "26-base"], menus);
    }

    [Fact]
    public void The_trader_keeps_its_choices_and_gains_the_loan_and_the_slaver_only_the_sale()
    {
        var db = Game();
        var file = OpenArmsData.Build(db);
        db.Apply(file, PrisonerDialogue.FileName);

        Assert.Equal(["20-base", LoanLines.Offer], Children(db, "21-base"));
        Assert.Equal(["27-base", SlaverLines.Offer], Children(db, "28-base"));
        Assert.Equal(["29-base"], Children(db, "30-base"));
        Assert.Equal((3, 1), (OpenArmsData.LoanMenuCount(file), OpenArmsData.SlaverMenuCount(file)));
    }

    [Fact]
    public void The_borrower_takes_them_while_the_caravans_slaves_stand_near_and_else_asks_to_see_them()
    {
        var db = Game();
        db.Apply(OpenArmsData.Build(db), PrisonerDialogue.FileName);
        var offer = db.Find(LoanLines.Offer)!;
        var answers = offer.GetReferences("lines").Select(r => db.Find(r.TargetStringId)!).ToList();

        Assert.Equal(Lines.LoanSlaves[0], offer.GetString("text0"));
        Assert.Equal(Loans.SlavesNear, db.Find(answers[0].GetReferences("conditions").Single().TargetStringId)!.GetInt("condition name"));
        Assert.Equal(Loans.Lend, db.Find(answers[0].GetReferences("effects").Single().TargetStringId)!.GetInt("action name"));
        Assert.Equal(Lines.BorrowerSeesNone[0], answers[1].GetString("text0"));
        Assert.Empty(answers[1].GetReferences("effects"));
    }

    /// <summary>
    /// An NPC line offering one player's choice, with the choice's effect or next lines.
    /// </summary>
    static FcsRecord[] Menu(string choice, string menu, string? effect = null, string[]? children = null) =>
        [Line(choice, PrisonerDialogue.Player, effect, children), Line(menu, PrisonerDialogue.Me, children: [choice])];

    /// <summary>
    /// A line's next lines.
    /// </summary>
    static List<string> Children(GameDatabase db, string id) => [.. db.Find(id)!.GetReferences("lines").Select(r => r.TargetStringId)];

    /// <summary>
    /// A DIALOG_ACTION effect.
    /// </summary>
    static FcsRecord Action(string id, int action)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = "DIALOG_ACTION", RecordType = FcsRecordType.DialogAction };
        record.Ints["action name"] = action;
        return record;
    }

    /// <summary>
    /// A DIALOGUE_LINE with an effect and next lines.
    /// </summary>
    static FcsRecord Line(string id, int speaker, string? effect = null, string[]? children = null)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = "DIALOGUE_LINE", RecordType = FcsRecordType.DialogueLine };
        record.Ints["speaker"] = speaker;
        if (effect is not null) record.References["effects"] = [new FcsReference(effect, 0, 0, 0)];
        if (children is not null) record.References["lines"] = [.. children.Select(c => new FcsReference(c, 0, 0, 0))];
        return record;
    }

    #endregion
}
