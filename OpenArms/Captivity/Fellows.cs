using System.Globalization;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// Fellow slaves (docs/open-arms.md "Fellow slaves" and "Revolt"): a talk a day builds a slave's trust by 20; at 40 it names a guard who takes
/// bribes, at 60 it teaches (lockpicking and stealth train twice as fast for a day), at 80 it gives a blade kept back from the work, at 100 it will
/// rise for certain. Asked to rise, a slave agrees at its trust; told the hour, every slave who agreed rises then.
/// </summary>
/// <param name="crew">What the steps share.</param>
/// <param name="finds">The records, for the blade.</param>
public sealed class Fellows(CaptivityCrew crew, Finds finds)
{
    #region Talk

    /// <summary>
    /// How much faster a lesson trains lockpicking and stealth.
    /// </summary>
    public const float LessonExperience = 2;

    /// <summary>
    /// The player talks with a fellow slave: it answers at its trust, and the trust a new talk crosses brings its gift.
    /// </summary>
    public void Talk(CaptiveWorld cw, Held held, Found slave)
    {
        ulong id = cw.Lasting(slave.Id);
        var talk = CaptivityBook.Talk(held.Captive, id, cw.Today);
        double trust = talk?.After ?? held.Captive.Trust.GetValueOrDefault(id);
        var lines = new List<string> { CaptivityRules.TalkAnswer(trust) };
        if (talk is { } t)
        {
            foreach (double crossed in CaptivityRules.Crossed(t.Before, t.After)) lines.AddRange(Gift(cw, held, slave, crossed));
        }

        crew.SpeechOf(held.Id).Say(cw.Now, [slave.Id], lines);
    }

    /// <summary>
    /// The gift of a trust crossed: a tip, a lesson or a blade.
    /// </summary>
    IEnumerable<string> Gift(CaptiveWorld cw, Held held, Found slave, double crossed)
    {
        if (crossed == CaptivityRules.TipAt) return [Tip(cw, held)];
        if (crossed == CaptivityRules.LessonAt)
        {
            held.Captive.LessonUntil = cw.Now + CaptivityRules.LessonHours;
            return [CaptivityLines.Lesson];
        }

        if (crossed == CaptivityRules.BladeAt && GiveBlade(cw, held)) return [CaptivityLines.Blade];
        return [];
    }

    /// <summary>
    /// The tip: the name of a guard here who takes bribes, else when the guards are thinnest.
    /// </summary>
    static string Tip(CaptiveWorld cw, Held held)
    {
        var guard = held.Captive.Bribable.Select(cw.ByLasting).FirstOrDefault(g => g is not null);
        return guard is { } g ? string.Format(CultureInfo.InvariantCulture, CaptivityLines.Tip, g.Cold.Name) : CaptivityLines.TipNoGuard;
    }

    /// <summary>
    /// The blade into the player's pack, tagged as scrounged so a search takes it back.
    /// </summary>
    bool GiveBlade(CaptiveWorld cw, Held held)
    {
        if (cw.Make(finds.Blade) is not { } blade || held.Who.Cold.Inventory is not { } pack || !pack.Add(blade)) return false;

        blade.ModTag = Gear.ScroungedTag;
        return true;
    }

    /// <summary>
    /// Whether a stat trains twice as fast in a lesson.
    /// </summary>
    public static bool Taught(StatsEnumerated stat) => stat is StatsEnumerated.Lockpicking or StatsEnumerated.Stealth;

    #endregion

    #region Revolt

    /// <summary>
    /// The player asks a fellow slave to rise with it: it agrees at its trust, once asked per game day.
    /// </summary>
    public void Whisper(CaptiveWorld cw, Held held, Found slave)
    {
        ulong id = cw.Lasting(slave.Id);
        if (CaptivityBook.Whisper(held.Captive, id, cw.Today, cw.Draw(id ^ (ulong)cw.Today)) is not { } agrees) return;

        var lines = agrees ? CaptivityLines.RiseYes : CaptivityLines.RiseNo;
        crew.SpeechOf(held.Id).Say(cw.Now, [slave.Id], [CaptiveWorld.Pick(lines, id)]);
    }

    /// <summary>
    /// The player tells a slave who agreed the hour of the revolt: its next midnight, small hours or first light.
    /// </summary>
    public void SetHour(CaptiveWorld cw, Held held, Found slave, int choice)
    {
        if (choice < 0 || choice >= CaptivityLines.Hours.Length || !held.Captive.Agreed.Contains(cw.Lasting(slave.Id))) return;

        held.Captive.RevoltAt = NextHour(cw.Now, CaptivityLines.Hours[choice]);
        crew.SpeechOf(held.Id).Say(cw.Now, [slave.Id], [CaptivityLines.HourHeard]);
    }

    /// <summary>
    /// The next game hour at an hour of the day, after now.
    /// </summary>
    public static double NextHour(double now, double hourOfDay)
    {
        double at = Math.Floor(now / 24) * 24 + hourOfDay;
        return at > now ? at : at + 24;
    }

    #endregion
}
