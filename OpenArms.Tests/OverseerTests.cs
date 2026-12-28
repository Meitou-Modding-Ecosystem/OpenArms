using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The overseer desk (docs/open-arms.md "Overseer desk"): the pens' hours, what the overseer does at a pen, the lock it leaves, the desk's limits
/// and saving, what the window shows and sends, the desk's records, and the slaves' faster trades.
/// </summary>
public sealed class OverseerTests
{
    #region Pens

    [Theory]
    [InlineData(7, 19, 6.9, false)]
    [InlineData(7, 19, 7, true)]
    [InlineData(7, 19, 18.99, true)]
    [InlineData(7, 19, 19, false)]
    [InlineData(7, 19, 24 * 3 + 12, true)]
    [InlineData(22, 4, 23, true)]
    [InlineData(22, 4, 2, true)]
    [InlineData(22, 4, 12, false)]
    [InlineData(9, 9, 9, false)]
    public void A_pen_works_from_its_start_to_its_end_through_midnight(int start, int stop, double hour, bool working)
    {
        var pen = new Pen("cage") { Start = start, Stop = stop };

        Assert.Equal(working, pen.Working(hour));
    }

    [Fact]
    public void Hours_wrap_round_the_clock()
    {
        var pen = new Pen("cage");

        OverseerBoard.SetHours(pen, -1, 24);

        Assert.Equal((23, 0), (pen.Start, pen.Stop));
    }

    [Theory]
    [InlineData(false, false, true, true, PenAction.None)]
    [InlineData(true, true, true, true, PenAction.LetOut)]
    [InlineData(true, false, true, true, PenAction.LetOut)]
    [InlineData(true, true, false, true, PenAction.None)]
    [InlineData(true, false, false, true, PenAction.Lock)]
    [InlineData(true, false, true, false, PenAction.Lock)]
    [InlineData(true, true, true, false, PenAction.None)]
    public void The_overseer_lets_out_only_a_slave_in_locked_irons_in_its_hours_and_locks_an_open_cage(bool inside, bool locked, bool irons,
        bool working, PenAction action)
    {
        Assert.Equal(action, OverseerBoard.ActionAt(inside, locked, irons, working));
    }

    [Theory]
    [InlineData(Ration.Scraps, 0.5f, false, false)]
    [InlineData(Ration.Meals, 1.9f, false, true)]
    [InlineData(Ration.Meals, 2.1f, false, false)]
    [InlineData(Ration.Meals, 1.9f, true, false)]
    [InlineData(Ration.Full, 2.4f, false, true)]
    [InlineData(Ration.Full, 2.6f, false, false)]
    public void A_slave_needs_feeding_below_its_rations_mark_when_it_carries_nothing_to_eat(Ration ration, float hunger, bool carries, bool hungry)
    {
        Assert.Equal(hungry, OverseerBoard.Hungry(ration, hunger, carries));
    }

    [Fact]
    public void A_hungry_slave_inside_is_fed_before_anything_else()
    {
        Assert.Equal(PenAction.Feed, OverseerBoard.ActionAt(true, false, true, true, hungry: true));
        Assert.Equal(PenAction.None, OverseerBoard.ActionAt(false, false, true, true, hungry: true));
    }

    [Fact]
    public void A_captive_that_needs_irons_gets_them_after_feeding_and_before_being_let_out_or_locked_in()
    {
        Assert.Equal(PenAction.Feed, OverseerBoard.ActionAt(true, true, false, true, hungry: true, ironsDue: true));
        Assert.Equal(PenAction.Shackle, OverseerBoard.ActionAt(true, false, false, true, ironsDue: true));
        Assert.Equal(PenAction.Shackle, OverseerBoard.ActionAt(false, true, false, false, ironsDue: true));
        Assert.Equal(PenAction.Shackle, OverseerBoard.ActionAt(false, true, false, false, hungry: true, ironsDue: true));
    }

    [Theory]
    [InlineData(true, true, false, true, true)]
    [InlineData(false, true, false, true, false)]
    [InlineData(true, false, false, true, false)]
    [InlineData(true, true, true, true, false)]
    [InlineData(true, true, true, false, true)]
    [InlineData(false, true, true, false, false)]
    public void Auto_shackling_is_due_in_a_ticked_pen_for_a_captive_without_locked_irons_or_not_yet_enslaved(bool irons, bool held, bool locked,
        bool enslaved, bool due)
    {
        Assert.Equal(due, OverseerBoard.IronsDue(irons, held, locked, enslaved));
    }

    [Theory]
    [InlineData(true, true, true, false, IronsFrom.Relock)]
    [InlineData(false, true, true, false, IronsFrom.Pack)]
    [InlineData(false, false, true, false, IronsFrom.Drawer)]
    [InlineData(false, false, false, false, IronsFrom.None)]
    [InlineData(false, false, false, true, IronsFrom.Worn)]
    public void The_overseer_uses_a_locked_pair_worn_then_locks_an_open_one_then_its_own_pair_then_the_drawers(bool relocks, bool carries,
        bool inDrawer, bool worn, IronsFrom from)
    {
        Assert.Equal(from, OverseerBoard.IronsSource(relocks, carries, inDrawer, worn));
    }

    [Theory]
    [InlineData(false, false, true, IronsFrom.Store)]
    [InlineData(false, true, true, IronsFrom.Drawer)]
    [InlineData(true, false, true, IronsFrom.Pack)]
    [InlineData(false, false, false, IronsFrom.None)]
    public void With_none_on_it_or_in_the_drawer_the_overseer_fetches_irons_from_storage_in_the_base(bool carries, bool inDrawer, bool inStore,
        IronsFrom from) =>
        Assert.Equal(from, OverseerBoard.IronsSource(false, carries, inDrawer, worn: false, inStore));

