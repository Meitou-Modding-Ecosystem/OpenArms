using Meitou.Data;
using Meitou.Game.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Movement;
using OpenArms.Reboot;
using OpenArms.Slavery;

namespace OpenArms.Tests;

/// <summary>
/// The robot reboot: the puzzle's rounds, the panel's replies and outcome, the rest after a wrong code, and the robot's roots.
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
    /// The robot the panel talks for.
    /// </summary>
    static readonly CharacterId Robot = new(5, 1);

    /// <summary>
    /// A conversation where the robot says <paramref name="line"/>, recording the commands the interface sends.
    /// </summary>
    static UiDialogueContext Talk(string line, List<SimCommand> sent)
    {
        var view = new ConversationView(Robot, new CharacterId(1, 1), Robot, "Robot", "Player", line, [], [], 0);
        return new UiDialogueContext(view, new WorldSnapshot(10, []), () => 10, sent.Add);
    }

    /// <summary>
    /// A panel with the default code length.
    /// </summary>
    static RebootPanel Panel() => new(OpenArmsMod.Id, new OpenArmsSettings());

    [Fact]
    public void The_panel_line_gets_four_symbols_and_shows_the_first_round()
    {
        var panel = Panel();
        var replies = panel.Replies(Talk(Lines.RebootPanel[0], [])).ToList();

        Assert.Equal(RebootPuzzle.Symbols.Select(Lines.PressSymbol), replies.Select(r => r.Text));
        var notice = Assert.Single(panel.Notices);
        Assert.Equal(Lines.PanelFlashes(panel.Attempt!.Round.Select(i => RebootPuzzle.Symbols[i])), notice);
    }

    [Fact]
    public void Any_other_line_gets_no_symbols()
    {
        Assert.Empty(Panel().Replies(Talk(Lines.RebootResting[0], [])));
    }

    [Fact]
    public void Entering_the_whole_code_wakes_the_robot_and_closes_the_conversation()
    {
        var panel = Panel();
        var sent = new List<SimCommand>();
        var replies = panel.Replies(Talk(Lines.RebootPanel[1], sent)).ToList();
        var puzzle = panel.Attempt!;

        while (!puzzle.Over)
        {
            foreach (int symbol in puzzle.Round.ToList()) replies[symbol].Press();
        }

        Assert.Equal(new RebootEnded(Robot, Woke: true) { Tick = 10 }, sent[0]);
        Assert.IsType<EndConversation>(sent[1]);
        Assert.Equal(Lines.RebootSolved, panel.Notices.Last());
        Assert.Equal(1 + (puzzle.Length - RebootPuzzle.FirstRound) + 1, panel.Notices.Count);
    }

    [Fact]
    public void A_wrong_symbol_rests_the_panel_and_closes_the_conversation()
    {
        var panel = Panel();
        var sent = new List<SimCommand>();
        var replies = panel.Replies(Talk(Lines.RebootPanel[0], sent)).ToList();

        replies[(panel.Attempt!.Round[0] + 1) % 4].Press();

        Assert.Equal(new RebootEnded(Robot, Woke: false) { Tick = 10 }, sent[0]);
        Assert.IsType<EndConversation>(sent[1]);
        Assert.Equal(Lines.RebootFailed, panel.Notices.Last());
        Assert.Null(panel.Attempt);
    }

    #endregion

    #region Rest

    [Theory]
    [InlineData(12.5)]
    [InlineData(100000.25)]
    public void A_rest_tag_reads_back_its_end(double hours)
    {
        Assert.Equal(hours, RebootSystem.RestEnds(RebootSystem.Resting(hours)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(RebootSystem.AwakeTag)]
    [InlineData("resting until soon")]
    public void Any_other_tag_is_no_rest(string? tag)
    {
        Assert.Equal(double.NegativeInfinity, RebootSystem.RestEnds(tag));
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

        new RebootSystem(OpenArmsMod.Id).Inputs(world, [new RebootEnded(robot, Woke: false) { Tick = world.Tick }]);

        Assert.True(medical.Unconscious);
        Assert.Equal(30f, medical.KoTimer);
        Assert.True(RebootSystem.IsResting(world, OpenArmsMod.Id, robot));
    }

    [Fact]
    public void The_right_code_wakes_the_robot_without_a_coma()
    {
        var (world, robot, medical) = Caged();
        using var _ = world;

        new RebootSystem(OpenArmsMod.Id).Inputs(world, [new RebootEnded(robot, Woke: true) { Tick = world.Tick }]);

        Assert.False(medical.Unconscious);
        Assert.True(RebootSystem.IsAwake(world, OpenArmsMod.Id, robot));
    }

    [Fact]
    public void A_longer_knock_out_outlasts_the_coma()
    {
        var (world, robot, medical) = Caged();
        using var _ = world;
        medical.KnockOut(90);

        RebootSystem.Coma(world, robot);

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
        Assert.Contains(Descendants(db, roots["Open Arms: robot awake"]), l => l.GetReferences("effects").Count == 1);
        Assert.DoesNotContain(Descendants(db, roots["Open Arms: robot panel"]), l => l.GetReferences("effects").Count > 0);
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
    static IEnumerable<GameRecord> Descendants(GameDatabase db, GameRecord node)
    {
        foreach (var child in node.GetReferences("lines").Select(l => db.Find(l.TargetStringId)!))
        {
            yield return child;
            foreach (var below in Descendants(db, child)) yield return below;
        }
    }

    #endregion
}
