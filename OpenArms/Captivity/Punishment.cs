using Meitou.Simulation;
using Meitou.Simulation.Crime;

namespace OpenArms.Captivity;

/// <summary>
/// No bounty for a slave who fights back while its own owners punish it (docs/open-arms.md "No bounty"): from the start of its guards' chase until
/// <see cref="AfterHours"/> after it ends, a crime against its owner's faction is dropped and its bounties are held where they stood when the
/// chase began. Struck by its chasers and hitting back, a slave got an assault bounty from the town's law on top of losing its standing.
/// </summary>
public sealed class Punishment
{
    #region State

    /// <summary>
    /// How long after a chase ends the slave is still spared, in game hours: the guards' blows outlast the catch.
    /// </summary>
    public const double AfterHours = 1;

    /// <summary>
    /// A chase under way or just over: the bounties when it began (each faction's amount and crimes) and when it is over, infinity while chased.
    /// </summary>
    sealed record Window(Dictionary<int, (int Amount, int Crimes)> Before)
    {
        /// <summary>
        /// The game hour the window closes.
        /// </summary>
        public double Until { get; set; } = double.PositiveInfinity;
    }

    /// <summary>
    /// Each captive's window, by lasting id (not saved: a load during a chase ends it).
    /// </summary>
    readonly Dictionary<ulong, Window> _windows = [];

    #endregion

    #region Steps

    /// <summary>
    /// A captive's step: opens its window when its guards chase it, holds its bounties while it is open and closes it
    /// <see cref="AfterHours"/> after the chase.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held, bool chased)
    {
        var c = held.Who.Cold;
        if (!_windows.TryGetValue(held.Id, out var window))
        {
            if (!chased) return;

            _windows[held.Id] = window = new Window(Snapshot(c.Bounties));
        }

        if (chased) window.Until = double.PositiveInfinity;
        else if (double.IsPositiveInfinity(window.Until)) window.Until = cw.Now + AfterHours;

        if (Spared(c.Pending?.VictimFaction ?? -1, held.Owner)) c.Pending = null;
        if (c.Bounties is { } ledger) Restore(ledger, window.Before);
        if (cw.Now >= window.Until) _windows.Remove(held.Id);
    }

    /// <summary>
    /// A captive out of the book.
    /// </summary>
    public void Forget(ulong id) => _windows.Remove(id);

    #endregion

    #region Rules

    /// <summary>
    /// Whether a crime against <paramref name="victimFaction"/> is dropped for a slave of <paramref name="owner"/>: it was against its owners.
    /// </summary>
    public static bool Spared(int victimFaction, int owner) => victimFaction >= 0 && victimFaction == owner;

    /// <summary>
    /// Each faction's bounty in <paramref name="ledger"/>: its amount and crimes.
    /// </summary>
    public static Dictionary<int, (int Amount, int Crimes)> Snapshot(BountyLedger? ledger) =>
        ledger?.Entries.ToDictionary(e => e.Faction, e => (e.Amount, e.Crimes)) ?? [];

    /// <summary>
    /// Puts <paramref name="ledger"/> back to <paramref name="before"/> where it rose: a new faction's bounty goes, a raised one returns to its
    /// amount and crimes. A bounty that fell (paid, expired) stays as it is.
    /// </summary>
    public static void Restore(BountyLedger ledger, IReadOnlyDictionary<int, (int Amount, int Crimes)> before)
    {
        foreach (var entry in ledger.Entries.ToList())
        {
            if (!before.TryGetValue(entry.Faction, out var was))
            {
                ledger.Remove(entry);
                continue;
            }

            if (entry.Amount <= was.Amount) continue;

            entry.Amount = was.Amount;
            entry.Crimes = was.Crimes;
        }
    }

    #endregion
}
