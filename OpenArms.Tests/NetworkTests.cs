using System.Reflection;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Construction;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Production;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Network;
using OpenArms.Overseeing;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// Open Arms in a shared game (docs/open-arms.md "Multiplayer"): its commands and its view cross between machines, and a server takes a joined
/// player's command only for that player's own faction.
/// </summary>
public sealed class NetworkTests
{
    /// <summary>
    /// The host's faction and a clan's.
    /// </summary>
    const int Host = 2, Clan = 5;

    static readonly CharacterId A = new(3, 1), B = new(7, 2);

    /// <summary>
    /// One command of every type the interface sends.
    /// </summary>
    static IReadOnlyList<SimCommand> Samples() =>
    [
        new AddPenCommand("desk", "cage") { Tick = 9 },
        new RemovePenCommand("desk", "cage") { Tick = 9 },
        new RenamePenCommand("desk", "cage", "Hold Ä") { Tick = 9 },
        new SetHoursCommand("desk", "cage", 6, 18) { Tick = 9 },
        new SetWorkCommand("desk", "cage", "bench") { Tick = 9 },
        new SetWorkCommand("desk", "cage", null) { Tick = 9 },
        new SetAutoWorkCommand("desk", "cage", ["well", "bench"], true) { Tick = 9 },
        new SlaveWorkCommand("bench", false) { Tick = 9 },
        new AssignOverseerCommand("desk", OverseerJob.Type) { Tick = 9 },
        new SetRationCommand("desk", "cage", Ration.Meals) { Tick = 9 },
        new SetFollowsCommand("desk", "cage", true) { Tick = 9 },
        new SetCaravanCommand("desk", "cage", CaravanKind.MineIron) { Tick = 9 },
        new SetTownCommand("desk", Mission.Rent, "town@4") { Tick = 9 },
        new SetTownCommand("desk", Mission.Market, null) { Tick = 9 },
        new SetIronsCommand("desk", "cage", true) { Tick = 9 },
        new PoleCommand("pole") { Tick = 9 },
        new UnpoleCommand("pole") { Tick = 9 },
        new AssignSlavesCommand("bench", A) { Tick = 9 },
        new StartTripCommand(A) { Tick = 9 },
        new AskGuardCommand(A, B, 2) { Tick = 9 },
        new BribeCommand(A, B, (Unlock)1) { Tick = 9 },
        new AskMasterCommand(A, B) { Tick = 9 },
        new ThankMasterCommand(A, B) { Tick = 9 },
        new ScroungeCommand(A, "crate") { Tick = 9 },
        new TalkSlaveCommand(A, B) { Tick = 9 },
        new WhisperCommand(A, B) { Tick = 9 },
        new SetHourCommand(A, B, 3) { Tick = 9 },
        new TakeRunawayCommand(A, B) { Tick = 9 },
        new CaptureCommand([A, B], B, true, "cage") { Tick = 9 },
        new CaptureCommand([A], B, false) { Tick = 9 },
        new TakeOutCommand([A], B, null) { Tick = 9 },
        new ReturnToCageCommand([A, B], B) { Tick = 9 },
        new ReturnToCageCommand([A], B, true) { Tick = 9 },
        new TakeOfferedJobCommand(OverseerJob.Type, "desk") { Tick = 9 },
    ];

