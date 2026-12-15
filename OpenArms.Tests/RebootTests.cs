using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Population;
using OpenArms.Reboot;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The robot reboot: the puzzle's rounds, the panel's lines and outcome, the rest after a wrong code, and the robot's roots.
/// </summary>
public sealed class RebootTests
{
    #region Puzzle

    /// <summary>
    /// Enters the round shown now, right.
    /// </summary>
    static PressResult EnterRound(RebootPuzzle puzzle)
    {
        var result = PressResult.Next;
        foreach (int symbol in puzzle.Round.ToList()) result = puzzle.Press(symbol);
        return result;
    }

    [Fact]
    public void Each_round_shows_one_symbol_more_until_the_whole_code_is_in()
    {
        var puzzle = new RebootPuzzle(seed: 7, length: 5);

        Assert.Equal(3, puzzle.Round.Count);
        Assert.Equal(PressResult.RoundDone, EnterRound(puzzle));
        Assert.Equal(4, puzzle.Round.Count);
        Assert.Equal(PressResult.RoundDone, EnterRound(puzzle));
        Assert.Equal(5, puzzle.Round.Count);
        Assert.Equal(PressResult.Solved, EnterRound(puzzle));
        Assert.True(puzzle.Over);
    }

    [Fact]
    public void A_round_starts_with_the_last_rounds_symbols()
    {
        var puzzle = new RebootPuzzle(seed: 3, length: 6);
        var first = puzzle.Round.ToList();
        EnterRound(puzzle);

        Assert.Equal(first, puzzle.Round.Take(3));
    }

    [Fact]
    public void One_wrong_press_ends_the_attempt()
    {
        var puzzle = new RebootPuzzle(seed: 11, length: 6);
        int wrong = (puzzle.Round[0] + 1) % RebootPuzzle.Symbols.Length;

        Assert.Equal(PressResult.Wrong, puzzle.Press(wrong));
        Assert.True(puzzle.Over);
        Assert.Equal(PressResult.Wrong, puzzle.Press(puzzle.Round[0]));
    }

    [Fact]
    public void Codes_differ_between_attempts_and_a_short_length_still_shows_three()
    {
        var codes = Enumerable.Range(0, 20).Select(seed => string.Join(",", new RebootPuzzle(seed, 8).Round)).Distinct();

        Assert.True(codes.Count() > 10);
        Assert.Equal(3, new RebootPuzzle(1, length: 1).Length);
    }

    #endregion

    #region Panel

    /// <summary>
    /// A robot the player talks with, whose talk opens straight on the panel line, with the mod's dialogue codes and code token.
    /// </summary>
    sealed class Robot : IDisposable
    {
        public World World { get; }
        public DialogueSystem Dialogue { get; }
        public RebootAttempts Attempts { get; } = new(OpenArmsMod.Id, () => 4);
        public CharacterId Player { get; }
        public CharacterId Bot { get; }
        readonly object _host = new();

        public Robot()
        {
            var records = PrisonerDialogue.Build();
            string panel = PanelLine(records);
            records.Add(Rec("204-gamedata.base", FcsRecordType.Faction, r => r.Name = "Nameless"));
            records.Add(Rec("robots-f", FcsRecordType.Faction, r => r.Name = "The Scorched Ones"));
            records.Add(Rec("robot-c", FcsRecordType.Character, r => { r.Name = "Boss Baj"; r.References["dialogue"] = [new("panel-d", 0, 0, 0)]; }));
            records.Add(Rec("panel-d", FcsRecordType.Dialogue, r => r.References["lines"] = [new(panel, 0, 0, 0)]));
            var file = new FcsFile();
            file.Records.AddRange(records);
            var db = new GameDatabase();
            db.Apply(file, PrisonerDialogue.FileName);
            var data = PopulationData.Create(db, []);

            var extensions = new SimulationExtensions();
            foreach (var (code, effect) in Attempts.Effects()) extensions.DialogueEffects[code] = effect;
            foreach (var (code, condition) in Attempts.Conditions()) extensions.DialogueConditions[code] = condition;
            Dialogue = new DialogueSystem(data) { Extensions = extensions };
            var ground = new OpenGroundWalkability((_, _) => 150);
            World = new World(new WorldSettings { Seed = 5, PublishSnapshots = false }, ground,
                [new MovementSystem(new PathService(ground, true)), Dialogue]);
            World.Player.Faction = data.PlayerFaction;
            Player = Spawn("Boss Scurl", 0, data.PlayerFaction, true, "");
            Bot = Spawn("Boss Baj", 20, data.FactionIndex("robots-f"), false, "robot-c");
            DialogueTokens.Add(_host, OpenArmsMod.Id, c => Attempts.Token(c.Token, c.Dialogue.Speaker.Character));
        }

