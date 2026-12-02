using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// Lines said over heads one after another, a few seconds apart (<see cref="CaptivityRules.LineHours"/>): a guard's rundown, two guards talking on
/// the walk back, a new owner's welcome. Not saved: a speech cut by a load is not said again.
/// </summary>
public sealed class Speech
{
    /// <summary>
    /// The lines waiting, each with its speaker and game hour, in order.
    /// </summary>
    readonly List<(CharacterId Who, string Text, double At)> _lines = [];

    /// <summary>
    /// Whether lines are waiting.
    /// </summary>
    public bool Busy => _lines.Count > 0;

    /// <summary>
    /// Queues lines after those waiting, the speakers taking turns in order.
    /// </summary>
    public void Say(double now, IReadOnlyList<CharacterId> speakers, IEnumerable<string> lines)
    {
        if (speakers.Count == 0) return;

        double at = _lines.Count > 0 ? _lines[^1].At + CaptivityRules.LineHours : now;
        int turn = 0;
        foreach (string line in lines)
        {
            _lines.Add((speakers[turn++ % speakers.Count], line, at));
            at += CaptivityRules.LineHours;
        }
    }

    /// <summary>
    /// Says the lines that are due.
    /// </summary>
    public void Step(CaptiveWorld cw)
    {
        while (_lines.Count > 0 && _lines[0].At <= cw.Now)
        {
            var (who, text, _) = _lines[0];
            _lines.RemoveAt(0);
            if (cw.Resolve(who) is not null) cw.Bark(who, text);
        }
    }
}
