using Meitou.Simulation;
using Meitou.Simulation.Ai;

namespace OpenArms.Captivity;

/// <summary>
/// The orders playing as a slave gives (a walk to roll call, to work, to town; work at a machine; a follow), so a slave walking where its guards
/// sent it is not taken for one walking a player's order (<see cref="Minder.Obeying"/>): the game's queue runs both as orders. Each character's
/// last such task is kept; a later order of the player's starts another. Not saved: after a load the next order is ours again.
/// </summary>
public sealed class CaptivityOrders
{
    /// <summary>
    /// How many characters are kept before the record starts again (guards and minders are ordered too).
    /// </summary>
    public const int Most = 4096;

    /// <summary>
    /// The task each character's last order from us started.
    /// </summary>
    readonly Dictionary<CharacterId, RunningTask> _ours = [];

    /// <summary>
    /// Notes the task an order of ours started for a character (nothing when it waits queued).
    /// </summary>
    public void Gave(CharacterId who, RunningTask? started)
    {
        if (started is null) return;
        if (_ours.Count >= Most && !_ours.ContainsKey(who)) _ours.Clear();

        _ours[who] = started;
    }

    /// <summary>
    /// Whether a character's running task is the one an order of ours started.
    /// </summary>
    public bool Ours(CharacterId who, RunningTask? running) => running is not null && _ours.TryGetValue(who, out var ours) && Same(running, ours);

    /// <summary>
    /// Whether a running task is the one an order started: the same act-out, row, source, target, site and start tick.
    /// </summary>
    public static bool Same(RunningTask running, RunningTask ours) => running == ours;

    /// <summary>
    /// Whether a character walks a player's order: an order runs that none of ours started.
    /// </summary>
    public static bool PlayersOrder(bool order, bool ours) => order && !ours;
}
