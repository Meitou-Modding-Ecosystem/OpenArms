using OpenArms.Slavery;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation.Combat;

using OpenArms.Warden;

namespace OpenArms.Tests;

/// <summary>
/// Open Arms on synthetic data: the conversation's records, which characters and squads get it, and what the game then picks for each NPC.
/// </summary>
public sealed class OpenArmsTests
{
    #region Data

    /// <summary>
    /// The game's package with talk, the package of a unique with its own prisoner lines, a shared package with prisoner lines that the bandits'
    /// inherits (as "npc basic human" inherits the game's "imprisoned"), and a package with prisoner lines that two characters name.
    /// </summary>
    const string Bandits = "1-base", Unique = "2-base", Jailed = "3-base", Guards = "4-base";

    /// <summary>
    /// A new record, as a data file adds one.
    /// </summary>
    static FcsRecord Rec(string id, FcsRecordType type, string name) => new() { StringId = id, Flags = 0x10, Name = name, RecordType = type };

    /// <summary>
    /// A reference with no values.
    /// </summary>
    static FcsReference Ref(string id, int value0 = 0) => new(id, value0, 0, 0);

    /// <summary>
    /// A game, as another mod's records: the packages; a bandit with the bandit package; a unique with its prisoner lines; a loner with no
    /// package; a grunt with none who leads a squad with only member talk; a squad with leader and member talk and one with neither; two guards
    /// sharing a package with prisoner lines; a conscript with none, a member of a squad with only member talk whose boss (with none) leads it, and
    /// of a patrol with no talk (#59: UWE's Holy Servants, members of rebirth's "holy slave conscripts" and of Holy Army Patrols).
    /// </summary>
    static GameDatabase Game()
    {
        var talk = Rec("10-base", FcsRecordType.Dialogue, "bandit talk");
        var caged = Rec("11-base", FcsRecordType.Dialogue, "unique in a cage");
        var imprisoned = Rec("12-base", FcsRecordType.DialogAction, "DIALOG_ACTION");
        imprisoned.Ints["condition name"] = 14;
        caged.References["conditions"] = [Ref(imprisoned.StringId, 1)];

        var meets = Rec("13-base", FcsRecordType.Dialogue, "captured, meets imprisoner");
        meets.References["conditions"] = [Ref(imprisoned.StringId, 1)];
        var jailed = Rec(Jailed, FcsRecordType.DialoguePackage, "imprisoned");
        jailed.References["dialogs"] = [Ref(meets.StringId, PrisonerDialogue.TalkToMe)];
        var guards = Rec(Guards, FcsRecordType.DialoguePackage, "guards");
        guards.References["dialogs"] = [Ref(meets.StringId, PrisonerDialogue.TalkToMe)];

        var bandits = Rec(Bandits, FcsRecordType.DialoguePackage, "bandits");
        bandits.References["inheritsFrom"] = [Ref(Jailed)];
        bandits.References["dialogs"] = [Ref(talk.StringId, PrisonerDialogue.TalkToMe)];
        var unique = Rec(Unique, FcsRecordType.DialoguePackage, "unique");
        unique.References["inheritsFrom"] = [Ref(Bandits)];
        unique.References["dialogs"] = [Ref(caged.StringId, PrisonerDialogue.TalkToMe)];

        var conscripts = Squad("33-mod", "Conscripts", "26-mod", leader: null, squad: Bandits);
        conscripts.References["leader"] = [new FcsReference("27-mod", 1, 0, 0)];
        var patrol = Squad("34-mod", "Patrol", "28-mod", leader: null, squad: null);
        patrol.References["squad2"] = [new FcsReference("26-mod", 1, 3, 0)];

        var file = new FcsFile();
        file.Records.AddRange([talk, caged, imprisoned, meets, jailed, guards, bandits, unique,
            Person("20-mod", "Bandit", Bandits), Person("21-mod", "Unique", Unique), Person("22-mod", "Loner", null), Person("23-mod", "Grunt", null),
            Person("24-mod", "Guard", Guards), Person("25-mod", "Gate guard", Guards), Person("26-mod", "Conscript", null),
            Person("27-mod", "Conscript boss", null), Person("28-mod", "Patrol leader", Bandits),
            Squad("30-mod", "Grunt squad", "23-mod", leader: null, squad: Bandits),
            Squad("31-mod", "Bandit squad", "20-mod", leader: Bandits, squad: Bandits),
            Squad("32-mod", "Quiet squad", "22-mod", leader: null, squad: null), conscripts, patrol]);
        var db = new GameDatabase();
        db.Apply(file, "base.mod");
        return db;
    }