        public void Dispose()
        {
            DialogueTokens.Remove(_host);
            World.Dispose();
        }

        CharacterId Spawn(string name, float x, int faction, bool player, string record)
        {
            var squad = new Squad { Id = World.Squads.NextId(), TemplateId = "t", Faction = faction, HomeCentre = new(x, 0), HomeRadius = 10 };
            World.Squads.Add(squad);
            var cold = new CharacterCold
            {
                Name = name, Faction = faction, IsPlayer = player, RecordId = record, Inventory = new Inventory(), SquadId = squad.Id,
            };
            var hot = new CharacterHot { Position = new(x, 150, 0), Health = 100, MaxSpeed = 60, WalkSpeed = 15, Task = (byte)CharacterTask.Idle };
            var id = World.Characters.Spawn(hot, cold, 0);
            squad.Members.Add(id);
            squad.Leader = id;
            return id;
        }

        /// <summary>
        /// The player starts talking with the robot.
        /// </summary>
        public void Talk()
        {
            World.Commands.Enqueue(new TalkOrder(Player, Bot) { Tick = World.Tick });
            World.RunTicks(2);
        }

        /// <summary>
        /// The player picks the choice that says <paramref name="text"/>.
        /// </summary>
        public void Choose(string text)
        {
            int index = Conversation!.Choices.ToList().IndexOf(text);
            Assert.True(index >= 0, $"no choice \"{text}\" in {string.Join(" | ", Conversation.Choices)}");
            World.Commands.Enqueue(new DialogueChoice(index) { Tick = World.Tick });
            World.RunTicks(1);
        }

        /// <summary>
        /// Presses a symbol on the panel.
        /// </summary>
        public void Press(int symbol) => Choose(Lines.PressSymbol(RebootPuzzle.Symbols[symbol]));

        public ConversationView? Conversation => Dialogue.PublishConversation();

        public string? Bubble => Dialogue.PublishSpeech().FirstOrDefault(b => b.Speaker == Bot)?.Text;

        /// <summary>
        /// The round the robot shows now, read back from the code token.
        /// </summary>
        public int[] Round()
        {
            string code = Attempts.Token(RebootAttempts.CodeToken, World.LastingIds.GetOrGive(Bot).Value)!;
            return [.. code.Split(", ").Select(s => Array.IndexOf(RebootPuzzle.Symbols, s.ToLowerInvariant()))];
        }
    }

    /// <summary>
    /// The first line of the robot panel's root.
    /// </summary>
    static string PanelLine(List<FcsRecord> records)
    {
        var root = records.First(r => r.Name == "Open Arms: robot panel");
        return root.References["lines"][0].TargetStringId;
    }

    static FcsRecord Rec(string id, FcsRecordType type, Action<FcsRecord> fill)
    {
        var record = new FcsRecord { StringId = id, RecordType = type };
        fill(record);
        return record;
    }

    /// <summary>
    /// The lines as the robot says them with <paramref name="round"/> as its code.
    /// </summary>
    static string[] Said(string[] lines, int[] round) =>
        [.. lines.Select(l => l.Replace($"/{RebootAttempts.CodeToken}/", RebootAttempts.Spoken(round), StringComparison.Ordinal))];

    static string[] Symbols => [.. RebootPuzzle.Symbols.Select(Lines.PressSymbol)];

