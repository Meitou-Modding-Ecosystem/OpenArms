using System.Globalization;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Simulation;
using OpenArms.Network;
using OpenArms.Captivity;

namespace OpenArms.Ui;

/// <summary>
/// Playing as a slave's interface (docs/open-arms.md "Playing as a slave"): the slave's replies to guards (small talk, a small bribe, the master),
/// to its master, to fellow slaves (talk, the revolt and its hour) and to the slaves who escaped with it; Scrounge on containers; and standing on the
/// character's panel. Every reply leaves the conversation: the other side answers over its head.
/// </summary>
/// <param name="view">The view on screen.</param>
public sealed class CaptivityUi(Func<OpenArmsView> view) : IUiExtension
{
    #region Registration

    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".captivity";

    /// <summary>
    /// The standing line's label.
    /// </summary>
    public static readonly string StandingLabel = ModText.Mark("Standing");

    public string Id => ExtensionId;

    public void Register(UiRegistration registration)
    {
        registration.AddDialogueReplies(Replies);
        registration.AddMenuVerbs(Verbs);
        registration.AddCharacterPanelLines(Lines);
    }

    /// <summary>
    /// What the interface reads now.
    /// </summary>
    CaptivityView View => view().Captivity;

    #endregion

    #region Replies

    /// <summary>
    /// The replies for the person talked to: a runaway, the master, a guard or a fellow slave.
    /// </summary>
    public IEnumerable<UiDialogueReply> Replies(UiDialogueContext context)
    {
        var view = View;
        var npc = context.Conversation.Npc;
        var player = context.Conversation.Player;
        if (npc.IsNone || player.IsNone) return [];
        long tick = context.Tick;
        if (view.Runaways.ContainsKey(npc)) return [Reply(context, CaptivityLines.JoinYes, new TakeRunawayCommand(player, npc) { Tick = tick })];
        if (!view.Captives.TryGetValue(player, out var captive)) return [];

        return For(captive, npc, tick).Select(r => Reply(context, r.Text, r.Command));
    }

    /// <summary>
    /// The replies a captive has for a person (the game shows at most four in all), their commands stamped with <paramref name="tick"/>.
    /// </summary>
    public static IEnumerable<(string Text, SimCommand Command)> For(CaptiveView captive, CharacterId npc, long tick)
    {
        var player = captive.Player;
        if (npc == captive.Master)
            return [(captive.HolyNation ? CaptivityLines.ThanksHolyNation : CaptivityLines.Thanks, new ThankMasterCommand(player, npc) { Tick = tick })];
        if (captive.Guards.Contains(npc)) return ToGuard(captive, npc, tick);
        if (captive.Slaves.Contains(npc)) return ToSlave(captive, npc, tick);

        return [];
    }

    /// <summary>
    /// To a guard: the master at full standing, the small bribes the slave carries, and the questions not asked today.
    /// </summary>
    static IEnumerable<(string, SimCommand)> ToGuard(CaptiveView captive, CharacterId guard, long tick)
    {
        var player = captive.Player;
        if (captive.MayAsk) yield return (CaptivityLines.AskForMaster, new AskMasterCommand(player, guard) { Tick = tick });
        if (captive.Bribes > 0)
        {
            yield return (CaptivityLines.BribeOffers[(int)Unlock.Irons], new BribeCommand(player, guard, Unlock.Irons) { Tick = tick });
            yield return (CaptivityLines.BribeOffers[(int)Unlock.Cage], new BribeCommand(player, guard, Unlock.Cage) { Tick = tick });
        }

        foreach (int q in captive.Unasked.GetValueOrDefault(guard) ?? []) yield return (CaptivityLines.Questions[q], new AskGuardCommand(player, guard, q) { Tick = tick });
    }

    /// <summary>
    /// To a fellow slave: the revolt's hour once it agreed, a talk once a day, and the whisper once a day.
    /// </summary>
    static IEnumerable<(string, SimCommand)> ToSlave(CaptiveView captive, CharacterId slave, long tick)
    {
        var player = captive.Player;
        if (captive.Agreed.Contains(slave) && !captive.HourSet)
        {
            for (int i = 0; i < CaptivityLines.SetHour.Length; i++) yield return (CaptivityLines.SetHour[i], new SetHourCommand(player, slave, i) { Tick = tick });
        }

        if (!captive.Talked.Contains(slave)) yield return (CaptivityLines.TalkToSlave, new TalkSlaveCommand(player, slave) { Tick = tick });
        if (!captive.Whispered.Contains(slave)) yield return (CaptivityLines.Whisper, new WhisperCommand(player, slave) { Tick = tick });
    }