    /// <summary>
    /// A CHARACTER with one package or none.
    /// </summary>
    static FcsRecord Person(string id, string name, string? package)
    {
        var record = Rec(id, FcsRecordType.Character, name);
        if (package is not null) record.References[DialogueAttach.CharacterList] = [Ref(package)];
        return record;
    }

    /// <summary>
    /// A SQUAD_TEMPLATE of one member with its leader and member packages.
    /// </summary>
    static FcsRecord Squad(string id, string name, string member, string? leader, string? squad)
    {
        var record = Rec(id, FcsRecordType.SquadTemplate, name);
        record.References["squad"] = [new FcsReference(member, 1, 3, 0)];
        if (leader is not null) record.References[DialogueAttach.LeaderList] = [Ref(leader)];
        if (squad is not null) record.References[DialogueAttach.SquadList] = [Ref(squad)];
        return record;
    }

    /// <summary>
    /// The game with Open Arms' late pass applied.
    /// </summary>
    static GameDatabase WithOpenArms()
    {
        var db = Game();
        db.Apply(OpenArmsData.Build(db), PrisonerDialogue.FileName);
        return db;
    }

    /// <summary>
    /// The package ids of a list.
    /// </summary>
    static List<string> List(GameDatabase db, string id, string list) => [.. db.Find(id)!.GetReferences(list).Select(r => r.TargetStringId)];

    #endregion

    #region Conversation

    /// <summary>
    /// The voice condition every root starts with.
    /// </summary>
    static readonly (int, int) Voice = (PrisonerChecks.OpenArmsSpeaks, 1);

    [Fact]
    public void Every_root_answers_talk_only_from_a_prisoner_Open_Arms_speaks_for()
    {
        var db = WithOpenArms();
        var package = db.Find(PrisonerDialogue.Package)!;

        Assert.Equal(FcsRecordType.DialoguePackage, package.Type);
        var roots = package.GetReferences("dialogs");
        Assert.Equal(Lines.Offers.Count + 7 + 2 * Lines.CaravanOpening.Count + RaidLeaders.Men.Length, roots.Count);
        Assert.All(roots, r => Assert.Equal(PrisonerDialogue.TalkToMe, r.Values.Value0));
        Assert.All(roots, r => Assert.Equal(Voice, Conditions(db, r.TargetStringId)[0]));
        Assert.All(roots, r => Assert.Contains(Conditions(db, r.TargetStringId),
            c => c == (PrisonerDialogue.IsImprisoned, 1) || c == (CaptiveChecks.Captive, 1)));
    }

    [Theory]
    [InlineData(Category.Neutral)]
    [InlineData(Category.Hive)]
    [InlineData(Category.Cannibal)]
    [InlineData(Category.Slaver)]
    [InlineData(Category.Bandit)]
    [InlineData(Category.Law)]
    [InlineData(Category.Civilian)]
    public void Each_category_hears_its_own_offer_only_secured_and_unarmed_and_its_recruit_line_joins_the_squad(Category category)
    {
        var db = WithOpenArms();
        var offer = Roots(db).Single(r => r.Name == $"Open Arms: offer, {category}");

        Assert.Equal([Voice, (PrisonerDialogue.IsImprisoned, 1), (CaptiveChecks.Captive, 1), (PrisonerChecks.Secured, 1), (PrisonerChecks.Armed, 0),
            (PrisonerChecks.CategoryIs, (int)category)], Conditions(db, offer.StringId));
        var joins = Descendants(db, offer).Where(l => l.GetReferences("effects")
            .Any(e => db.Find(e.TargetStringId)!.GetInt("action name") == PrisonerDialogue.JoinSquadWithEdit)).ToList();
        var join = Assert.Single(joins);
        Assert.Equal(PrisonerDialogue.Player, join.GetInt("speaker"));
    }

