using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carrying;
using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// Selling the player's slaves to slavers (docs/open-arms.md "Selling slaves"): the price, who can be sold, and where the offer joins the game's
/// slave trading choices.
/// </summary>
public sealed class SlaveSaleTests
{
    #region Rules

    [Theory]
    [InlineData(1, 1, 1, 1, 1, 1, 400)]
    [InlineData(3, 1, 3, 3, 3, 3, 400)]
    [InlineData(30, 1, 30, 30, 30, 30, 4000)]
    [InlineData(1, 30, 30, 30, 30, 30, 4000)]
    [InlineData(60, 1, 60, 60, 60, 60, 8000)]
    [InlineData(40, 1, 20, 35, 25, 30, 4000)]
    [InlineData(10, 1, 8, 12, 9, 11, 1330)]
    public void A_fresh_recruit_fetches_400_and_combat_skills_of_30_fetch_4000(float melee, float martial, float defence, float dodge,
        float strength, float toughness, long price)
    {
        Assert.Equal(price, SlaveSale.Price(melee, martial, defence, dodge, strength, toughness));
    }

    [Theory]
    [InlineData(false, 1, true, true, 100, true)]
    [InlineData(false, 1, true, true, SlaveSale.Reach, true)]
    [InlineData(false, 1, true, true, SlaveSale.Reach + 1, false)]
    [InlineData(false, 2, true, true, 100, false)]
    [InlineData(false, 0, true, true, 100, false)]
    [InlineData(false, 1, false, true, 100, false)]
    [InlineData(false, 1, true, false, 100, false)]
    [InlineData(true, 1, true, true, 100, false)]
    public void Only_a_living_obedient_slave_of_the_players_near_the_slaver_is_sold(bool isPlayer, byte state, bool owned, bool alive, float distance,
        bool sellable)
    {
        Assert.Equal(sellable, SlaveSale.Sellable(isPlayer, state, owned, alive, distance));
    }

    [Fact]
    public void A_captive_player_character_is_sold_to_a_slaver_as_the_overseers_slaves_are()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        var player = new CharacterCold { Name = "Hanbu", Faction = 2, IsPlayer = true, SlaveState = 1, SlaveOwner = 3, SlaveMaster = 7 };
        var captive = world.Characters.Spawn(new CharacterHot { Health = 100 }, player, 0);
        var slaver = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Slaver", Faction = 5, SquadId = 9 }, 0);
        world.Characters.TryResolveNext(captive, out int slot);

        long paid = SlaveSale.SellCaptive(world, slot, slaver, seller: 3);

