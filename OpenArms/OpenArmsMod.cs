using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Production;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Network;
using OpenArms.Overseeing;
using OpenArms.Prisoners;
using OpenArms.Rebellion;
using OpenArms.Reboot;
using OpenArms.Slavery;
using OpenArms.Ui;

namespace OpenArms;

/// <summary>
/// Open Arms' entry (docs/open-arms.md): every prisoner in the game, from any faction and any mod, can be talked into joining the player. The late
/// data phase gives every character and squad the prisoner conversation (<see cref="PrisonerDialogue"/>, <see cref="DialogueAttach"/>); the
/// conversation's conditions are the mod's dialogue codes (<see cref="PrisonerChecks"/>).
/// </summary>
public sealed class OpenArmsMod : IMod, IModDataPhase
{
    /// <summary>
    /// The mod's manifest id.
    /// </summary>
    public const string Id = "open.arms";

    /// <summary>
    /// Nothing in the first pass: the records Open Arms reads come from every mod, so it works in the late pass.
    /// </summary>
    public void EditData(ModDataContext context)
    {
    }

    /// <summary>
    /// Adds the prisoner conversation and attaches it to every character and squad that has none (docs/open-arms.md "Who gets it").
    /// </summary>
    public void EditLateData(ModDataContext context)
    {
        var file = OpenArmsData.Build(context.Data);
        foreach (var record in file.Records) context.Apply(record);

        context.Log($"prisoner conversation given to {OpenArmsData.ChangedCount(file)} characters and squads");
        int gated = OpenArmsData.GatedCount(file);
        if (gated > 0) context.Log($"Recruit Prisoners found: {gated} of its prisoner lines follow the Prisoner lines setting");
        context.Log($"slave gear: {OpenArmsData.GearCount(file)} leg irons, cages and poles");
        context.Log($"slavers: {OpenArmsData.SlaverMenuCount(file)} slave trading choices offer the player's slaves too");
        context.Log($"loans: {OpenArmsData.LoanMenuCount(file)} trading, hiring and bounty choices offer the caravan's slaves on loan");
        context.Log($"raid leaders: {OpenArmsData.LeaderCount(file)} of {Warden.RaidLeaders.Every.Count()} made");
        foreach (string line in Warden.Captains.Picks(context.Data, Warden.Captains.Made)) context.Log(line);
        if (!OpenArmsData.HasDesk(file)) context.Log("no look for the overseer desk: the game has no table to copy, so the desk is not offered");
        if (!OpenArmsData.HasStation(file)) context.Log("no Shackle Station: the game has no Weapon Smith to copy, so irons are made only at the smiths");
    }

    /// <summary>
    /// The player's settings.
    /// </summary>
    public OpenArmsSettings Settings { get; } = new();

    /// <summary>
    /// Each played faction's strength, measured when an offer or a window asks (docs/open-arms.md "Strength").
    /// </summary>
    public Strength.FactionStrength Strength { get; } = new();