    [Fact]
    public void A_new_pen_leaves_auto_shackling_to_the_player_and_the_check_box_says_which()
    {
        Assert.False(new Pen("cage").Irons);
        Assert.Equal("[ ] Auto-shackle", DeskWindow.AutoShackleCaption(false));
        Assert.Equal("[x] Auto-shackle", DeskWindow.AutoShackleCaption(true));
    }

    [Fact]
    public void The_tile_names_the_prisoner_and_says_whether_it_is_enslaved()
    {
        var prisoner = Tile("Hungry Bandit", enslaved: false);
        Assert.Equal("Prisoner: Hungry Bandit", DeskWindow.CaptiveText(prisoner.Slave));
        Assert.Equal("Enslaved: no", DeskWindow.EnslavedText(prisoner));
        Assert.Equal("Enslaved: yes", DeskWindow.EnslavedText(Tile("Hungry Bandit", enslaved: true)));
        Assert.Equal("Nobody in this cage", DeskWindow.CaptiveText(""));
        Assert.Equal("", DeskWindow.EnslavedText(Tile("", enslaved: false)));
    }

    /// <summary>
    /// A pen's view holding <paramref name="captive"/>.
    /// </summary>
    static PenView Tile(string captive, bool enslaved) => new("cage", "Pen", "", "Cage", 1, true, LockResult.None, captive, "", null, null, null, null, 7, 19,
        Enslaved: enslaved);

    [Fact]
    public void The_help_explains_every_row_of_the_tile_and_every_overseer_job_on_the_desk_menu()
    {
        var names = DeskWindow.HelpText.Select(h => h.Name).ToList();
        foreach (string row in (string[])["Prisoner", "Auto-shackle", "Work", "Food", "Caravan", "Remove from desk"]) Assert.Contains(row, names);
        foreach (string job in (string[])["Overseer", "Market overseer", "Rental overseer", "Copper, iron or stone overseer", "Law enforcement"])
        {
            Assert.Contains(job, names);
        }

        Assert.DoesNotContain("Caravan guard", names);

        Assert.DoesNotContain(DeskWindow.HelpText, h => h.Text.Contains("Rent out", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de_DE")]
    [InlineData("es_ES")]
    [InlineData("fr_FR")]
    [InlineData("it_IT")]
    [InlineData("pt_BR")]
    [InlineData("ru_RU")]
    [InlineData("uk_UA")]
    public void The_help_fits_its_box_in_every_language(string language)
    {
        var (used, room) = DeskWindow.HelpFit(text => GutenStructure.Localisation.ModText.Lookup(language, text));

        Assert.InRange(used, 0, room);
    }

    [Fact]
    public void Help_text_wraps_at_spaces_within_the_width()
    {
        var lines = DeskKit.Wrap("one two three four five six seven", 7.2f * 10);
        Assert.Equal(["one two", "three four", "five six", "seven"], lines);
        Assert.All(DeskWindow.HelpText.SelectMany(h => DeskKit.Wrap(h.Text, 770)), line => Assert.True(line.Length * 7.2f <= 770));
    }

    [Fact]
    public void A_ration_out_of_range_is_ignored()
    {
        var pen = new Pen("cage");

        OverseerBoard.SetRation(pen, (Ration)9);
        Assert.Equal(Ration.Meals, pen.Ration);

        OverseerBoard.SetRation(pen, Ration.Full);
        Assert.Equal(Ration.Full, pen.Ration);
    }

    [Theory]
    [InlineData(0, 112)]
    [InlineData(MathF.PI, 88)]
    public void The_overseer_and_its_slave_walk_to_the_cages_door_side_whichever_way_it_is_turned(float yaw, float doorZ)
    {
        var cage = new Meitou.Simulation.Locks.Fixture
        {
            Id = "cage", Building = "cage", Kind = Meitou.Simulation.Locks.FixtureKind.Cage, Position = new Vector3(100, 5, 100), Yaw = yaw,
            UseNodes = [new Meitou.Simulation.Locks.UseNode(new Vector3(0, 0, 12), 0)],
        };

        var front = PenSight.Front(cage, at => at with { Y = 0 });

        Assert.Equal(100, front.X, 0.01f);
        Assert.Equal(doorZ, front.Z, 0.01f);
        Assert.Equal(0, front.Y);
        Assert.Equal(5, PenSight.Front(cage, _ => null).Y);
    }

    [Fact]
    public void A_pole_without_a_door_is_walked_to_its_middle()
    {
        var pole = new Meitou.Simulation.Locks.Fixture { Id = "pole", Building = "pole", Kind = Meitou.Simulation.Locks.FixtureKind.Cage,
            Position = new Vector3(3, 0, 4) };

        Assert.Equal(new Vector3(3, 0, 4), PenSight.Front(pole, at => at with { Y = 9 }));
    }

    #endregion

    #region Desks

    [Fact]
    public void The_overseer_stands_behind_the_desk_by_the_ledger_whichever_way_it_is_turned()
    {
        var desk = new System.Numerics.Vector3(100, 5, 200);
        var quarter = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, MathF.PI / 2);

        AssertNear(new(100, 5, 200 - DeskSpot.Behind), DeskSpot.Stand(desk, System.Numerics.Quaternion.Identity));
        AssertNear(new(100 - DeskSpot.Behind, 5, 200), DeskSpot.Stand(desk, quarter));
    }

    [Fact]
    public void Behind_the_desk_the_overseer_faces_it()
    {
        var desk = new System.Numerics.Vector3(100, 5, 200);

        Assert.Equal(0, DeskSpot.Facing(DeskSpot.Stand(desk, System.Numerics.Quaternion.Identity), desk), 3);
        Assert.Equal(MathF.PI / 2, DeskSpot.Facing(new(90, 5, 200), desk), 3);
    }

    /// <summary>
    /// Two points within a hundredth of a unit.
    /// </summary>
    static void AssertNear(System.Numerics.Vector3 expected, System.Numerics.Vector3 actual) =>
        Assert.True(System.Numerics.Vector3.Distance(expected, actual) < 0.01f, $"expected {expected}, got {actual}");

    [Fact]
    public void A_desk_runs_five_cages_and_taking_one_pulls_it_off_its_desk()
    {
        var board = new OverseerBoard();

        for (int i = 0; i < Desk.MaxPens; i++) Assert.True(board.AddPen("desk", "cage" + i));

        Assert.False(board.AddPen("desk", "extra"));
        Assert.False(board.AddPen("desk", "cage0"));
        Assert.True(board.AddPen("other", "cage0"));
        Assert.Equal("other", board.PenOf("cage0")!.Value.Desk.Site);
        Assert.Equal(Desk.MaxPens - 1, board.Desks["desk"].Pens.Count);
    }

    [Fact]
    public void Saving_keeps_every_desk_and_pen()
    {
        var board = new OverseerBoard();
        board.AddPen("desk", "cage");
        var pen = board.Desks["desk"].Pens[0];
        pen.Name = "North pen";
        pen.SetAuto(["mine"]);
        OverseerBoard.SetHours(pen, 6, 20);
        (pen.Lock, pen.Slave, pen.Ration, pen.Follows, pen.Away) = (LockResult.Botched, 99, Ration.Scraps, true, true);
        (pen.LoanUntil, pen.Borrower, pen.Irons) = (130.5, 42, true);

        using var stream = new MemoryStream();
        board.Write(stream);
        stream.Position = 0;
        var loaded = new OverseerBoard();
        loaded.Read(stream);

        var back = loaded.Desks["desk"].Pens.Single();
        Assert.Equal(("cage", "North pen", null, "mine"), (back.Cage, back.Name, back.Primary, back.Auto.Single()));
        Assert.Equal((6, 20, LockResult.Botched, 99UL, Ration.Scraps), (back.Start, back.Stop, back.Lock, back.Slave, back.Ration));
        Assert.Equal((true, true), (back.Follows, back.Away));
        Assert.Equal((130.5, 42UL, true), (back.LoanUntil, back.Borrower, back.OnLoan));
        Assert.True(back.Irons);
    }

    [Fact]
    public void Desks_saved_before_the_rent_choice_still_read()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(6);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
            w.Write((byte)Ration.Full);
            w.Write(true);
            w.Write(false);
            w.Write(130.5);
            w.Write(42UL);
            w.Write(true);
            w.Write(true);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var desk = board.Desks["desk"];
        var pen = desk.Pens.Single();
        Assert.Equal((true, 42UL, true), (pen.Irons, pen.Borrower, desk.Trip));
    }

    [Fact]
    public void Desks_saved_with_the_rent_choice_skip_it_and_read_the_cages_no_desk_runs()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(8);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            WriteOldPen(w, "cage", irons: true);
            w.Write(true);
            w.Write(1);
            WriteOldPen(w, "loose", irons: false);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        Assert.Equal(("cage", true, true), (board.Desks["desk"].Pens.Single().Cage, board.Desks["desk"].Pens[0].Irons, board.Desks["desk"].Trip));
        Assert.Equal(("loose", false, 5UL), (board.Loose["loose"].Cage, board.Loose["loose"].Irons, board.Loose["loose"].Slave));
    }

