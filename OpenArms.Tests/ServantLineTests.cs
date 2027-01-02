using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Captivity;
using OpenArms.Slavery;
using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// The named raid men's own lines (docs/open-arms.md "Raid leaders"): their sets, their own offers in the cage, who reacts to whom, and the book's
/// note of a beaten raid that the prisoners' chatter follows.
/// </summary>
public sealed class ServantLineTests
{
    #region Lines

    /// <summary>
    /// A voice's sets by name.
    /// </summary>
    static IEnumerable<(string Name, string[] Lines)> Sets(Voice v) =>
    [
        ("caged", v.Caged), ("accept", v.Accept), ("refuse", v.Refuse), ("slave", v.Slave), ("squad", v.Squad),
        ("other caged", v.OtherCaged), ("other dead", v.OtherDead), ("other joined", v.OtherJoined), ("combat", v.Combat), ("brethren", v.Brethren),
    ];

    [Fact]
    public void Moe_Larry_and_Curly_are_the_men_in_band_order_and_each_has_six_lines_of_every_state()
    {
        Assert.Equal(["Moe", "Larry", "Curly"], RaidLeaders.Men.Select(m => m.Name));
        Assert.All(RaidLeaders.Men, m => Assert.Same(RaidLeaders.DustKingsServants, m.Leader));
        Assert.All(RaidLeaders.Men, m => Assert.All(Sets(m.Voice), s => Assert.True(s.Lines.Length == 6, $"{m.Name} {s.Name}")));
    }

    [Fact]
    public void No_line_is_said_twice_and_only_reactions_name_another_man()
    {
        var all = RaidLeaders.Men.SelectMany(m => m.Voice.Lines()).Concat(RaidLeaders.DustKingsServants.Chatter).ToList();

        Assert.Equal(all.Count, all.Distinct(StringComparer.Ordinal).Count());
        Assert.All(RaidLeaders.Men, m => Assert.Contains(m.Voice.OtherCaged, l => l.Contains("{1}")));
        Assert.All(RaidLeaders.Men, m => Assert.All(m.Voice.Lines().Except([.. m.Voice.OtherCaged, .. m.Voice.OtherDead, .. m.Voice.OtherJoined]),
            l => Assert.DoesNotContain("{1}", l)));
        Assert.All(RaidLeaders.DustKingsServants.Chatter, l => Assert.DoesNotContain("{1}", l));
    }

