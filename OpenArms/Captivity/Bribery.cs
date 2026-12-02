using Meitou.Simulation;
using Meitou.Simulation.Locks;

namespace OpenArms.Captivity;

/// <summary>
/// Bribable guards (docs/open-arms.md "Bribable guards"): three small talk questions per guard per game day, whose answers tell the bribable guards
/// from the loyal; a small bribe given to a bribable guard buys one unlock that night, the irons or the cage; given to a loyal guard it is refused
/// and standing drops by 10; asking one guard for both gets a mocking refusal. The bought unlocks come after the second watch.
/// </summary>
/// <param name="finds">The records, for the small bribe.</param>
public sealed class Bribery(Finds finds)
{
    #region Talk

    /// <summary>
    /// The slave asks a guard a question; the guard answers once per question per game day.
    /// </summary>
    public static void Ask(CaptiveWorld cw, Held held, Found guard, int question)
    {
        if (question < 0 || question >= CaptivityLines.Questions.Length) return;

        ulong id = cw.Lasting(guard.Id);
        if (!CaptivityBook.Ask(held.Captive, id, question, cw.Today)) return;

        var (text, _) = CaptivityRules.Answer(held.Captive.Bribable.Contains(id), question, id);
        cw.Bark(guard.Id, text);
    }

    #endregion

    #region Bribes

    /// <summary>
    /// How many small bribes a character carries.
    /// </summary>
    public int Carried(CharacterCold c) =>
        finds.Bribe is { } bribe ? c.Inventory?.Searched(false).Where(i => i.Record == bribe).Sum(i => i.Quantity) ?? 0 : 0;

    /// <summary>
    /// The slave offers a guard a small bribe for an unlock tonight; the guard takes it, mocks a second ask or refuses.
    /// </summary>
    public void Offer(CaptiveWorld cw, Held held, Found guard, Unlock unlock)
    {
        if (Carried(held.Who.Cold) == 0) return;

        var result = CaptivityBook.Bribe(held.Captive, cw.Lasting(guard.Id), unlock, cw.Today);
        string[]? lines = result switch
        {
            BribeResult.Taken => CaptivityLines.BribeTaken,
            BribeResult.Both => CaptivityLines.BribeBoth,
            BribeResult.Refused => CaptivityLines.BribeRefused,
            _ => null,
        };
        if (lines is not null) cw.Bark(guard.Id, CaptiveWorld.Pick(lines, (ulong)cw.World.Tick));
        if (result == BribeResult.Taken) Pay(held.Who.Cold, guard.Cold);
    }

    /// <summary>
    /// One small bribe goes from the slave to the guard.
    /// </summary>
    void Pay(CharacterCold slave, CharacterCold guard)
    {
        var bribe = slave.Inventory?.Searched(false).FirstOrDefault(i => i.Record == finds.Bribe);
        if (bribe is null || slave.Inventory is not { } from) return;
        if (guard.Inventory is { } to) CaptiveWorld.Move(from, to, [bribe]);
        else from.Remove(bribe);
    }

    #endregion

    #region Night

    /// <summary>
    /// Tonight's bought unlocks, once the second watch has passed: the irons' lock opens, the cage's lock opens.
    /// </summary>
    public static void Night(CaptiveWorld cw, Held held)
    {
        var captive = held.Captive;
        if (captive.Unlocks.Count == 0 || !CaptivityRules.UnlockDue(captive.UnlockDay, cw.Now)) return;

        if (captive.Unlocks.ContainsKey(Unlock.Irons) && LockSystem.ShackleSlot(held.Who.Cold)?.Lock is { Locked: true } irons) irons.Locked = false;
        if (captive.Unlocks.ContainsKey(Unlock.Cage) && cw.CageOf(held.Who.Cold) is { Lock.Locked: true } cage) cw.World.Fixtures.SetLocked(cage, false);
    }

    /// <summary>
    /// At roll call the guards lock the irons again that were left loose.
    /// </summary>
    public static void Relock(Found slave)
    {
        if (LockSystem.ShackleSlot(slave.Cold)?.Lock is { Locked: false, Broken: false } irons) irons.Locked = true;
    }

    #endregion
}