    /// <summary>
    /// A pen as layout 8 wrote it, with its rent choice unticked.
    /// </summary>
    static void WriteOldPen(BinaryWriter w, string cage, bool irons)
    {
        foreach (string text in (string[])[cage, "Pen", "mine", ""]) w.Write(text);
        foreach (int value in (int[])[7, 19, 30]) w.Write(value);
        w.Write(false);
        w.Write(5UL);
        w.Write((byte)Ration.Full);
        w.Write(true);
        w.Write(false);
        w.Write(130.5);
        w.Write(42UL);
        w.Write(irons);
        w.Write(false);
    }

    [Fact]
    public void Desks_saved_before_irons_load_with_irons_off()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(5);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
            w.Write((byte)Ration.Full);
            w.Write(true);
            w.Write(false);
            w.Write(130.5);
            w.Write(42UL);
            w.Write(true);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var desk = board.Desks["desk"];
        var pen = desk.Pens.Single();
        Assert.Equal((false, true, 42UL, true), (pen.Irons, pen.Follows, pen.Borrower, desk.Trip));
    }

    [Fact]
    public void Desks_saved_before_loans_have_no_slave_on_loan()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(3);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
            w.Write((byte)Ration.Full);
            w.Write(true);
            w.Write(true);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var pen = board.Desks["desk"].Pens.Single();
        Assert.Equal((true, true, false, 0UL), (pen.Follows, pen.Away, pen.OnLoan, pen.Borrower));
    }

    [Fact]
    public void Desks_saved_before_caravans_keep_every_slave_home()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(2);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
            w.Write((byte)Ration.Full);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var pen = board.Desks["desk"].Pens.Single();
        Assert.Equal((Ration.Full, false, false), (pen.Ration, pen.Follows, pen.Away));
    }

    [Fact]
    public void Desks_saved_before_rations_load_with_meals()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(1);
            w.Write(1);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", "mine", ""]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var pen = board.Desks["desk"].Pens.Single();
        Assert.Equal(("Pen", "mine", LockResult.Good, 5UL, Ration.Meals), (pen.Name, pen.Primary, pen.Lock, pen.Slave, pen.Ration));
    }

    [Fact]
    public void Another_layout_loads_as_no_desks()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) w.Write(99);
        stream.Position = 0;
        var board = new OverseerBoard();
        board.AddPen("desk", "cage");

        board.Read(stream);

        Assert.Empty(board.Desks);
    }

    #endregion

    #region Caravan

    [Theory]
    [InlineData(true, false, true, false, true)]
    [InlineData(true, true, true, true, true)]
    [InlineData(true, false, false, true, false)]
    [InlineData(false, true, true, false, true)]
    [InlineData(false, true, true, true, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, true, false, false, false)]
    public void A_slave_called_home_keeps_following_until_the_overseer_is_back_by_the_desk(bool follows, bool away, bool slaveOut, bool home,
        bool staysAway)
    {
        Assert.Equal(staysAway, OverseerBoard.StaysAway(follows, away, slaveOut, home));
    }

    [Fact]
    public void The_overseer_makes_no_rounds_while_its_caravan_is_out_once_every_follower_is_let_out()
    {
        Assert.False(OverseerBoard.CaravanOut([(false, false, PenAction.Lock), (false, true, PenAction.LetOut)]));
        Assert.False(OverseerBoard.CaravanOut([(true, true, PenAction.None), (false, true, PenAction.LetOut)]));
        Assert.True(OverseerBoard.CaravanOut([(true, true, PenAction.None), (false, false, PenAction.Feed)]));
        Assert.True(OverseerBoard.CaravanOut([(true, false, PenAction.None)]));
        Assert.False(OverseerBoard.CaravanOut([]));
    }

    [Theory]
    [InlineData(true, true, true, CaravanWork.Working)]
    [InlineData(true, true, false, CaravanWork.Working)]
    [InlineData(true, false, true, CaravanWork.Going)]
    [InlineData(true, false, false, CaravanWork.Dropped)]
    [InlineData(false, true, true, CaravanWork.Dropped)]
    public void A_caravan_works_a_site_only_while_its_overseer_does(bool leads, bool operates, bool ordered, CaravanWork state)
    {
        Assert.Equal(state, OverseerBoard.WorkState(leads, operates, ordered));
    }

    [Fact]
    public void A_slave_with_the_caravan_works_the_overseers_site_and_else_its_own_workplace_in_its_hours()
    {
        var pen = new Pen("cage");
        var leader = new Meitou.Simulation.CharacterId(3, 1);

        Assert.Equal("ore", new Duty(pen, default, default, "mine", true, leader, "ore").WorkSite);
        Assert.Null(new Duty(pen, default, default, "mine", true, leader).WorkSite);
        Assert.Equal("mine", new Duty(pen, default, default, "mine", true).WorkSite);
        Assert.Null(new Duty(pen, default, default, "mine", false).WorkSite);
        Assert.NotEqual(new Duty(pen, default, default, "mine", true, leader).Mode, new Duty(pen, default, default, "mine", true, leader, "ore").Mode);
    }

    [Theory]
    [InlineData(100, false, false)]
    [InlineData(130, false, true)]
    [InlineData(60, true, true)]
    [InlineData(40, true, false)]
    public void A_caravan_slave_runs_to_catch_up_once_far_behind_and_follows_again_once_close(float distance, bool wasFar, bool far)
    {
        Assert.Equal(far, SlaveDuty.FallsBehind(distance, wasFar));
    }

    [Fact]
    public void A_slave_whose_work_stopped_by_itself_is_restarted_while_it_should_work()
    {
        var pen = new Pen("cage");
        var leader = new Meitou.Simulation.CharacterId(3, 1);
        var works = new Duty(pen, default, default, "mine", true);

        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.Operate, SlaveDuty.KeptTask(works));
        Assert.Null(SlaveDuty.KeptTask(works with { Working = false }));
        Assert.Null(SlaveDuty.KeptTask(works with { Workplace = null }));
        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.Operate, SlaveDuty.KeptTask(works with { Leader = leader, Node = "ore" }));
        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.Follow, SlaveDuty.KeptTask(works with { Leader = leader }));
    }

    [Fact]
    public void A_slave_with_no_duty_left_is_let_go()
    {
        var kept = new Meitou.Simulation.CharacterId(1, 1);
        var sold = new Meitou.Simulation.CharacterId(2, 1);
        var pen = new Pen("cage");
        var duties = new Dictionary<Meitou.Simulation.CharacterId, Duty> { [kept] = new Duty(pen, default, default, "farm", true) };

        Assert.Equal([sold], SlaveDuty.Released([kept, sold], duties));
        Assert.Empty(SlaveDuty.Released([kept], duties));
    }

    [Fact]
    public void A_slave_works_the_first_workplace_with_work_and_room_else_the_first_with_room_else_none()
    {
        WorkOption farm = new("farm", true, true), well = new("well", true, true);

        Assert.Equal("well", SlaveDuty.Choose([farm with { HasWork = false }, well], null, false, false));
        Assert.Equal("well", SlaveDuty.Choose([farm with { Free = false }, well], null, false, false));
        Assert.Equal("farm", SlaveDuty.Choose([farm with { HasWork = false }, well with { Free = false }], null, false, false));
        Assert.Null(SlaveDuty.Choose([farm with { Free = false }, well with { Free = false }], null, false, false));
        Assert.Null(SlaveDuty.Choose([], null, false, false));
    }

    [Fact]
    public void A_slave_finishes_its_stretch_of_fallback_work_before_going_back_up_its_list()
    {
        WorkOption farm = new("farm", true, true), well = new("well", true, true), mine = new("mine", true, true);

        Assert.Equal("well", SlaveDuty.Choose([farm, well], "well", ended: false, settled: false));
        Assert.Equal("farm", SlaveDuty.Choose([farm, well], "well", ended: false, settled: true));
        Assert.Equal("well", SlaveDuty.Choose([farm with { HasWork = false }, well, mine], "well", ended: false, settled: true));
        Assert.Equal("farm", SlaveDuty.Choose([farm, well], "well", ended: true, settled: false));
        Assert.Equal("mine", SlaveDuty.Choose([farm with { Free = false }, well with { HasWork = false }, mine], "well", ended: true, settled: false));
    }

    [Fact]
    public void The_primary_work_comes_first_then_the_auto_work_list_or_best_skill_first()
    {
        var pen = new Pen("cage") { Primary = "farm" };
        pen.SetAuto(["well", "forge", "farm", "lab", "well"]);
        var skills = new Dictionary<string, float> { ["well"] = 5, ["forge"] = 40, ["lab"] = 5 };

        Assert.Equal(["well", "forge", "lab"], pen.Auto);
        Assert.Equal(["farm", "well", "forge", "lab"], SlaveDuty.Order(pen, s => skills.GetValueOrDefault(s)));
        pen.BySkill = true;
        Assert.Equal(["farm", "forge", "well", "lab"], SlaveDuty.Order(pen, s => skills.GetValueOrDefault(s)));
        pen.Primary = null;
        Assert.Equal(["forge", "well", "lab"], SlaveDuty.Order(pen, s => skills.GetValueOrDefault(s)));
    }

    [Fact]
    public void The_auto_work_screen_inserts_before_the_entry_dropped_on_and_double_clicks_add_or_take_off()
    {
        string[] list = ["a", "b", "c"];

        Assert.Equal(["a", "x", "b", "c"], AutoList.Insert(list, "x", 1));
        Assert.Equal(["a", "b", "c", "x"], AutoList.Insert(list, "x", 9));
        Assert.Equal(["c", "a", "b"], AutoList.Insert(list, "c", 0));
        Assert.Equal(["b", "a", "c"], AutoList.Insert(list, "a", 2));
        Assert.Equal(["a", "b", "c", "x"], AutoList.Toggle(list, "x"));
        Assert.Equal(["a", "c"], AutoList.Toggle(list, "b"));
        Assert.Equal(["a", "c"], AutoList.Remove(list, "b"));
        Assert.Equal(["Forge"], AutoList.Filter([new WorkRow("1", "Forge"), new WorkRow("2", "Well")], " for ").Select(r => r.Caption));
    }

    [Fact]
    public void The_work_buttons_say_what_they_set()
    {
        Assert.Equal("Set Primary Work", DeskWindow.PrimaryCaption);
        Assert.Equal("Configure Auto-Work", DeskWindow.AutoCaption);
    }

    [Theory]
    [InlineData("mine", "well", "mine", "well")]
    [InlineData("", "well", "well", "")]
    public void A_two_slot_save_makes_the_first_the_primary_and_the_second_the_auto_work(string first, string second, string primary, string auto)
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (int value in (int[])[1, 1]) w.Write(value);
            w.Write("desk");
            w.Write(1);
            foreach (string text in (string[])["cage", "Pen", first, second]) w.Write(text);
            foreach (int value in (int[])[7, 19, 30]) w.Write(value);
            w.Write(false);
            w.Write(5UL);
        }

        stream.Position = 0;
        var board = new OverseerBoard();
        board.Read(stream);

        var pen = board.Desks["desk"].Pens.Single();
        Assert.Equal((primary, auto), (pen.Primary, string.Join(",", pen.Auto)));
    }

    [Fact]
    public void A_change_of_workplace_restarts_the_duty()
    {
        var works = new Duty(new Pen("cage"), default, default, "farm", true);

        Assert.NotEqual(works.Mode, (works with { Workplace = "well" }).Mode);
    }

    [Fact]
    public void A_caravan_slave_follows_catches_up_or_works_and_a_change_restarts_it()
    {
        var pen = new Pen("cage");
        var leader = new Meitou.Simulation.CharacterId(3, 1);
        var follows = new Duty(pen, default, default, null, true, leader);
        var catchesUp = follows with { Far = true };

        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.Follow, follows.CaravanTask);
        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.GoTo, catchesUp.CaravanTask);
        Assert.Equal(Meitou.Simulation.Movement.CharacterTask.Operate, (follows with { Node = "ore" }).CaravanTask);
        Assert.Null(new Duty(pen, default, default, null, true).CaravanTask);
        Assert.NotEqual(follows.Mode, catchesUp.Mode);
    }

    [Fact]
    public void The_caravan_screen_names_each_behaviour_and_the_rotation()
    {
        Assert.Equal("Configure Caravan Behavior", DeskWindow.CaravanScreenCaption);
        Assert.Equal(["Stay Home", "Go with the Overseer", "Mine Nearby Copper", "Mine Nearby Stone", "Mine Nearby Iron", "Rent", "Sell", "Turn in to Police"],
            DeskWindow.Kinds.Select(DeskWindow.KindName));
        Assert.Equal("Rotation: base work, mine copper, base work, rent, then again.", DeskWindow.RotationText([Mission.MineCopper, Mission.Rent], true));
        Assert.Equal("Rotation: sell, then again.", DeskWindow.RotationText([Mission.Market], false));
    }

    [Fact]
    public void Saving_keeps_each_pens_caravan_behaviour_and_the_desks_rotation_and_towns()
    {
        var board = new OverseerBoard();
        board.AddPen("desk", "cage");
        var desk = board.Desks["desk"];
        desk.Pens[0].Caravan = CaravanKind.Police;
        (desk.Day, desk.Turn, desk.BaseDay, desk.Mission) = (12, 1, true, Mission.Rent);
        desk.Towns[Mission.Market] = "town@3";

        using var stream = new MemoryStream();
        board.Write(stream);
        stream.Position = 0;
        var loaded = new OverseerBoard();
        loaded.Read(stream);

        var back = loaded.Desks["desk"];
        Assert.Equal(CaravanKind.Police, back.Pens[0].Caravan);
        Assert.Equal((12, 1, true, Mission.Rent), (back.Day, back.Turn, back.BaseDay, back.Mission));
        Assert.Equal("town@3", back.Towns[Mission.Market]);
    }

    #endregion

    #region Window

    /// <summary>
    /// A desk view with two workplaces and one pen.
    /// </summary>
    static (DeskView Desk, PenView Pen) View(Choice? work = null)
    {
        var pen = new PenView("cage", "Cage", "", "Cage", 40, true, LockResult.None, "Ruka", "Locked in", (20, 80), null, null, work, 7, 19);
        var desk = new DeskView("desk", "Desk", "", [pen], [], [new Choice("mine", "Mine"), new Choice("farm", "Farm")]);
        return (desk, pen);
    }

    [Fact]
    public void The_work_picker_lists_every_workplace_by_name_with_the_slaves_skill_where_the_work_uses_one()
    {
        Choice[] work = [new("w1", "Weapon Smith", StatsEnumerated.SmithingWeapon), new("m1", "iron mine"), new("f1", "Farm", StatsEnumerated.Farming),
            new("a1", "Weapon Smith", StatsEnumerated.SmithingWeapon)];
        var skills = new Dictionary<StatsEnumerated, float> { [StatsEnumerated.SmithingWeapon] = 23.8f, [StatsEnumerated.Farming] = 4 };

        var rows = WorkPicker.Rows(work, skills);

        Assert.Equal(["f1", "m1", "a1", "w1"], rows.Select(r => r.Id));
        Assert.Equal(["Farm (Farming 4)", "iron mine", "Weapon Smith (Weapon Smithing 23)", "Weapon Smith (Weapon Smithing 23)"], rows.Select(r => r.Caption));
    }

    [Fact]
    public void The_work_pickers_search_keeps_the_workplaces_whose_caption_has_it_in_any_case()
    {
        Choice[] work = [new("w1", "Weapon Smith", StatsEnumerated.SmithingWeapon), new("m1", "Iron Mine"), new("f1", "Farm", StatsEnumerated.Farming),
            new("s1", "Shackle Station", StatsEnumerated.SmithingWeapon)];

        Assert.Equal(["s1", "w1"], WorkPicker.Shown(work, null, "  smith ").Select(r => r.Id));
        Assert.Equal(["f1"], WorkPicker.Shown(work, null, "FARMING").Select(r => r.Id));
        Assert.Equal(4, WorkPicker.Shown(work, null, "").Count);
        Assert.Empty(WorkPicker.Shown(work, null, "stove"));
    }

    [Fact]
    public void Without_a_slave_in_the_world_the_picker_names_the_skill_but_no_level()
    {
        var row = WorkPicker.Rows([new Choice("c1", "Cooking Stove", StatsEnumerated.Cooking)], null).Single();

        Assert.Equal("Cooking Stove (Cooking)", row.Caption);
        Assert.Equal(("Armour Smithing", "Crossbow Smithing", "Labouring"),
            (WorkPicker.SkillName(StatsEnumerated.SmithingArmour), WorkPicker.SkillName(StatsEnumerated.SmithingBow), WorkPicker.SkillName(StatsEnumerated.Labouring)));
    }

    [Fact]
    public void The_picker_pages_its_workplaces_and_always_has_one_page()
    {
        Assert.Equal((1, 1, 2), (WorkPicker.Pages(0, 24), WorkPicker.Pages(24, 24), WorkPicker.Pages(25, 24)));
    }

    [Fact]
    public void A_workplaces_skill_is_the_stat_used_of_the_function_a_character_operates()
    {
        var bench = Rec("10-base", FcsRecordType.BuildingFunctionality, "weapon smithing");
        bench.Ints["function"] = 4;
        bench.Ints["stat used"] = (int)StatsEnumerated.SmithingWeapon;
        var mine = Rec("11-base", FcsRecordType.BuildingFunctionality, "mine");
        mine.Ints["function"] = 1;
        var file = new FcsFile();
        file.Records.AddRange([bench, mine, Building("20-base", "Weapon Smith", bench.StringId), Building("21-base", "Iron Mine", mine.StringId)]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");

        Assert.Equal(StatsEnumerated.SmithingWeapon, Workplaces.Skill(db, "20-base"));
        Assert.Equal(StatsEnumerated.None, Workplaces.Skill(db, "21-base"));
        Assert.Equal(StatsEnumerated.None, Workplaces.Skill(db, "missing"));
    }

    [Fact]
    public void The_window_writes_changes_with_their_sign_and_the_lock_as_it_stands()
    {
        Assert.Equal(("+2", "-5", "0", "+1.5"), (DeskWindow.Signed(2), DeskWindow.Signed(-5), DeskWindow.Signed(0.01), DeskWindow.Signed(1.5)));
        Assert.Equal("volatility +2, resistance -5", DeskWindow.Change((2, -5)));
        Assert.Equal("no full day yet", DeskWindow.Change(null));
        Assert.Equal("07:00", DeskWindow.Hour(7));

        var (_, pen) = View();
        Assert.Equal("Lock 40, locked", DeskWindow.LockText(pen));
        Assert.Equal("Lock 40, open (sloppy lock)", DeskWindow.LockText(pen with { Locked = false, Lock = LockResult.Sloppy }));
        Assert.Equal("Lock 40, locked (clean lock)", DeskWindow.LockText(pen with { Lock = LockResult.Clean }));
        Assert.Equal("Lock 40, locked (botched lock)", DeskWindow.LockText(pen with { Lock = LockResult.Botched }));
        Assert.Equal("Lock 40, locked", DeskWindow.LockText(pen with { Lock = LockResult.Good }));
    }

    [Fact]
    public void The_lock_line_tells_the_cage_quality_and_the_overseer_odds()
    {
        var (_, pen) = View();

        Assert.Equal("Cage quality 75. No overseer at the desk.", DeskWindow.LockTip(pen with { Quality = 75 }));
        Assert.Equal("Cage quality 75. The overseer locks it well 63% of the time, more as its Engineering grows.",
            DeskWindow.LockTip(pen with { Quality = 75, PassChance = 62.6 }));
    }

    [Fact]
    public void The_food_button_moves_through_the_rations()
    {
        Assert.Equal(Ration.Meals, DeskWindow.NextRation(Ration.Scraps));
        Assert.Equal(Ration.Full, DeskWindow.NextRation(Ration.Meals));
        Assert.Equal(Ration.Scraps, DeskWindow.NextRation(Ration.Full));
        Assert.Equal(["scraps", "meals", "full"], Enum.GetValues<Ration>().Select(DeskWindow.RationName));
    }

    [Fact]
    public void Text_shrinks_to_fit_before_it_is_cut()
    {
        Assert.Equal(("Short", 1f), DeskKit.Fit("Short", 200));

        var (shrunk, scale) = DeskKit.Fit(new string('a', 30), 180);
        Assert.Equal(30, shrunk.Length);
        Assert.InRange(scale, DeskKit.SmallestScale, 1);

        var (cut, smallest) = DeskKit.Fit(new string('a', 100), 100);
        Assert.EndsWith("…", cut);
        Assert.Equal(DeskKit.SmallestScale, smallest);
    }

    #endregion

    #region Records

    /// <summary>
    /// Ids in the stand-in game: a table, a cage and their functions, a race and <c>_Default Start</c>.
    /// </summary>
    const string Table = "10-base", Cage = "11-base", Race = "20-base";

    /// <summary>
    /// A new record, as a data file adds one.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A game with a table, a cage in the PRISONERS category, a race and <c>_Default Start</c>; with the imported desk model when asked; with no
    /// table when asked.
    /// </summary>
    static GameDatabase Game(bool look = false, bool table = true)
    {
        var tableFunction = Rec("1-base", FcsRecordType.BuildingFunctionality, "table");
        tableFunction.Ints["function"] = 16;
        var cageFunction = Rec("2-base", FcsRecordType.BuildingFunctionality, "cage");
        cageFunction.Ints["function"] = 8;
        var cage = Building(Cage, "Prisoner Cage", cageFunction.StringId);
        cage.Strings["building category"] = "PRISONERS";

        var file = new FcsFile();
        file.Records.AddRange([tableFunction, cageFunction, cage, Rec(Race, FcsRecordType.Race, "Greenlander"),
            Rec("5359-gamedata.base", FcsRecordType.Research, "_Default Start")]);
        if (table) file.Records.Add(Building(Table, "Table", tableFunction.StringId));
        if (look) file.Records.Add(Rec(DeskRecords.DeskLook, FcsRecordType.Building, "Overseer Desk model"));

        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A BUILDING with a function and a cost.
    /// </summary>
    static FcsRecord Building(string id, string name, string function)
    {
        var record = Rec(id, FcsRecordType.Building, name);
        record.References["functionality"] = [new FcsReference(function, 0, 0, 0)];
        record.Ints["max operators"] = 2;
        record.References["construction"] = [new FcsReference("40-base", 4, 0, 0)];
        return record;
    }

    [Fact]
    public void The_desk_copies_a_table_without_its_function_in_the_mods_category()
    {
        var records = DeskRecords.Build(Game()).ToList();

        var desk = records.Single(r => r.StringId == DeskRecords.Desk);
        Assert.Equal((4900, "Overseer Desk", FcsRecordType.Building), (desk.Id, desk.Name, desk.RecordType));
        Assert.False(desk.References.ContainsKey("functionality"));
        Assert.Equal((Slavery.SlaveGear.BuildCategory, 0, DeskRecords.Materials), (desk.Strings["building category"], desk.Ints["max operators"], desk.Ints["build materials"]));
        Assert.Equal(DeskRecords.Materials, desk.References["construction"][0].Value0);
        Assert.DoesNotContain(records, r => r.RecordType == FcsRecordType.Research);
    }

    [Fact]
    public void Two_use_nodes_behind_the_desk_point_at_it_so_the_ghost_shows_where_the_overseer_stands()
    {
        var desk = DeskRecords.Build(Game()).Single(r => r.StringId == DeskRecords.Desk);

        var nodes = desk.Instances.Where(i => i.Target == DeskRecords.UseNode).ToList();
        Assert.Equal([new Vector3(-3, 0, -DeskSpot.Behind), new Vector3(3, 0, -DeskSpot.Behind)], nodes.Select(n => n.Position));
        Assert.All(nodes, n => AssertNear(Vector3.UnitZ, Vector3.Transform(-Vector3.UnitX, n.Rotation)));
    }

    [Fact]
    public void The_looks_own_use_nodes_give_way_and_a_scaled_look_keeps_the_spot_in_place()
    {
        var look = Rec(DeskRecords.DeskLook, FcsRecordType.Building, "Overseer Desk model");
        look.Floats["scale"] = 2;
        look.Instances.Add(new FcsInstance { Id = "front", Target = DeskRecords.UseNode, Position = new Vector3(0, 0, 10) });
        var file = new FcsFile();
        file.Records.Add(look);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");

        var desk = DeskRecords.Build(db).Single(r => r.StringId == DeskRecords.Desk);

        var nodes = desk.Instances.Where(i => i.Target == DeskRecords.UseNode).ToList();
        Assert.Equal(2, nodes.Count);
        Assert.All(nodes, n => Assert.Equal(-DeskSpot.Behind / 2, n.Position.Z, 3));
    }

    [Fact]
    public void The_desk_takes_the_imported_model_when_there_is_one()
    {
        Assert.Equal(DeskRecords.DeskLook, DeskRecords.Look(Game(look: true))!.StringId);
        Assert.Equal(Table, DeskRecords.Look(Game())!.StringId);
        Assert.Null(DeskRecords.Look(Game(table: false)));
    }

    [Fact]
    public void Every_race_weighs_the_duty_goal_even_with_no_desk()
    {
        var records = DeskRecords.Build(Game(table: false)).ToList();

        Assert.DoesNotContain(records, r => r.StringId == DeskRecords.Desk);
        var goal = records.Single(r => r.StringId == DeskRecords.DutyGoal);
        Assert.Equal((FcsRecordType.AiTask, DeskRecords.DutyType, 3, 1), (goal.RecordType, goal.Ints["enum"], goal.Ints["classification"], goal.Ints["targeting"]));
        var race = records.Single(r => r.StringId == Race);
        Assert.True(race.IsModified);
        Assert.Equal(DeskRecords.DutyGoal, race.References["AI Goals"].Single().TargetStringId);
    }

    #endregion

    #region Training

    [Theory]
    [InlineData(StatsEnumerated.Labouring, true, 2)]
    [InlineData(StatsEnumerated.Cooking, true, 2)]
    [InlineData(StatsEnumerated.Farming, true, 2)]
    [InlineData(StatsEnumerated.Science, true, 2)]
    [InlineData(StatsEnumerated.Dexterity, true, 1)]
    [InlineData(StatsEnumerated.Labouring, false, 1)]
    public void A_slave_learns_its_trades_twice_as_fast(StatsEnumerated skill, bool slave, float times)
    {
        Assert.Equal(0.5f * times, CaptiveSystem.TradeGain(skill, 0.5f, slave));
    }

    #endregion

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void The_overseer_takes_out_only_a_body_the_cage_still_holds(bool held, bool dead, bool takesOut) =>
        Assert.Equal(takesOut, Corpses.TakesOut(held, dead));

    [Theory]
    [InlineData(true, false, 1.4f, false, true)]
    [InlineData(true, false, 1.5f, false, false)]
    [InlineData(true, false, 1.4f, true, false)]
    [InlineData(true, true, 1.4f, false, false)]
    [InlineData(false, false, 0.5f, false, false)]
    public void The_overseer_feeds_any_held_captive_below_150_hunger_but_a_pens_slave_on_its_ration(bool held, bool rationed, float hunger,
        bool carries, bool feeds) =>
        Assert.Equal(feeds, Captives.Feeds(held, rationed, hunger, carries));

    [Fact]
    public void The_base_is_the_band_of_the_players_town_and_never_less_than_the_desks_reach()
    {
        var town = (new System.Numerics.Vector3(0, 0, 0), 2000f);

        Assert.Equal(3000f, OverseerSystem.BaseReach(new System.Numerics.Vector3(500, 0, 0), [town]));
        Assert.Equal(3750f, OverseerSystem.BaseReach(new System.Numerics.Vector3(9000, 0, 0), [town]));
        Assert.Equal(OverseerSystem.DeskReach, OverseerSystem.BaseReach(new System.Numerics.Vector3(0, 0, 0), [(town.Item1, 100f)]));
    }

    [Fact]
    public void A_mine_out_on_its_deposit_but_in_the_base_is_a_workplace_nearest_first()
    {
        var desk = new Vector3(0, 0, 0);
        (string, Vector3)[] sites = [("stone mine", new Vector3(2400, 0, 0)), ("bench", new Vector3(0, 0, 300)), ("copper mine", new Vector3(0, 0, -1800)),
            ("far", new Vector3(5000, 0, 0))];
        float reach = OverseerSystem.BaseReach(desk, [(desk, 2500f)]);

        Assert.Equal(["bench", "copper mine", "stone mine"], Workplaces.Within(sites, desk, reach));
        Assert.Equal(["bench"], Workplaces.Within(sites, desk, OverseerSystem.DeskReach));
    }

    [Theory]
    [InlineData(true, true, true, false, true)]
    [InlineData(true, true, true, true, false)]
    [InlineData(false, true, true, false, false)]
    [InlineData(true, false, true, false, false)]
    [InlineData(true, true, false, false, false)]
    public void A_pen_keeps_its_cage_while_its_living_slave_is_out(bool assigned, bool alive, bool playersSlave, bool inItsCage, bool keeps) =>
        Assert.Equal(keeps, Reservations.Keeps(assigned, alive, playersSlave, inItsCage));
}