        Assert.Equal(SlaveSale.FloorPrice, paid);
        Assert.Equal((1, 5, 9), (player.SlaveState, player.SlaveOwner, player.SlaveMaster));
    }

    [Fact]
    public void A_slave_on_the_overseers_shoulder_is_sold_and_let_go_of()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.AddSystem(new CarrySystem(GameConstants.Default, BodyOptions.Default));
        world.Player.Faction = 2;
        var taban = new CharacterCold { Name = "Taban", Faction = 2, IsPlayer = true };
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 }, taban, 0);
        var cold = new CharacterCold { Name = "Bonk", Faction = 6, SlaveState = 1, SlaveOwner = 2, CarriedBy = overseer };
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100 }, cold, 0);
        taban.Carrying = slave;
        var slaver = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Slaver", Faction = 5, SquadId = 9 }, 0);
        world.Characters.TryResolveNext(slave, out int slot);

        Assert.True(SlaveSale.SellCaptive(world, slot, slaver, seller: 2) > 0);
        Assert.Equal(5, cold.SlaveOwner);
        Assert.Equal((CharacterId.None, CharacterId.None), (cold.CarriedBy, taban.Carrying));
    }

    [Fact]
    public void A_slave_sold_to_a_slaver_with_no_squad_keeps_neither_its_old_master_nor_its_overseer()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        var overseer = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Overseer", Faction = 2, IsPlayer = true }, 0);
        var cold = new CharacterCold { Name = "Bonk", Faction = 6, SlaveState = 1, SlaveOwner = 2, SlaveMaster = 7, SlaveOwnerCharacter = overseer };
        var slave = world.Characters.Spawn(new CharacterHot { Health = 100 }, cold, 0);
        var slaver = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Slaver", Faction = 5, SquadId = -1 }, 0);
        world.Characters.TryResolveNext(slave, out int slot);

        Assert.True(SlaveSale.SellCaptive(world, slot, slaver, seller: 2) > 0);
        Assert.Equal((5, -1, CharacterId.None), (cold.SlaveOwner, cold.SlaveMaster, cold.SlaveOwnerCharacter));
    }

    [Fact]
    public void A_player_character_is_no_buyer()
    {
        using var world = new World(new WorldSettings { Seed = 7, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = 2;
        var player = new CharacterCold { Name = "Hanbu", Faction = 2, IsPlayer = true, SlaveState = 1, SlaveOwner = 3 };
        var captive = world.Characters.Spawn(new CharacterHot { Health = 100 }, player, 0);
        var other = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Couf", Faction = 2, IsPlayer = true }, 0);
        world.Characters.TryResolveNext(captive, out int slot);

        Assert.Equal(0, SlaveSale.SellCaptive(world, slot, other, seller: 3));
        Assert.Equal(3, player.SlaveOwner);
    }

    [Fact]
    public void The_escort_walks_the_player_well_inside_the_sales_reach() => Assert.True(Captivity.Escort.SaleDistance < SlaveSale.Reach);

    #endregion

    #region Records

    /// <summary>
    /// A slave shop's talk: the shopkeeper's greeting offers the player's choice to sell, which opens the window (DA 41); a slaver whose answer to
    /// the player's question opens the buying window (DA 42); and a barman with no slave trade.
    /// </summary>
    static GameDatabase Game(bool slavers = true)
    {
        var sellAction = Action("10-base", SlaverLines.ChooseSlavesSelling);
        var buyAction = Action("11-base", SlaverLines.ChooseSlavesBuying);
        var sell = Line("20-base", PrisonerDialogue.Player, effect: slavers ? sellAction.StringId : null);
        var greeting = Line("21-base", PrisonerDialogue.Me, children: [sell.StringId]);
        var window = Line("22-base", PrisonerDialogue.Me, effect: slavers ? buyAction.StringId : null);
        var question = Line("23-base", PrisonerDialogue.Player, children: [window.StringId]);
        var hello = Line("24-base", PrisonerDialogue.Me, children: [question.StringId]);
        var drink = Line("25-base", PrisonerDialogue.Player);
        var barman = Line("26-base", PrisonerDialogue.Me, children: [drink.StringId]);

        var file = new FcsFile();
        file.Records.AddRange([sellAction, buyAction, sell, greeting, window, question, hello, drink, barman]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    [Fact]
    public void The_offer_joins_every_choice_list_that_trades_slaves()
    {
        var menus = SlaverLines.Menus(Game()).Select(m => m.StringId);

        Assert.Equal(["21-base", "24-base"], menus);
    }

    [Fact]
    public void A_slave_traders_choice_spoken_as_the_target_counts_as_the_players()
    {
        var sellAction = Action("10-base", SlaverLines.ChooseSlavesSelling);
        var sell = Line("20-base", 1, effect: sellAction.StringId);
        var greeting = Line("21-base", PrisonerDialogue.Me, children: [sell.StringId]);
        var file = new FcsFile();
        file.Records.AddRange([sellAction, sell, greeting]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");

        Assert.Equal(["21-base"], SlaverLines.Menus(db).Select(m => m.StringId));
    }

    [Fact]
    public void No_slave_trade_adds_nothing()
    {
        Assert.Empty(SlaverLines.Build(Game(slavers: false)));
    }

    [Fact]
    public void The_shopkeeper_keeps_its_own_choices_and_gains_the_offer()
    {
        var db = Game();
        db.Apply(OpenArmsData.Build(db), PrisonerDialogue.FileName);

        Assert.Equal(["20-base", SlaverLines.Offer], Children(db, "21-base"));
        Assert.Equal(["25-base"], Children(db, "26-base"));
    }

    [Fact]
    public void The_slaver_buys_while_slaves_of_the_players_stand_near_and_else_says_it_sees_none()
    {
        var db = Game();
        db.Apply(OpenArmsData.Build(db), PrisonerDialogue.FileName);
        var offer = db.Find(SlaverLines.Offer)!;
        var answers = offer.GetReferences("lines").Select(r => db.Find(r.TargetStringId)!).ToList();

        Assert.Equal(PrisonerDialogue.Player, offer.GetInt("speaker"));
        Assert.Equal(Lines.SellSlaves[0], offer.GetString("text0"));
        Assert.Equal(2, answers.Count);
        Assert.Equal((SlaveSale.SlavesNear, 2, 0), Condition(db, answers[0]));
        Assert.Equal(SlaveSale.Sell, db.Find(answers[0].GetReferences("effects").Single().TargetStringId)!.GetInt("action name"));
        Assert.Equal((SlaveSale.SlavesNear, 0, 0), Condition(db, answers[1]));
        Assert.Empty(answers[1].GetReferences("effects"));
    }

    /// <summary>
    /// A line's single condition: its code, compare by, value.
    /// </summary>
    static (int, int, int) Condition(GameDatabase db, GameRecord line)
    {
        var reference = line.GetReferences("conditions").Single();
        var action = db.Find(reference.TargetStringId)!;
        return (action.GetInt("condition name"), action.GetInt("compare by"), reference.Values.Value0);
    }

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