    public void Initialize(ModContext context)
    {
        ModText.Register(context);
        if (context.Data.Find(PrisonerDialogue.Package) is null) context.LogError("The prisoner conversation is missing: the late data pass did not run (see the log).");

        var settings = context.AddSettings(Settings);
        if (!Network.ServerSettings.Share(settings)) context.Log("Settings stay each player's own on this game: a server still plays by its own.");
        ThanksWindow.Add(context, settings, WhatsNewWindow.Add(context, settings));
        var classifier = new Classifier(context.Data);
        PrisonerChecks.Register(context, Settings, classifier);
        context.AddDebugCommand("Open Arms: prisoner categories", _ => Report(context, classifier));

        var attempts = new RebootAttempts(context.Id, () => Settings.CodeLength);
        attempts.Register(context);
        context.AddUi(new RebootUi(attempts));

        CaptiveChecks.Register(context, () => Ledger, () => Settings.RecruitCombatScale, Strength, () => Settings.StrengthCheck,
            () => Settings.RecruitUniques);
        Commands.Register(context);
        context.RegisterSnapshotExtra(ViewName, new OpenArmsViewCodec());
        var feed = new ViewFeed();
        context.AddFrame(frame => feed.Take(frame.Snapshot));
        OpenArmsView View() => feed.Current;

        CaptiveSystem? captives = null;
        OverseerSystem? overseers = null;
        Warden.WardenSystem? warden = null;
        var rivalry = Warden.RivalryLink.Of(context.HasDependency(Warden.RivalryLink.Id) ? context.Dependency<object>(Warden.RivalryLink.Id) : null);
        context.AddSystem("open arms captives", _ => captives = new CaptiveSystem(Ledger = new CaptiveLedger(), () => overseers?.Overseers ?? [],
            Strength, () => Settings.StrengthCheck, () => warden),
            SystemAnchor.End);
        context.AddSystem("open arms warden", build =>
        {
            var population = build.Data;
            return warden = new Warden.WardenSystem(new Warden.WardenBook(), () => Settings.Warden, Strength, () => population, context.Id, context.Log,
                rivalry);
        }, SystemAnchor.End);
        context.AddDebugCommand("Open Arms: captives", _ => Captives(context, captives));
        bool explained = VolatilityTooltip.Register(context, id => View().Readings.GetValueOrDefault(id));
        context.AddUi(new CaptivePanel(View, explained));
        context.AddUi(new SlaveMap(View));

        Enslaving.Register(context);
        SlaveLifts.Register(context, () => captives?.Slaves ?? new HashSet<CharacterId>());
        SlaveSale.Register(context);
        context.AddSystem("open arms slave release", _ => new SlaveRelease(), SystemAnchor.End);
        context.AddSystem("open arms shackle locks", _ => new ShackleLocks(context.Data), SystemAnchor.End);
        context.AddSystem("open arms captive loot guard", _ => new CaptiveLootGuard(), SystemAnchor.End);
        RebellionSystem? rebellion = null;
        context.AddSystem("open arms rebellion", _ => rebellion = new RebellionSystem(() => Ledger, who => overseers?.Lookout.Spotted(who) == true), SystemAnchor.End);
        Overseers(context, View, () => overseers, built => overseers = built, id => rebellion?.Unrest(id), id => rebellion?.Quell(id) ?? false);
        IReadOnlySet<string> Reserved() => overseers?.Reserved ?? new HashSet<string>();
        CageGuard.Register(context, () => overseers?.Kept ?? new Dictionary<string, CharacterId>());
        Warden.ReckoningClock.Register(context, (campaign, town) =>
            warden?.Book.Standings.Values.Any(s => s.Reckoning is { } r && r.CampaignId == campaign && r.Town == town) ?? false);
        FiefdomFilter(context, () => overseers?.Run ?? new HashSet<string>());
        var captivity = Captivity(context, View, Reserved);
        var capture = Capture(context, View, () => Settings.Capture, Reserved);
        context.AddSystem("open arms view", _ => new ViewSource(() => captives, captivity, capture, () => overseers), SystemAnchor.End);
    }

    /// <summary>
    /// The name <see cref="OpenArmsView"/> crosses between machines under (<c>open.arms:view</c>).
    /// </summary>
    public const string ViewName = "view";

    /// <summary>
    /// The Capture job (docs/open-arms.md "Capturing"): the job type, its system and its menu row; the system, for the view.
    /// </summary>
    static Func<CaptureSystem?> Capture(ModContext context, Func<OpenArmsView> view, Func<CaptureSettings> settings, Func<IReadOnlySet<string>> reserved)
    {
        context.AddJobType(CaptureRules.Type, CaptureRules.Name);
        context.AddJobType(CaptureRules.TownType, CaptureRules.TownName);
        var holding = CaptureCages.Records(context.Data);
        CaptureSystem? capture = null;
        context.AddSystem("open arms capture", build => capture = new CaptureSystem(build.Data, holding, settings, reserved), SystemAnchor.End);
        context.AddUi(new CaptureUi(view, holding));
        return () => capture;
    }

    /// <summary>
    /// Playing as a slave (docs/open-arms.md "Playing as a slave"): the system and its interface.
    /// </summary>
    static Func<CaptivitySystem?> Captivity(ModContext context, Func<OpenArmsView> view, Func<IReadOnlySet<string>> reserved)
    {
        if (context.Data.Find(CaptivityRecords.Irons) is null) context.Log("no shackles to copy: enslaved player characters keep the game's own");

        var finds = Finds.Of(context.Data);
        CaptivitySystem? captivity = null;
        context.AddSystem("open arms captivity", build => captivity = new CaptivitySystem(context.Id, build.Data, finds, reserved), SystemAnchor.End);
        context.AddUi(new CaptivityUi(view));
        return () => captivity;
    }