    [Fact]
    public void The_nods_are_there_and_the_word_for_the_act_never_is()
    {
        var all = string.Join("\n", RaidLeaders.Men.SelectMany(m => m.Voice.Lines()).Concat(RaidLeaders.DustKingsServants.Chatter));

        Assert.Contains("Nyuk nyuk nyuk", all);
        Assert.Contains("Why I oughta", all);
        Assert.Contains("terrific headache", all);
        Assert.DoesNotContain("Stooge", all, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_mans_number_is_his_place_among_the_men_and_anyone_else_is_none()
    {
        for (int i = 0; i < RaidLeaders.Men.Length; i++) Assert.Equal(i + 1, RaidLeaders.ManNumber(RaidLeaders.Men[i].Id));

        Assert.Equal(0, RaidLeaders.ManNumber(RaidLeaders.DustBandit));
        Assert.Equal(0, RaidLeaders.ManNumber(null));
    }

    #endregion

    #region Offers

    /// <summary>
    /// Open Arms' records on their own.
    /// </summary>
    static (GameDatabase Db, List<FcsRecord> Records) Built()
    {
        var records = PrisonerDialogue.Build();
        var file = new FcsFile();
        file.Records.AddRange(records);
        var db = new GameDatabase();
        db.Apply(file, PrisonerDialogue.FileName);
        return (db, records);
    }

    /// <summary>
    /// The package's roots.
    /// </summary>
    static List<GameRecord> Roots(GameDatabase db) =>
        [.. db.Find(PrisonerDialogue.Package)!.GetReferences("dialogs").Select(r => db.Find(r.TargetStringId)!)];

    /// <summary>
    /// A node's conditions as (code, value).
    /// </summary>
    static List<(int, int)> Conditions(GameDatabase db, string id) =>
        [.. db.Find(id)!.GetReferences("conditions").Select(c => (db.Find(c.TargetStringId)!.GetInt("condition name"), c.Values.Value0))];

    /// <summary>
    /// A node and every line below it, each once.
    /// </summary>
    static List<GameRecord> Tree(GameDatabase db, GameRecord node)
    {
        // Walked once per node: the robot's panel lines lead back to themselves.
        var seen = new HashSet<string>(StringComparer.Ordinal) { node.StringId };
        var found = new List<GameRecord>();
        var queue = new Queue<GameRecord>([node]);
        while (queue.TryDequeue(out var at))
        {
            found.Add(at);
            foreach (var line in at.GetReferences("lines"))
                if (seen.Add(line.TargetStringId)) queue.Enqueue(db.Find(line.TargetStringId)!);
        }

        return found;
    }

    [Fact]
    public void Each_man_in_a_cage_has_his_own_offer_opening_with_his_caged_lines_and_answering_in_his_own_words()
    {
        var (db, _) = Built();
        var roots = Roots(db);

        for (int i = 0; i < RaidLeaders.Men.Length; i++)
        {
            var man = RaidLeaders.Men[i];
            var root = Assert.Single(roots, r => r.Name == $"Open Arms: offer, {man.Leader.Key} {i + 1}");
            Assert.Equal([(PrisonerChecks.OpenArmsSpeaks, 1), (PrisonerDialogue.IsImprisoned, 1), (CaptiveChecks.Captive, 1),
                (PrisonerChecks.Secured, 1), (PrisonerChecks.Armed, 0), (PrisonerChecks.RaidManIs, i + 1)], Conditions(db, root.StringId));

            var texts = Tree(db, root).Select(l => l.GetString("text0")).ToHashSet();
            Assert.Contains(man.Voice.Caged[0], texts);
            Assert.Contains(man.Voice.Accept[0], texts);
            Assert.Contains(man.Voice.Refuse[0], texts);
        }
    }

    [Fact]
    public void The_mens_offers_come_after_every_other_record_so_earlier_ids_stay()
    {
        var (db, records) = Built();
        var order = records.Select((r, i) => (r.StringId, i)).ToDictionary(p => p.StringId, p => p.i);
        var roots = Roots(db);
        var men = roots.Where(r => Conditions(db, r.StringId).Any(c => c.Item1 == PrisonerChecks.RaidManIs)).ToList();
        var others = roots.Except(men).ToList();

        var manOwn = men.SelectMany(r => Tree(db, r)).Select(l => l.StringId).Except(others.SelectMany(r => Tree(db, r)).Select(l => l.StringId));
        int lastOther = others.SelectMany(r => Tree(db, r)).Max(l => order[l.StringId]);

        Assert.Equal(3, men.Count);
        Assert.All(manOwn, id => Assert.True(order[id] > lastOther, id));
    }

    #endregion

    #region States

    [Theory]
    [InlineData(true, Bond.HeldByPlayer, false, Plight.Dead)]
    [InlineData(false, Bond.OwnedByPlayer, true, Plight.Slave)]
    [InlineData(false, Bond.HeldByPlayer, false, Plight.Caged)]
    [InlineData(false, null, true, Plight.Joined)]
    [InlineData(false, null, false, Plight.Away)]
    public void A_mans_state_comes_from_death_then_his_bond_then_his_faction(bool dead, Bond? bond, bool player, Plight plight) =>
        Assert.Equal(plight, LeaderVoices.PlightOf(dead, bond, player));

    /// <summary>
    /// The first leader's three men.
    /// </summary>
    static readonly RaidLeader[] Band = [RaidLeaders.DustKingsServants, RaidLeaders.DustKingsServants, RaidLeaders.DustKingsServants];

    [Fact]
    public void When_one_is_caged_the_others_with_the_players_react_and_those_away_say_nothing()
    {
        var reactions = LeaderVoices.Reactions(Band, [Plight.Away, Plight.Joined, Plight.Away], [Plight.Caged, Plight.Joined, Plight.Away]);

        Assert.Equal([(0, 1)], reactions);
    }

    [Fact]
    public void Nobody_reacts_on_the_first_look_or_to_a_state_that_did_not_change_or_to_one_going_away()
    {
        Assert.Empty(LeaderVoices.Reactions(Band, [null, null, null], [Plight.Dead, Plight.Caged, Plight.Slave]));
        Assert.Empty(LeaderVoices.Reactions(Band, [Plight.Dead, Plight.Caged, Plight.Slave], [Plight.Dead, Plight.Caged, Plight.Slave]));
        Assert.Empty(LeaderVoices.Reactions(Band, [Plight.Caged, Plight.Slave, Plight.Slave], [Plight.Away, Plight.Slave, Plight.Slave]));
    }

    [Fact]
    public void A_death_and_a_joining_are_reacted_to_by_both_others()
    {
        var reactions = LeaderVoices.Reactions(Band, [Plight.Slave, Plight.Caged, Plight.Slave], [Plight.Dead, Plight.Joined, Plight.Slave]).ToList();

        Assert.Equal([(0, 1), (0, 2), (1, 2)], reactions);
    }

    [Fact]
    public void A_man_says_the_lines_of_his_state_and_none_away_or_dead()
    {
        var voice = ServantLines.Moe;

        Assert.Same(voice.Caged, LeaderVoices.IdleLines(voice, Plight.Caged));
        Assert.Same(voice.Slave, LeaderVoices.IdleLines(voice, Plight.Slave));
        Assert.Same(voice.Squad, LeaderVoices.IdleLines(voice, Plight.Joined));
        Assert.Empty(LeaderVoices.IdleLines(voice, Plight.Away));
        Assert.Empty(LeaderVoices.IdleLines(voice, Plight.Dead));
    }

    [Fact]
    public void The_rolls_are_the_same_every_run_and_come_up_about_as_often_as_their_chance()
    {
        Assert.Equal(LeaderVoices.Key("moe", 1, 2), LeaderVoices.Key("moe", 1, 2));
        Assert.NotEqual(LeaderVoices.Key("moe", 1, 2), LeaderVoices.Key("moe", 1, 3));

        int hits = Enumerable.Range(0, 10_000).Count(h => LeaderVoices.Speaks(LeaderVoices.Key("moe", 0, h), LeaderVoices.IdleChance));
        Assert.InRange(hits, 2_300, 2_700);

        var picked = Enumerable.Range(0, 600).Select(h => LeaderVoices.Pick(ServantLines.Moe.Caged, LeaderVoices.Key("moe", 1, h))).ToHashSet();
        Assert.Equal(ServantLines.Moe.Caged.Length, picked.Count);
        Assert.Equal("", LeaderVoices.Pick([], 5));
    }

    #endregion

    #region Beaten

    [Fact]
    public void A_beaten_leader_is_kept_through_a_save()
    {
        var book = new WardenBook();
        book.Earn(2, 5, 1500);
        book.Find(2, 5)!.Beaten.Add(RaidLeaders.DustKingsServants.Key);

        using var stream = new MemoryStream();
        book.Write(stream);
        stream.Position = 0;
        var loaded = new WardenBook();
        loaded.Read(stream);

        Assert.Equal([RaidLeaders.DustKingsServants.Key], loaded.Find(2, 5)!.Beaten);
        Assert.Equal(1500, loaded.Find(2, 5)!.Experience);
    }

    #endregion
}