    [Fact]
    public void An_offer_follows_the_captives_roll_and_the_talk_and_the_claim_carry_their_effects()
    {
        var db = WithOpenArms();

        foreach (var offer in Roots(db).Where(r => r.Name.StartsWith("Open Arms: offer, ", StringComparison.Ordinal)))
        {
            var lines = Descendants(db, offer).ToList();
            var answers = lines.Where(l => Conditions(db, l.StringId).Any(c => c.Item1 is CaptiveChecks.AcceptsOffer or CaptiveChecks.TooStrong)).ToList();
            Assert.Equal(
                [[(CaptiveChecks.AcceptsOffer, 1)], [(CaptiveChecks.AcceptsOffer, 0), (CaptiveChecks.TooStrong, 0)], [(CaptiveChecks.TooStrong, 1)]],
                answers.Select(a => Conditions(db, a.StringId).ToList()));
            Assert.Contains(answers[0].GetReferences("lines"), l => db.Find(l.TargetStringId)!.GetReferences("effects").Any());
            Assert.Empty(answers[2].GetReferences("lines"));

            var talk = Assert.Single(lines, l => Conditions(db, l.StringId).Contains((CaptiveChecks.CanTalk, 1)));
            Assert.Equal(PrisonerDialogue.Player, talk.GetInt("speaker"));
            var replies = talk.GetReferences("lines").Select(l => db.Find(l.TargetStringId)!).ToList();
            Assert.Equal(Lines.TalkReplies.Count, replies.Count);
            Assert.All(replies, r => Assert.Equal(CaptiveChecks.Talk, db.Find(Assert.Single(r.GetReferences("effects")).TargetStringId)!.GetInt("action name")));

            var claim = Assert.Single(lines, l => Conditions(db, l.StringId).Contains((Enslaving.HeldByPlayer, 1)));
            Assert.Equal(PrisonerDialogue.Player, claim.GetInt("speaker"));
            var yields = db.Find(Assert.Single(claim.GetReferences("lines")).TargetStringId)!;
            Assert.Equal(Enslaving.Enslave, db.Find(Assert.Single(yields.GetReferences("effects")).TargetStringId)!.GetInt("action name"));
        }
    }