    [Fact]
    public void Opening_the_panel_has_the_robot_say_its_code_and_offers_the_four_symbols()
    {
        using var robot = new Robot();
        robot.Talk();

        Assert.Contains(robot.Conversation!.Text, Lines.RebootPanel);
        Assert.Equal([.. Lines.RebootOpen, .. Lines.RebootLeave], robot.Conversation.Choices);

        robot.Choose(Lines.RebootOpen[0]);
        var round = robot.Round();

        Assert.Equal(RebootPuzzle.FirstRound, round.Length);
        Assert.Contains(robot.Conversation!.Text, Said(Lines.RebootSequence, round));
        Assert.Equal([.. Symbols, .. Lines.RebootLeave], robot.Conversation.Choices);
    }

    [Fact]
    public void Each_right_press_is_answered_and_the_whole_code_wakes_the_robot()
    {
        using var robot = new Robot();
        robot.Talk();
        robot.Choose(Lines.RebootOpen[0]);

        var round = robot.Round();
        robot.Press(round[0]);
        Assert.Contains(robot.Conversation!.Text, Lines.RebootAccepted);
        Assert.Equal([.. Symbols, .. Lines.RebootLeave], robot.Conversation.Choices);

        foreach (int symbol in round.Skip(1)) robot.Press(symbol);
        var longer = robot.Round();
        Assert.Equal(4, longer.Length);
        Assert.Equal(round, longer[..3]);
        Assert.Contains(robot.Conversation!.Text, Said(Lines.RebootNextRound, longer));

        foreach (int symbol in longer) robot.Press(symbol);

        Assert.Null(robot.Conversation);
        Assert.Contains(robot.Bubble, Lines.RebootComplete);
        Assert.True(RebootTags.IsAwake(robot.World, OpenArmsMod.Id, robot.Bot));
    }

    [Fact]
    public void A_wrong_press_barks_the_incorrect_entry_and_rests_the_panel()
    {
        using var robot = new Robot();
        robot.Talk();
        robot.Choose(Lines.RebootOpen[0]);
        var round = robot.Round();

        robot.Press(round[0]);
        robot.Press((round[1] + 1) % RebootPuzzle.Symbols.Length);

        Assert.Null(robot.Conversation);
        Assert.Contains(robot.Bubble, Lines.RebootWrong);
        Assert.True(RebootTags.IsResting(robot.World, OpenArmsMod.Id, robot.Bot));
        Assert.False(RebootTags.IsAwake(robot.World, OpenArmsMod.Id, robot.Bot));
    }

    [Fact]
    public void Leaving_the_panel_ends_the_talk_without_an_outcome()
    {
        using var robot = new Robot();
        robot.Talk();
        robot.Choose(Lines.RebootOpen[0]);

        robot.Choose(Lines.RebootLeave[0]);

        Assert.Null(robot.Conversation);
        Assert.False(RebootTags.IsResting(robot.World, OpenArmsMod.Id, robot.Bot));
        Assert.False(RebootTags.IsAwake(robot.World, OpenArmsMod.Id, robot.Bot));
    }