    /// <summary>
    /// The overseer desk (docs/open-arms.md "Overseer desk"): the slave duty goal, the overseer job and its offer on the desk, the system, the
    /// lock's work clip, the caravan's loans and the desk's window.
    /// </summary>
    void Overseers(ModContext context, Func<OpenArmsView> view, Func<OverseerSystem?> current, Action<OverseerSystem> built, Func<ulong, string?> unrest,
        Func<ulong, bool> quell)
    {
        context.AddGoalType(SlaveDuty.Row, ModText.Mark("Open Arms: slave duty"));
        context.AddJobType(OverseerJob.Type, OverseerJob.Name);
        foreach (var job in Missions.Jobs) context.AddJobType(job.Type, job.Name);
        context.AddJobType(GuardJob.Type, GuardJob.Name);
        if (context.Data.Find(DeskRecords.Desk) is not null)
        {
            var offers = new List<ModJobOffer> { OverseerJob.Offer() };
            offers.AddRange(Missions.Offers());
            if (Guards(context) is { } guards) offers.Add(guards);
            foreach (var offer in offers) context.AddJobOffer(offer);
            OfferedJobs.Register(context, offers);
        }

        FactionRelations? relations = null;
        context.AddSystem("open arms overseers", build =>
        {
            var population = build.Data;
            var system = new OverseerSystem(context.Data, () => Ledger, unrest, () => population, quell, context.Log, () => Settings.Locking,
                () => Settings.CaravanStamina, strength: () => new Strength.StrengthLook(Strength, Settings.StrengthCheck));
            relations = build.Data.Relations;
            built(system);
            return system;
        }, SystemAnchor.End);
        context.AddCombatMove((world, id, _) => LockClip.Move(current()?.Locking, world, id));
        Loans.Register(context, () => current()?.Board, () => relations);
        var desks = new DeskUi(view, context);
        context.AddUi(desks);
        Prisoners(context, view, current, desks);
        CaravanErrands Errands() => current()?.Errands ?? CaravanErrands.Empty;
        CaravanErrands.Register(context, Errands);
        context.AddUi(new CaravanUi(view, Errands));
        context.AddDebugCommand(TripDebug.Label, run => TripDebug.Run(run, current()?.Trips));
    }

    /// <summary>
    /// The Prisoners window (docs/open-arms.md "Prisoners window"): its records' system, their view across the network and the town panel line.
    /// </summary>
    void Prisoners(ModContext context, Func<OpenArmsView> view, Func<OverseerSystem?> overseers, DeskUi desks)
    {
        context.RegisterSnapshotExtra(PrisonersName, new PrisonerViewCodec());
        var feed = new PrisonerFeed();
        context.AddFrame(frame => feed.Take(frame.Snapshot));
        context.AddSystem("open arms prisoner records", _ => new PrisonerSystem(overseers, () => Ledger), SystemAnchor.End);
        context.AddUi(new PrisonerUi(view, () => feed.Current, context, desks.Open));
    }

    /// <summary>
    /// The name <see cref="PrisonerView"/> crosses between machines under (<c>open.arms:prisoners</c>).
    /// </summary>
    public const string PrisonersName = "prisoners";

    /// <summary>
    /// The caravan guard job's places: three per desk in Fiefdom's Work tab when Fiefdom is loaded (no offer), else the offer on the desk's menu.
    /// </summary>
    static ModJobOffer? Guards(ModContext context)
    {
        if (context.HasDependency(Fiefdom) && GuardJob.RegisterWithFiefdom())
        {
            context.Log($"Fiefdom found: each overseer desk has {GuardJob.FiefdomPlaces} caravan guard places in its Work tab");
            return null;
        }

        return GuardJob.Offer();
    }

    /// <summary>
    /// Hands the cages desks run off from Fiefdom's guards, jailors, stewards and porters, when Fiefdom is loaded and has the cage filter.
    /// </summary>
    static void FiefdomFilter(ModContext context, Func<IReadOnlySet<string>> run)
    {
        if (!context.HasDependency(Fiefdom)) return;

        context.Log(FiefdomCages.Register(run)
            ? "Fiefdom found: it leaves the cages and poles overseer desks run alone"
            : "Fiefdom has no cage filter: only the cages kept for slaves who are out are guarded from it");
    }

    /// <summary>
    /// Fiefdom's manifest id (an optional dependency, so it initializes first).
    /// </summary>
    internal const string Fiefdom = "fiefdom";

    /// <summary>
    /// The captive ledger of the world running now (a new one per world).
    /// </summary>
    public CaptiveLedger Ledger { get; private set; } = new();

    /// <summary>
    /// The F10 row: the captives the player is involved with, in the log, and a count on the status line.
    /// </summary>
    static string Captives(ModContext context, CaptiveSystem? captives)
    {
        if (captives is null) return "no world yet";

        var rows = captives.Report;
        context.Log("captives the player is involved with:\n" + string.Join("\n", rows));
        return $"{rows.Count} captives; the list is in the log.";
    }

    /// <summary>
    /// The F10 row: every faction's people by category, in the log, and a count on the status line.
    /// </summary>
    static string Report(ModContext context, Classifier classifier)
    {
        var rows = classifier.FactionReport();
        context.Log("prisoner categories by faction:\n" + string.Join("\n", rows));
        return $"{rows.Count} factions sorted; the list is in the log.";
    }
}