    [Fact]
    public void Every_offer_to_join_needs_the_captive_to_be_recruitable()
    {
        var db = WithOpenArms();
        // Walked once per node: the robot's panel lines lead back to themselves.
        var parents = new Dictionary<string, GameRecord>(StringComparer.Ordinal);
        var queue = new Queue<GameRecord>(Roots(db));
        while (queue.TryDequeue(out var node))
        {
            foreach (var line in node.GetReferences("lines"))
                if (parents.TryAdd(line.TargetStringId, node)) queue.Enqueue(db.Find(line.TargetStringId)!);
        }

        var joins = parents.Keys.Select(id => db.Find(id)!).Where(l => l.GetReferences("effects")
            .Any(e => db.Find(e.TargetStringId)!.GetInt("action name") == PrisonerDialogue.JoinSquadWithEdit)).ToList();

        Assert.Equal(Lines.Offers.Count + 1 + RaidLeaders.Men.Length, joins.Count);
        Assert.All(joins, welcome => Assert.Contains((CaptiveChecks.Recruitable, 1), Conditions(db, parents[parents[welcome.StringId].StringId].StringId)));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    public void A_unique_character_is_recruitable_only_while_the_setting_allows_it(bool unique, bool uniques, bool recruitable)
    {
        var record = new FcsRecord { StringId = "1-base", Flags = 0x10, Name = "Boss", RecordType = FcsRecordType.Character };
        if (unique) record.Bools["unique"] = true;
        var file = new FcsFile();
        file.Records.Add(record);
        var data = new GameDatabase();
        data.Apply(file, "base.mod");

        Assert.Equal(recruitable, CaptiveChecks.MayRecruit(data, new Meitou.Simulation.CharacterCold { RecordId = "1-base" }, uniques));
        Assert.True(CaptiveChecks.MayRecruit(data, null, uniques));
    }

    [Fact]
    public void An_armed_prisoner_threatens_by_its_weapons_kind_and_an_unsecured_one_taunts()
    {
        var db = WithOpenArms();
        var roots = Roots(db).ToDictionary(r => r.Name, r => r.StringId);

        Assert.Contains((PrisonerChecks.HoldsCuttingWeapon, 1), Conditions(db, roots["Open Arms: armed, cutting"]));
        Assert.Contains((PrisonerChecks.HoldsBluntWeapon, 1), Conditions(db, roots["Open Arms: armed, blunt"]));
        Assert.Equal([Voice, (PrisonerDialogue.IsImprisoned, 1), (PrisonerChecks.Secured, 0), (PrisonerChecks.Armed, 0), (CaptiveChecks.Captive, 0)],
            Conditions(db, roots["Open Arms: not secured"]));
    }

    [Fact]
    public void A_captive_of_the_players_caged_or_only_shackled_can_be_talked_down_without_an_offer()
    {
        var db = WithOpenArms();
        var root = Roots(db).Single(r => r.Name == "Open Arms: captive, not secured");

        Assert.Equal([Voice, (CaptiveChecks.Captive, 1), (PrisonerChecks.Secured, 0), (PrisonerChecks.Armed, 0)], Conditions(db, root.StringId));

        var lines = Descendants(db, root).ToList();
        var talk = Assert.Single(lines, l => Conditions(db, l.StringId).Contains((CaptiveChecks.CanTalk, 1)));
        var replies = talk.GetReferences("lines").Select(l => db.Find(l.TargetStringId)!).ToList();
        Assert.Equal(Lines.TalkReplies.Count, replies.Count);
        Assert.All(replies, r => Assert.Equal(CaptiveChecks.Talk, db.Find(Assert.Single(r.GetReferences("effects")).TargetStringId)!.GetInt("action name")));
        Assert.Single(lines, l => Conditions(db, l.StringId).Contains((Enslaving.HeldByPlayer, 1)));
        Assert.DoesNotContain(lines, l => Conditions(db, l.StringId).Any(c => c.Item1 == CaptiveChecks.AcceptsOffer));
    }

    [Fact]
    public void The_roots_for_the_players_captives_outscore_the_shared_prisoner_lines_and_the_taunt_scores_below_them()
    {
        var db = WithOpenArms();
        var dialogue = new DialogueDatabase(db);
        var roots = dialogue.SetFor("20-mod", null, leader: false, player: false, animal: false).For(PrisonerDialogue.TalkToMe);
        var shared = Assert.Single(roots, r => r.StringId == "13-base");

        foreach (var root in Roots(db))
        {
            var node = roots.Single(r => r.StringId == root.StringId);
            bool captive = Conditions(db, root.StringId).Contains((CaptiveChecks.Captive, 1));
            if (captive) Assert.InRange(root.GetInt("score bonus"), PrisonerDialogue.CaptiveBonus, PrisonerDialogue.CaptiveBonus + 3);
            else Assert.Equal(PrisonerDialogue.OthersBonus, root.GetInt("score bonus"));
            if (captive) Assert.True(node.ListScore > shared.ListScore, root.Name);
            else Assert.True(node.ListScore < shared.ListScore, root.Name);
        }
    }

    [Fact]
    public void Every_armed_prisoners_threat_tells_the_player_to_take_its_weapon()
    {
        Assert.All(Lines.CuttingThreat.Concat(Lines.BluntThreat), line => Assert.Contains("take", line, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Every_unsecured_prisoners_taunt_tells_the_player_to_lock_it_in()
    {
        string[] words = ["lock", "key"];
        Assert.All(Lines.Unsecured, line => Assert.Contains(words, w => line.Contains(w, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Every_category_answers_a_talk_in_its_own_voice()
    {
        Assert.All(Enum.GetValues<Category>(), c => Assert.True(Lines.TalkReplies.TryGetValue(c, out var replies) && replies.Length >= 12, $"{c}"));
    }

    [Fact]
    public void Every_spoken_category_has_nine_openings_acceptances_and_refusals()
    {
        Assert.All(Lines.Offers, entry =>
        {
            Assert.True(entry.Value.Opening.Length >= 9, $"{entry.Key} openings");
            Assert.True(entry.Value.Accept.Length >= 9, $"{entry.Key} acceptances");
            Assert.True(entry.Value.Refuse.Length >= 9, $"{entry.Key} refusals");
        });
    }

    [Fact]
    public void A_talk_reply_is_said_only_by_its_category()
    {
        var records = PrisonerDialogue.Build();
        var talk = records.First(r => r.RecordType == FcsRecordType.DialogueLine && r.Strings.Values.Contains(Lines.Talk[0]));
        var replies = talk.References["lines"].Select(l => records.First(r => r.StringId == l.TargetStringId)).ToList();

        Assert.Equal(Lines.TalkReplies.Count, replies.Count);
        Assert.All(replies, r => Assert.Single(r.References["conditions"]));
    }

    [Fact]
    public void Every_category_with_an_offer_has_its_own_strength_refusals()
    {
        Assert.Equal(Lines.Offers.Keys.Order(), Lines.TooStrong.Keys.Order());
        Assert.All(Lines.TooStrong.Values, lines => Assert.True(lines.Length >= 4));
    }

    [Fact]
    public void No_line_is_written_twice()
    {
        var lines = Lines.Offers.Values.SelectMany(o => o.Opening.Concat(o.Offer).Concat(o.Accept).Concat(o.Refuse))
            .Concat(Lines.TalkReplies.Values.SelectMany(r => r))
            .Concat(Lines.TooStrong.Values.SelectMany(r => r))
            .ToList();

        Assert.Equal(lines.Count, lines.Distinct().Count());
    }

    [Fact]
    public void Every_enslave_line_is_marked_as_enslaving()
    {
        Assert.All(Lines.Enslave, line => Assert.StartsWith(Lines.EnslaveMark, line, StringComparison.Ordinal));
    }

    [Fact]
    public void No_line_has_a_dash_or_a_semicolon()
    {
        var texts = PrisonerDialogue.Build().SelectMany(r => r.Strings.Where(s => s.Key.StartsWith("text")).Select(s => s.Value))
            .Concat([Lines.PressSymbol("circle")])
            .Concat([.. Lines.OverseerLetOut, .. Lines.OverseerLock, .. Lines.OverseerCorpse, .. Lines.OverseerFeed, Lines.DeskHasOverseer])
            .Concat([.. Lines.OverseerCrippled, .. Lines.OverseerIrons])
            .Concat([.. Lines.OverseerChase, .. Lines.OverseerCaught, .. Lines.OverseerPunish, .. Lines.OverseerOverhears, .. Lines.RebelWhisper, .. Lines.RebelRise, .. Lines.RebelFlee])
            .Concat([.. Lines.SellSlaves, .. Lines.SlaverBuys, .. Lines.SlaverSeesNone, Lines.SlaverPaid(1200)])
            .Concat([.. Lines.LoanSlaves, .. Lines.BorrowerTakes, .. Lines.BorrowerSeesNone, .. Lines.LoanCollected])
            .Concat([.. Lines.OverseerToMarket, .. Lines.OverseerToRent, .. Lines.OverseerToFetch, .. Lines.OverseerToJail])
            .Concat([.. Lines.OverseerNoSlaver, .. Lines.OverseerNoBorrower, .. Lines.OverseerNoJail, .. Lines.OverseerJailed])
            .Concat([Overseeing.Missions.Problem(Overseeing.Mission.Market), Overseeing.Missions.Problem(Overseeing.Mission.Rent)])
            .Concat([Overseeing.Missions.Problem(Overseeing.Mission.LawEnforcement)])
            .ToList();

        Assert.NotEmpty(texts);
        Assert.All(texts, t => Assert.DoesNotMatch("[-;\u2013\u2014]", t));
    }

    /// <summary>
    /// The package's roots.
    /// </summary>
    static IEnumerable<GameRecord> Roots(GameDatabase db) =>
        db.Find(PrisonerDialogue.Package)!.GetReferences("dialogs").Select(r => db.Find(r.TargetStringId)!);

    /// <summary>
    /// A root's conditions as (code, value).
    /// </summary>
    static List<(int, int)> Conditions(GameDatabase db, string root) =>
        [.. db.Find(root)!.GetReferences("conditions").Select(c => (db.Find(c.TargetStringId)!.GetInt("condition name"), c.Values.Value0))];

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

    #region Who gets it

    [Fact]
    public void Lists_with_talk_keep_it_and_gain_the_package()
    {
        var db = WithOpenArms();

        Assert.Equal([Bandits, PrisonerDialogue.Package], List(db, "20-mod", DialogueAttach.CharacterList));
        Assert.Equal([Bandits, PrisonerDialogue.Package], List(db, "31-mod", DialogueAttach.LeaderList));
        Assert.Equal([Bandits, PrisonerDialogue.Package], List(db, "31-mod", DialogueAttach.SquadList));
        Assert.Equal([Bandits, PrisonerDialogue.Package], List(db, "30-mod", DialogueAttach.SquadList));
    }

    [Fact]
    public void A_character_with_its_own_prisoner_lines_is_left_alone()
    {
        var db = WithOpenArms();

        Assert.Equal([Unique], List(db, "21-mod", DialogueAttach.CharacterList));
    }

    [Fact]
    public void Prisoner_lines_in_a_shared_package_dont_keep_the_package_out()
    {
        var db = WithOpenArms();

        Assert.Equal([Guards, PrisonerDialogue.Package], List(db, "24-mod", DialogueAttach.CharacterList));
        Assert.Equal([Guards, PrisonerDialogue.Package], List(db, "25-mod", DialogueAttach.CharacterList));
        Assert.Equal([Bandits, PrisonerDialogue.Package], List(db, "20-mod", DialogueAttach.CharacterList));
    }

    [Fact]
    public void An_empty_list_is_filled_only_where_it_cannot_take_a_leaders_squad_talk()
    {
        var db = WithOpenArms();

        Assert.Equal([PrisonerDialogue.Package], List(db, "22-mod", DialogueAttach.CharacterList));
        Assert.Empty(List(db, "23-mod", DialogueAttach.CharacterList));
        Assert.Empty(List(db, "30-mod", DialogueAttach.LeaderList));
        Assert.Empty(List(db, "32-mod", DialogueAttach.SquadList));
    }

    [Theory]
    [InlineData("20-mod", "31-mod", true)]
    [InlineData("20-mod", "31-mod", false)]
    [InlineData("23-mod", "30-mod", true)]
    [InlineData("23-mod", "30-mod", false)]
    [InlineData("22-mod", "32-mod", true)]
    [InlineData("22-mod", null, false)]
    [InlineData("26-mod", "33-mod", false)]
    [InlineData("26-mod", "34-mod", false)]
    [InlineData("27-mod", "33-mod", true)]
    public void Every_npc_the_game_sets_up_answers_talk_with_the_prisoner_lines(string character, string? squad, bool leader)
    {
        var set = new DialogueDatabase(WithOpenArms()).SetFor(character, squad, leader, player: false, animal: false);

        Assert.Contains(PrisonerDialogue.Package, set.Packages);
        Assert.True(set.For(PrisonerDialogue.TalkToMe).Count >= 4);
    }

    [Fact]
    public void The_grunt_leading_its_squad_keeps_the_squads_talk()
    {
        var set = new DialogueDatabase(WithOpenArms()).SetFor("23-mod", "30-mod", leader: true, player: false, animal: false);

        Assert.Contains(Bandits, set.Packages);
    }

    [Fact]
    public void A_member_who_cannot_lead_a_squad_with_only_member_talk_gets_its_own_list_filled()
    {
        var db = WithOpenArms();

        Assert.Equal([PrisonerDialogue.Package], List(db, "26-mod", DialogueAttach.CharacterList));
        Assert.Empty(List(db, "27-mod", DialogueAttach.CharacterList));
    }

    [Theory]
    [InlineData("26-mod", false)]
    [InlineData("27-mod", true)]
    public void The_conscripts_keep_their_squads_talk(string character, bool leader)
    {
        var set = new DialogueDatabase(WithOpenArms()).SetFor(character, "33-mod", leader, player: false, animal: false);

        Assert.Contains(Bandits, set.Packages);
    }

    [Fact]
    public void A_second_pass_over_its_own_result_changes_nothing()
    {
        var db = WithOpenArms();

        Assert.Empty(DialogueAttach.Targets(db));
    }

    #endregion

    #region Recruit Prisoners

    /// <summary>
    /// The game with Recruit Prisoners' records as it ships them: a package of its own on a character, whose prisoner root is its own, and which
    /// also lists a talk root of the game's that it must not touch.
    /// </summary>
    static GameDatabase WithRecruitPrisoners()
    {
        var db = Game();
        var imprisoned = Rec("1-RecruitPrisoners.mod", FcsRecordType.DialogAction, "DIALOG_ACTION");
        imprisoned.Ints["condition name"] = 14;
        var root = Rec("2-RecruitPrisoners.mod", FcsRecordType.Dialogue, "recruit me");
        root.References["conditions"] = [Ref(imprisoned.StringId, 1)];
        var package = Rec("3-RecruitPrisoners.mod", FcsRecordType.DialoguePackage, "MODRP - Dust Bandit");
        package.References["dialogs"] = [Ref(root.StringId, PrisonerDialogue.TalkToMe), Ref("11-base", PrisonerDialogue.TalkToMe)];
        var dustBandit = new FcsRecord { StringId = "20-mod", RecordType = FcsRecordType.Character, Name = "Bandit", Flags = 1 };
        dustBandit.References[DialogueAttach.CharacterList] = [Ref(package.StringId)];

        var file = new FcsFile();
        file.Records.AddRange([imprisoned, root, package, dustBandit]);
        db.Apply(file, RecruitPrisoners.FileName);
        db.Apply(OpenArmsData.Build(db), PrisonerDialogue.FileName);
        return db;
    }

    [Fact]
    public void A_character_Recruit_Prisoners_covers_gets_Open_Arms_beside_it()
    {
        var db = WithRecruitPrisoners();

        Assert.Equal([Bandits, "3-RecruitPrisoners.mod", PrisonerDialogue.Package], List(db, "20-mod", DialogueAttach.CharacterList));
    }

    [Fact]
    public void Its_own_prisoner_roots_follow_the_setting_and_the_games_are_untouched()
    {
        var db = WithRecruitPrisoners();

        Assert.Equal([(PrisonerDialogue.IsImprisoned, 1), (PrisonerChecks.RecruitPrisonersSpeaks, 1)], Conditions(db, "2-RecruitPrisoners.mod"));
        Assert.Equal([(PrisonerDialogue.IsImprisoned, 1)], Conditions(db, "11-base"));
    }

    [Fact]
    public void A_second_pass_gates_nothing_again()
    {
        var db = WithRecruitPrisoners();

        Assert.Empty(RecruitPrisoners.Changes(db));
        Assert.Empty(DialogueAttach.Targets(db));
    }

    [Fact]
    public void Its_records_are_known_by_id_file_or_package_name()
    {
        var db = WithRecruitPrisoners();

        Assert.True(RecruitPrisoners.Made(db.Find("2-RecruitPrisoners.mod")!));
        Assert.True(RecruitPrisoners.AnyMade(db, [Bandits, "3-RecruitPrisoners.mod"]));
        Assert.False(RecruitPrisoners.AnyMade(db, [Bandits, Unique, PrisonerDialogue.Package]));
    }

    #endregion

    #region Weapons

    [Theory]
    [InlineData(1.2f, 0.2f, PrisonerChecks.WeaponKind.Cutting)]
    [InlineData(0.5f, 0.5f, PrisonerChecks.WeaponKind.Cutting)]
    [InlineData(0.1f, 1.4f, PrisonerChecks.WeaponKind.Blunt)]
    public void A_weapon_is_cutting_or_blunt_by_its_larger_multiplier(float cut, float blunt, PrisonerChecks.WeaponKind kind)
    {
        var weapon = new WeaponInstance(new WeaponData { StringId = "40-base" }, new WeaponStats(1, cut, blunt, 0, 1, 0, 0, 0));

        Assert.Equal(kind, PrisonerChecks.KindOf(weapon));
    }

    [Fact]
    public void No_weapon_or_no_character_is_unarmed_and_not_secured()
    {
        Assert.Equal(PrisonerChecks.WeaponKind.None, PrisonerChecks.KindOf(null));
        Assert.Equal(PrisonerChecks.WeaponKind.None, PrisonerChecks.Kind(null));
        Assert.False(PrisonerChecks.IsSecured(null!, null));
    }

    #endregion
}
