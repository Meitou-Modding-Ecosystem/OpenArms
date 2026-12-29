using System.Globalization;
using GutenStructure.Localisation;

namespace OpenArms.Captivity;

/// <summary>
/// Tells the player of each change of a slave's standing and why (docs/open-arms.md "Standing"): a message for each loss, a guard's call back and
/// a sale, one for a day's gains at the day's turn, one when it reaches 25, 50, 75 and 100, and the last changes on its panel.
/// </summary>
public sealed class StandingNotes
{
    #region State

    /// <summary>
    /// The standing levels that get a message on the way up.
    /// </summary>
    public static readonly double[] Milestones = [25, 50, 75, 100];

    /// <summary>
    /// How long after a disgrace another of the same kind is the same incident, in game hours: a burst of hits or tags in one fight counts once.
    /// </summary>
    public const double IncidentHours = 1;

    /// <summary>
    /// Each captive's work gains since its last day's message (not saved: a load starts it afresh).
    /// </summary>
    readonly Dictionary<ulong, double> _workSince = [];

    #endregion

    #region Steps

    /// <summary>
    /// Posts a captive's changes noted since the last step: stamps and logs each and tells the player.
    /// </summary>
    public void Post(CaptiveWorld cw, ulong id, PlayerCaptive captive, string name)
    {
        foreach (var noted in captive.Unposted)
        {
            var change = noted with { Hour = cw.Now };
            if (SameIncident(captive.Changes.LastOrDefault(), change)) continue;

            CaptivityBook.Log(captive, change);
            if (Message(id, change, name) is { } text) cw.Notice(text);
            if (Reached(change.Before, change.After) is { } level) cw.Notice(ModText.Get(Milestone(level)));
        }

        captive.Unposted.Clear();
    }

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id) => _workSince.Remove(id);

    #endregion

    #region Rules

    /// <summary>
    /// Whether <paramref name="change"/> repeats the disgrace or call back logged as <paramref name="last"/> within <see cref="IncidentHours"/>: one
    /// incident, told once.
    /// </summary>
    public static bool SameIncident(StandingChange last, StandingChange change) =>
        change.Why is StandingWhy.CaughtRunning or StandingWhy.StruckGuard or StandingWhy.CalledBack && last.Why == change.Why
        && change.After <= last.After && change.Hour - last.Hour is >= 0 and < IncidentHours;

    /// <summary>
    /// The highest of <see cref="Milestones"/> passed on the way from <paramref name="before"/> up to <paramref name="after"/>, or null.
    /// </summary>
    public static double? Reached(double before, double after) => Milestones.Where(m => before < m && after >= m).Cast<double?>().LastOrDefault();

    /// <summary>
    /// The message for a level reached: full trust at 100.
    /// </summary>
    public static string Milestone(double level) => level >= CaptivityRules.MaxStanding ? CaptivityLines.TrustedNotice : CaptivityLines.MilestoneNotice;

    /// <summary>
    /// The message for a change: none for an hour's work (it waits for the day's message), the day's gains on a quiet day.
    /// </summary>
    string? Message(ulong id, StandingChange change, string name)
    {
        if (change.Why == StandingWhy.Worked)
        {
            _workSince[id] = _workSince.GetValueOrDefault(id) + change.After - change.Before;
            return null;
        }

        if (change.Why == StandingWhy.CalledBack) return Format(CaptivityLines.CalledBackNotice, name);
        if (change.Why != StandingWhy.QuietDay) return Told(name, change.Before, change.After, Reason(change.Why));

        double work = _workSince.GetValueOrDefault(id);
        _workSince.Remove(id);
        return Told(name, CaptivityRules.Add(change.Before, -work), change.After, CaptivityLines.DayReason);
    }

    /// <summary>
    /// The message for a change from <paramref name="before"/> to <paramref name="after"/> for <paramref name="reason"/>.
    /// </summary>
    static string Told(string name, double before, double after, string reason) =>
        Format(CaptivityLines.StandingNotice, name, Shown(before), Shown(after), ModText.Get(reason));

    /// <summary>
    /// The reason shown for a change.
    /// </summary>
    public static string Reason(StandingWhy why) => why switch
    {
        StandingWhy.Worked => CaptivityLines.WorkReason,
        StandingWhy.QuietDay => CaptivityLines.QuietDayReason,
        StandingWhy.Seen => CaptivityLines.SeenReason,
        StandingWhy.Scrounging => CaptivityLines.ScroungingReason,
        StandingWhy.WrongBribe => CaptivityLines.WrongBribeReason,
        StandingWhy.CameBack => CaptivityLines.CameBackReason,
        StandingWhy.CaughtRunning => CaptivityLines.CaughtRunningReason,
        StandingWhy.StruckGuard => CaptivityLines.StruckGuardReason,
        StandingWhy.Sold => CaptivityLines.SoldReason,
        _ => CaptivityLines.CalledBackReason,
    };

    /// <summary>
    /// A standing as shown: whole points.
    /// </summary>
    public static string Shown(double standing) => standing.ToString("0", CultureInfo.InvariantCulture);

    /// <summary>
    /// A translated line filled in.
    /// </summary>
    static string Format(string line, params object[] values) => string.Format(CultureInfo.InvariantCulture, ModText.Get(line), values);

    #endregion
}