    [Fact]
    public void Every_command_of_the_mod_is_registered_once_by_a_valid_name()
    {
        var types = Registered();
        var commands = typeof(OpenArmsMod).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SimCommand)) && !t.IsAbstract).ToHashSet();

        Assert.Equal(commands.OrderBy(t => t.Name), types.Select(t => t.Type).OrderBy(t => t.Name));
        Assert.Equal(types.Count, types.Select(t => t.Name).Distinct().Count());
        Assert.All(types, t => Assert.Matches("^[a-z][a-z-]{0,63}$", t.Name));
        Assert.All(types, t => Assert.NotNull(t.Allow));
        Assert.Equal(commands, Samples().Select(c => c.GetType()).ToHashSet());
    }

    [Fact]
    public void Every_command_comes_back_as_it_was_written()
    {
        var types = Registered().ToDictionary(t => t.Type);
        foreach (var command in Samples())
        {
            var type = types[command.GetType()];
            byte[] bytes = Bytes(type, command);
            var read = type.Read(new BinaryReader(new MemoryStream(bytes)), 41);

            Assert.IsType(command.GetType(), read);
            Assert.Equal(41, read.Tick);
            Assert.Equal(bytes, Bytes(type, read));
        }
    }

    [Fact]
    public void A_capture_keeps_its_characters_target_shift_and_site()
    {
        var type = Registered().Single(t => t.Type == typeof(CaptureCommand));
        var read = (CaptureCommand)type.Read(new BinaryReader(new MemoryStream(Bytes(type, Samples().OfType<CaptureCommand>().First()))), 1);

        Assert.Equal([A, B], read.Characters);
        Assert.Equal(B, read.Target);
        Assert.True(read.Shift);
        Assert.Equal("cage", read.Site);
    }

    [Fact]
    public void A_joined_player_changes_only_their_own_desks_and_poles()
    {
        using var world = World(out int seat);
        world.Buildings.Add(new BuildSite { Id = "ours", Record = "desk", Owner = Clan, Complete = true, Materials = [] });
        world.Buildings.Add(new BuildSite { Id = "hosts", Record = "desk", Owner = Host, Complete = true, Materials = [] });
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new AddPenCommand("ours", "cage") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new AddPenCommand("hosts", "cage") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new RenamePenCommand("gone", "cage", "x") { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new PoleCommand("ours") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new UnpoleCommand("hosts") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new AddPenCommand("ours", "cage") { Tick = 1, Seat = 9 }));
    }

    [Fact]
    public void A_joined_players_desk_menu_job_goes_to_their_selection_on_their_own_desk()
    {
        using var world = World(out int seat);
        world.Buildings.Add(new BuildSite { Id = "ours", Record = DeskRecords.Desk, Owner = Clan, Complete = true, Materials = [] });
        world.Buildings.Add(new BuildSite { Id = "hosts", Record = DeskRecords.Desk, Owner = Host, Complete = true, Materials = [] });
        var ours = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Ours", Faction = Clan, IsPlayer = true }, 0);
        var hosts = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Host's", Faction = Host, IsPlayer = true }, 0);
        world.Players.Seat(seat)!.Selection.AddRange([ours, hosts]);
        var types = Registered().ToDictionary(t => t.Type);
        ModJobOffer[] offers = [OverseerJob.Offer()];

        var onHosts = new TakeOfferedJobCommand(OverseerJob.Type, "hosts") { Tick = 1, Seat = seat };
        Assert.False(Allows(world, types, onHosts));
        OfferedJobs.Apply(world, onHosts, offers);
        Assert.Empty(Jobs(world, ours));

        var onOurs = new TakeOfferedJobCommand(OverseerJob.Type, "ours") { Tick = 1, Seat = seat };
        Assert.True(Allows(world, types, onOurs));
        OfferedJobs.Apply(world, onOurs, offers);
        Assert.Equal([(OverseerJob.Type, "ours")], Jobs(world, ours));
        Assert.Empty(Jobs(world, hosts));

        // A type the mod does not offer gives nothing.
        OfferedJobs.Apply(world, onOurs with { Type = GuardJob.Type }, offers);
        Assert.Equal([(OverseerJob.Type, "ours")], Jobs(world, ours));
    }

    [Fact]
    public void The_Assign_popup_gives_the_picked_overseer_job_to_the_first_selected_character_and_switches_or_takes_over_the_desk()
    {
        Assert.Equal([OverseerJob.Type, .. Missions.Jobs.Select(j => j.Type)], DeskWindow.AssignJobs.Select(j => j.Type));

        using var world = World(out int seat);
        world.Buildings.Add(new BuildSite { Id = "ours", Record = DeskRecords.Desk, Owner = Clan, Complete = true, Materials = [] });
        var first = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "First", Faction = Clan, IsPlayer = true }, 0);
        var second = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Second", Faction = Clan, IsPlayer = true }, 0);
        var selection = world.Players.Seat(seat)!.Selection;
        selection.AddRange([first, second]);
        var law = Missions.Jobs.Single(j => j.Mission == Mission.LawEnforcement).Type;

        // A job that is no overseer job gives nothing.
        OverseerJob.Assign(world, "ours", selection, GuardJob.Type);
        Assert.Empty(Jobs(world, first));

        OverseerJob.Assign(world, "ours", selection, law);
        Assert.Equal([(law, "ours")], Jobs(world, first));
        Assert.Empty(Jobs(world, second));

        // Picking another job for the overseer switches its mission.
        var copper = Missions.Jobs.Single(j => j.Mission == Mission.MineCopper).Type;
        OverseerJob.Assign(world, "ours", [first], copper);
        Assert.Equal([(copper, "ours")], Jobs(world, first));

        // Another character picked takes the desk over: one overseer per desk.
        OverseerJob.Assign(world, "ours", [second], OverseerJob.Type);
        Assert.Empty(Jobs(world, first));
        Assert.Equal([(OverseerJob.Type, "ours")], Jobs(world, second));
    }

    [Fact]
    public void The_desk_menu_rows_of_the_mod_send_its_command_and_others_stay_the_games()
    {
        var sent = new List<SimCommand>();
        OfferedJobs.Remember([OverseerJob.Offer()], sent.Add, () => 4);
        bool gameGave = false;
        var rows = new List<(string Caption, Action Give)> { (OverseerJob.Offer().Caption, () => gameGave = true), ("Another mod's job", () => gameGave = true) };

        OfferedJobs.Reroute(rows, "desk");
        rows[0].Give();

        Assert.False(gameGave);
        var command = Assert.IsType<TakeOfferedJobCommand>(Assert.Single(sent));
        Assert.Equal((OverseerJob.Type, "desk"), (command.Type, command.Site));

        rows[1].Give();
        Assert.True(gameGave);
    }

    [Fact]
    public void The_menu_rows_the_patch_targets_are_in_the_engine()
    {
        var target = OfferedJobs.MenuTarget();
        Assert.NotNull(target);

        // RyuJIT never inlines a method of more than 100 bytes of IL, so its callers always reach the postfix.
        Assert.True(target!.GetMethodBody()!.GetILAsByteArray()!.Length > 100);
    }

    static List<(TaskType, string?)> Jobs(World world, CharacterId who) =>
        world.Characters.Cold(who.Slot)!.Jobs.Select(j => (j.Type, j.Site)).ToList();

    [Fact]
    public void A_joined_player_orders_only_their_own_characters()
    {
        using var world = World(out int seat);
        var ours = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Ours", Faction = Clan, IsPlayer = true }, 0);
        var hosts = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Host's", Faction = Host, IsPlayer = true }, 0);
        var types = Registered().ToDictionary(t => t.Type);

        Assert.True(Allows(world, types, new CaptureCommand([ours], hosts, false) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new CaptureCommand([ours, hosts], ours, false) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new TakeOutCommand([], ours, null) { Tick = 1, Seat = seat }));
        Assert.True(Allows(world, types, new BribeCommand(ours, hosts, (Unlock)1) { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new ScroungeCommand(hosts, "crate") { Tick = 1, Seat = seat }));
        Assert.False(Allows(world, types, new StartTripCommand(hosts) { Tick = 1, Seat = seat }));
    }

    [Fact]
    public void The_view_comes_back_as_it_was_written()
    {
        var view = Sample();
        var codec = new OpenArmsViewCodec();
        byte[] bytes = Bytes(codec, view);
        var read = new OpenArmsViewCodec().Read(new BinaryReader(new MemoryStream(bytes)));

        Assert.Equal(bytes, Bytes(new OpenArmsViewCodec(), read));
        Assert.Equal(view.Readings[A], read.Readings[A]);
        Assert.Contains(B, read.Slaves);
        Assert.Equal(Clan, read.Captivity.Captives[A].Owner);
        Assert.Equal(["cage"], read.Capture.Occupied);
        Assert.Equal("Taban", read.Desks["desk"].Overseer);
        Assert.Equal(0.5f, read.Desks["desk"].Pens[0].Hunger);
        Assert.Equal(12f, read.Desks["desk"].Pens[0].Skills![StatsEnumerated.Strength]);
        Assert.Equal("bench", read.Desks["desk"].Pens[0].Primary?.Id);
        Assert.Equal(["well"], read.Desks["desk"].Pens[0].Auto!.Select(c => c.Id));
        Assert.True(read.Desks["desk"].Pens[0].BySkill);
        Assert.Equal(CaravanKind.Sell, read.Desks["desk"].Pens[0].Caravan);
        Assert.Equal(("t@1", Mission.Rent), (read.Desks["desk"].Destinations[0].Picked, read.Desks["desk"].Today));
        Assert.Equal([Mission.Market, Mission.Rent], read.Desks["desk"].Rotation);
        Assert.Equal((75, 62.5), (read.Desks["desk"].Pens[0].Quality, read.Desks["desk"].Pens[0].PassChance));
        Assert.Equal("Lent", read.Errands.Loans[B]);
        Assert.Equal(new PoleOffer(true, false), read.Poles["pole"]);
        Assert.Equal(view.Assigned["cage"], read.Assigned["cage"]);
    }

    [Fact]
    public void A_view_written_again_unchanged_gives_the_same_bytes()
    {
        var view = Sample();
        var codec = new OpenArmsViewCodec();

        Assert.Equal(Bytes(codec, view), Bytes(codec, view));
        Assert.Equal(Bytes(codec, view), Bytes(new OpenArmsViewCodec(), view with { }));
    }

    [Fact]
    public void The_source_keeps_its_view_while_nothing_changes()
    {
        var source = new ViewSource(() => null, () => null, () => null, () => null);
        using var world = World(out _);

        var first = source.Publish(world);
        Assert.Same(first, source.Publish(world));
        Assert.IsType<OpenArmsView>(first);
    }

    [Fact]
    public void The_feed_reads_the_view_of_the_snapshot_shown()
    {
        var feed = new ViewFeed();
        var view = Sample();

        feed.Take(new WorldSnapshot(1, []) { Extras = [new object(), view] });
        Assert.Same(view, feed.Current);
        feed.Take(null);
        Assert.Same(OpenArmsView.Empty, feed.Current);
    }

    static OpenArmsView Sample()
    {
        var pen = new PenView("cage", "Hold", "", "Cage", 3, true, LockResult.Botched, "Rook", "Caged", (10, 20), null, (5, 6),
            new Choice("bench", "Bench", StatsEnumerated.Strength), 6, 18, Ration.Meals, 0.5f, true,
            new Dictionary<StatsEnumerated, float> { [StatsEnumerated.Strength] = 12 }, true, true, 75, 62.5, [new Choice("well", "Well")], true);
        var desk = new DeskView("desk", "Desk", "Taban", [pen with { Caravan = CaravanKind.Sell, Bounties = [new("Holy Nation", 5000), new("United Cities", 1200)], Strength = new(433.5, 23.25) },
            pen with { Strength = new(120, null) }], [new CageChoice("cage", "Cage", "Rook", "Desk", true)],
            [new Choice("bench", "Bench")], "No slaver")
        {
            Destinations = [new Destination(Mission.Market, [new Choice("t@1", "Town (1.0 km)")], "t@1")],
            Rotation = [Mission.Market, Mission.Rent],
            Today = Mission.Rent,
            Fighters = new Strength.FactionNumbers(1136, 4210, 800, 6300, 9),
        };
        var captive = new CaptiveView { Player = A, Owner = Clan, Standing = 3, Stage = (Stage)1, Master = B, Guards = new HashSet<CharacterId> { B },
            Unasked = new Dictionary<CharacterId, int[]> { [B] = [1, 2] } };
        return new OpenArmsView
        {
            Readings = new Dictionary<CharacterId, CaptiveReading>
            {
                [A] = new(30, 70, 12.5),
                [B] = new(null, 85, null, new Warden.WardenReading(80, 0, "Dust Bandits", 240.5, 1000, true)),
            },
            Slaves = new HashSet<CharacterId> { B },
            Captivity = new CaptivityView(new Dictionary<CharacterId, CaptiveView> { [A] = captive }, new Dictionary<CharacterId, CharacterId> { [B] = A }),
            Capture = new CaptureView(new HashSet<CharacterId> { A }, new HashSet<CharacterId>()) { Caged = new HashSet<CharacterId> { B },
                Occupied = new HashSet<string> { "cage" } },
            Desks = new Dictionary<string, DeskView> { ["desk"] = desk },
            Assigned = new Dictionary<string, CageAssignment> { ["cage"] = new("Desk", "Taban", "Rook", null) },
            CaravanLeaders = new HashSet<CharacterId> { A },
            Poles = new Dictionary<string, PoleOffer> { ["pole"] = new(true, false) },
            Errands = new CaravanErrands(new Dictionary<CharacterId, CaravanTrip> { [A] = new((Mission)1, (TripLeg)0, "Squin", null, true) },
                new Dictionary<ulong, CaravanTrip>(), new Dictionary<CharacterId, string> { [B] = "Lent" }),
        };
    }

    static byte[] Bytes(ModCommandType type, SimCommand command)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) type.Write(writer, command);
        return buffer.ToArray();
    }

    static byte[] Bytes(OpenArmsViewCodec codec, OpenArmsView view)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer)) codec.Write(writer, view);
        return buffer.ToArray();
    }

    static bool Allows(World world, Dictionary<Type, ModCommandType> types, SimCommand command) => types[command.GetType()].Allow!(world, command);

    /// <summary>
    /// The mod's command types as the game would hold them.
    /// </summary>
    static List<ModCommandType> Registered()
    {
        var sink = new ListSink();
        Commands.Register(sink);
        return sink.Types;
    }

    sealed class ListSink : ICommandSink
    {
        public List<ModCommandType> Types { get; } = [];

        public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
            Types.Add(ModCommandType.Of(OpenArmsMod.Id, name, codec, allow));
    }

    /// <summary>
    /// A world the host plays at <see cref="Host"/>, with a clan at <see cref="Clan"/> and a seat of the clan's (the roster's clans and seats are
    /// added by the server only, so the test reaches its internal members).
    /// </summary>
    static World World(out int seat)
    {
        var world = new World(new WorldSettings { Seed = 3, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        world.Player.Faction = Host;
        var roster = typeof(PlayerRoster);
        var add = roster.GetMethod("AddFaction", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(int)])
            ?? throw new InvalidOperationException("PlayerRoster.AddFaction(int) is gone: update the test's clan setup.");
        var clan = (PlayerFaction)add.Invoke(world.Players, [Clan])!;
        var addSeat = roster.GetMethod("AddSeat", BindingFlags.Instance | BindingFlags.NonPublic, [typeof(PlayerFaction)])
            ?? throw new InvalidOperationException("PlayerRoster.AddSeat(PlayerFaction) is gone: update the test's seat setup.");
        seat = ((PlayerSeat)addSeat.Invoke(world.Players, [clan])!).Id;
        return world;
    }
}