    /// <summary>
    /// A reply that queues its command and leaves the conversation.
    /// </summary>
    static UiDialogueReply Reply(UiDialogueContext context, string text, SimCommand command) => new(ModText.Get(text), () =>
    {
        context.Enqueue(command with { Tick = context.Tick });
        context.Leave();
    });

    #endregion

    #region Scrounge and standing

    /// <summary>
    /// Scrounge on a container while a selected character is an enslaved player character.
    /// </summary>
    IEnumerable<UiMenuVerb> Verbs(UiMenuTargetContext context)
    {
        if (context.Target is not { Kind: UiMenuTargetKind.Container, Id: { } container }) return [];

        if (SlaveAmong(context.Selected, View.Captives) is not { } slave) return [];

        return [new UiMenuVerb(CaptivityLines.ScroungeVerb, () => context.Enqueue(new ScroungeCommand(slave, container) { Tick = context.Tick }))];
    }

    /// <summary>
    /// The first selected character that is an enslaved player character, or null for none.
    /// </summary>
    public static CharacterId? SlaveAmong(IEnumerable<CharacterId> selected, IReadOnlyDictionary<CharacterId, CaptiveView> captives) =>
        selected.Where(captives.ContainsKey).Cast<CharacterId?>().FirstOrDefault();

    /// <summary>
    /// The slave's standing with its owners on its panel.
    /// </summary>
    IEnumerable<UiCharacterLine> Lines(UiCharacterContext context)
    {
        if (!View.Captives.TryGetValue(context.Id, out var captive)) return [];

        string value = captive.Standing.ToString("0", CultureInfo.InvariantCulture) + " / " + CaptivityRules.MaxStanding.ToString("0", CultureInfo.InvariantCulture);
        var standing = new UiCharacterLine(StandingLabel, value, (float)(captive.Standing / CaptivityRules.MaxStanding), Tooltip(captive.Changes));
        if (captive.Changes.Count == 0) return [standing];

        return [standing, new UiCharacterLine(ModText.Get(CaptivityLines.LastChangeLabel), LastChange(captive.Changes[^1]), null, standing.Tooltip)];
    }

    /// <summary>
    /// The standing line's tooltip: what standing is, then its recent changes, newest first.
    /// </summary>
    public static string Tooltip(IReadOnlyList<StandingChange> changes)
    {
        string tip = ModText.Get(StandingTip);
        if (changes.Count == 0) return tip;

        var rows = changes.Reverse().Select(Row);
        return tip + "\n\n" + ModText.Get(CaptivityLines.ChangesHeading) + "\n" + string.Join("\n", rows);
    }

    /// <summary>
    /// One recent change in the tooltip: its game day, standing before and after, and why.
    /// </summary>
    static string Row(StandingChange c) => string.Format(CultureInfo.InvariantCulture, ModText.Get(CaptivityLines.ChangeRow),
        CaptivityRules.Day(c.Hour) + 1, StandingNotes.Shown(c.Before), StandingNotes.Shown(c.After), ModText.Get(StandingNotes.Reason(c.Why)));

    /// <summary>
    /// The last change on the panel: its points, signed, and why.
    /// </summary>
    public static string LastChange(StandingChange c) => string.Format(CultureInfo.InvariantCulture, ModText.Get(CaptivityLines.LastChangeValue),
        Points(c.After - c.Before), ModText.Get(StandingNotes.Reason(c.Why)));

    /// <summary>
    /// A change in points, signed: +4, -20, 0.
    /// </summary>
    public static string Points(double delta) => delta > 0 ? "+" + StandingNotes.Shown(delta) : StandingNotes.Shown(delta);

    /// <summary>
    /// The standing line's tooltip.
    /// </summary>
    public static readonly string StandingTip = ModText.Mark("How far your owners trust you. Work and keep out of trouble, and at 100 you can ask a guard for your master.");

    #endregion
}