    [Fact]
    public void A_press_with_no_attempt_open_counts_as_wrong()
    {
        var attempts = new RebootAttempts(OpenArmsMod.Id, () => 6);
        using var world = new World(new WorldSettings { Seed = 5, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var bot = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Boss Baj" }, 0);

        attempts.Enter(world, bot, 0);

        Assert.Equal(PressResult.Wrong, attempts.LastOf(bot));
    }

    #endregion

    #region Rest

    [Theory]
    [InlineData(12.5)]
    [InlineData(100000.25)]
    public void A_rest_tag_reads_back_its_end(double hours)
    {
        Assert.Equal(hours, RebootTags.RestEnds(RebootTags.Resting(hours)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RebootTags.AwakeTag)]
    [InlineData("resting until soon")]
    public void Any_other_tag_is_no_rest(string? tag)
    {
        Assert.Equal(double.NegativeInfinity, RebootTags.RestEnds(tag));
    }

    #endregion

    #region Coma

    /// <summary>
    /// A world with one caged robot that has a body, and the reboot system.
    /// </summary>
    static (World World, CharacterId Robot, MedicalState Medical) Caged()
    {
        var world = new World(new WorldSettings { Seed = 5, PublishSnapshots = false }, new OpenGroundWalkability((_, _) => 0));
        var medical = new MedicalState([]);
        var robot = world.Characters.Spawn(new CharacterHot { Health = 100 }, new CharacterCold { Name = "Boss Baj", Medical = medical }, 0);
        return (world, robot, medical);
    }

    [Fact]
    public void A_wrong_code_puts_the_robot_in_a_thirty_second_coma()
    {
        var (world, robot, medical) = Caged();
        using var _ = world;

        RebootTags.End(world, OpenArmsMod.Id, robot, woke: false);

        Assert.True(medical.Unconscious);
        Assert.Equal(30f, medical.KoTimer);
        Assert.True(RebootTags.IsResting(world, OpenArmsMod.Id, robot));
    }

    [Fact]
    public void The_right_code_wakes_the_robot_without_a_coma()
    {
        var (world, robot, medical) = Caged();
        using var _ = world;

        RebootTags.End(world, OpenArmsMod.Id, robot, woke: true);

        Assert.False(medical.Unconscious);
        Assert.True(RebootTags.IsAwake(world, OpenArmsMod.Id, robot));
    }

    [Fact]
    public void A_longer_knock_out_outlasts_the_coma()
    {
        var (world, robot, medical) = Caged();
        using var _ = world;
        medical.KnockOut(90);

        RebootTags.Coma(world, robot);

        Assert.Equal(90f, medical.KoTimer);
    }

    #endregion

    #region Roots

    [Fact]
    public void A_secured_robot_has_its_panel_its_rest_and_its_waking_and_only_the_waking_recruits()
    {
        var file = new Meitou.Data.Fcs.FcsFile();
        file.Records.AddRange(PrisonerDialogue.Build());
        var db = new GameDatabase();
        db.Apply(file, PrisonerDialogue.FileName);
        var roots = db.Find(PrisonerDialogue.Package)!.GetReferences("dialogs").Select(r => db.Find(r.TargetStringId)!)
            .Where(r => r.Name.StartsWith("Open Arms: robot")).ToDictionary(r => r.Name);
        List<(int, int)> Conditions(string name) =>
            [.. roots[name].GetReferences("conditions").Select(c => (db.Find(c.TargetStringId)!.GetInt("condition name"), c.Values.Value0))];
        (int, int)[] secured = [(PrisonerChecks.OpenArmsSpeaks, 1), (PrisonerDialogue.IsImprisoned, 1), (CaptiveChecks.Captive, 1),
            (PrisonerChecks.Secured, 1), (PrisonerChecks.Armed, 0), (PrisonerChecks.CategoryIs, (int)Category.Robot)];

        Assert.Equal([.. secured, (PrisonerChecks.Rebooted, 0), (PrisonerChecks.PanelResting, 0)], Conditions("Open Arms: robot panel"));
        Assert.Equal([.. secured, (PrisonerChecks.Rebooted, 0), (PrisonerChecks.PanelResting, 1)], Conditions("Open Arms: robot panel resting"));
        Assert.Equal([.. secured, (PrisonerChecks.Rebooted, 1)], Conditions("Open Arms: robot awake"));
        Assert.Equal(Lines.RebootPanel, Texts(db, roots["Open Arms: robot panel"]));
        Assert.Contains(Descendants(db, roots["Open Arms: robot awake"]), Recruits);
        Assert.DoesNotContain(Descendants(db, roots["Open Arms: robot panel"]), Recruits);
        bool Recruits(GameRecord line) =>
            line.GetReferences("effects").Any(e => db.Find(e.TargetStringId)!.GetInt("action name") == PrisonerDialogue.JoinSquadWithEdit);
    }

    /// <summary>
    /// The texts of a root's first line.
    /// </summary>
    static string[] Texts(GameDatabase db, GameRecord root)
    {
        var line = db.Find(root.GetReferences("lines")[0].TargetStringId)!;
        return [.. line.Strings.Where(s => s.Key.StartsWith("text")).OrderBy(s => s.Key).Select(s => s.Value)];
    }

    /// <summary>
    /// Every line below a node.
    /// </summary>
    static IEnumerable<GameRecord> Descendants(GameDatabase db, GameRecord node, HashSet<string>? seen = null)
    {
        seen ??= [];
        foreach (var child in node.GetReferences("lines").Select(l => db.Find(l.TargetStringId)!))
        {
            if (!seen.Add(child.StringId)) continue;

            yield return child;
            foreach (var below in Descendants(db, child, seen)) yield return below;
        }
    }

    #endregion
}
