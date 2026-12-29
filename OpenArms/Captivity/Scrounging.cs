using System.Globalization;
using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Crime;

namespace OpenArms.Captivity;

/// <summary>
/// Scrounge (docs/open-arms.md "Scrounge"): an enslaved player character searches a container for about 10 seconds, once per container per game day.
/// Each search is the game's steal roll against the owner with the nearest guard watching: caught, it is a theft, standing drops by 20 and the guard
/// searches the slave; unseen, about 1 in 10 searches turns up a bandage, a scrap of food, rarely a knife, very rarely a hacksaw or a small bribe,
/// each tagged so a search takes it back.
/// </summary>
/// <param name="finds">The records a search finds.</param>
public sealed class Scrounging(Finds finds)
{
    #region Searching

    /// <summary>
    /// How far a guard watches from: the game's watch distance, 20 m, and a little past it.
    /// </summary>
    public const float WatchReach = CrimeSystem.WatchDistance * 2;

    /// <summary>
    /// The searches under way: each captive's container and the game hour it began searching (NaN while it walks there). Not saved.
    /// </summary>
    readonly Dictionary<ulong, (string Container, double Began)> _searches = [];

    /// <summary>
    /// The player starts a search: it walks to the container, unless it was searched today.
    /// </summary>
    public void Start(CaptiveWorld cw, Held held, string container)
    {
        if (cw.World.Fixtures.Find(container) is not { Contents: not null } chest) return;
        if (!CaptivityBook.Scrounge(held.Captive, container, cw.Today))
        {
            cw.Notice(CaptivityLines.SearchedNotice);
            return;
        }

        _searches[held.Id] = (container, double.NaN);
        cw.Walk(held.Who.Id, chest.Position);
    }

    /// <summary>
    /// A search under way: it begins at the container and ends 10 seconds later; walking off ends it.
    /// </summary>
    public void Step(CaptiveWorld cw, Held held)
    {
        if (!_searches.TryGetValue(held.Id, out var search)) return;
        if (cw.World.Fixtures.Find(search.Container) is not { } chest)
        {
            _searches.Remove(held.Id);
            return;
        }

        bool there = Vector3.Distance(held.Who.At, chest.Position) <= CaptiveWorld.UseReach * 2;
        if (double.IsNaN(search.Began))
        {
            if (!there) return;

            _searches[held.Id] = (search.Container, cw.Now);
            cw.Notice(CaptivityLines.SearchingNotice);
            return;
        }

        if (!there) _searches.Remove(held.Id);
        else if (cw.Now - search.Began >= CaptivityRules.ScroungeHours) Finish(cw, held, search.Container);
    }

    /// <summary>
    /// Whether a captive is off on a search, walking to the container or at it.
    /// </summary>
    public bool Searching(ulong id) => _searches.ContainsKey(id);

    /// <summary>
    /// Forgets a captive's search.
    /// </summary>
    public void Forget(ulong id) => _searches.Remove(id);

    #endregion

    #region Finding

    /// <summary>
    /// The steal roll, then what turns up.
    /// </summary>
    void Finish(CaptiveWorld cw, Held held, string container)
    {
        _searches.Remove(held.Id);
        if (Caught(cw, held)) return;

        ulong key = held.Id ^ (ulong)container.GetHashCode(StringComparison.Ordinal) ^ (ulong)cw.Today;
        var find = CaptivityRules.Roll(cw.Draw(key));
        if (find == Find.Nothing)
        {
            cw.Notice(CaptivityLines.FoundNothingNotice);
            return;
        }

        Give(cw, held, find);
    }

    /// <summary>
    /// The game's steal roll with the owner's nearest guard who sees the slave watching (none: never caught); caught, the guard searches the slave and standing drops.
    /// </summary>
    static bool Caught(CaptiveWorld cw, Held held)
    {
        if (cw.World.Systems.OfType<CrimeSystem>().FirstOrDefault() is not { } crimes) return false;

        var watcher = cw.Witness(cw.Guards(held.Owner, held.Who.At, WatchReach), held.Who);
        float distance = watcher is { } w ? Vector3.Distance(w.At, held.Who.At) : WatchReach;
        float chance = CrimeSystem.StealChance(CrimeSystem.Thievery(held.Who.Cold), distance, false, false);
        if (!crimes.StealRoll(cw.World, held.Who.Id, watcher?.Id ?? CharacterId.None, chance, held.Owner, CharacterId.None)) return false;

        if (watcher is { } guard) cw.Bark(guard.Id, CaptiveWorld.Pick(CaptivityLines.CaughtScrounging, (ulong)cw.World.Tick));
        CaptivityBook.Caught(held.Captive, StandingWhy.Scrounging);
        Gear.Confiscate(held.Who);
        return true;
    }

    /// <summary>
    /// Puts what turned up in the slave's pack, tagged as scrounged.
    /// </summary>
    void Give(CaptiveWorld cw, Held held, Find find)
    {
        var item = find == Find.Food ? cw.Population.Items.CheapestFood() : cw.Make(finds.Of(find));
        if (item is null || held.Who.Cold.Inventory is not { } pack || !pack.Add(item))
        {
            cw.Notice(CaptivityLines.FoundNothingNotice);
            return;
        }

        item.ModTag = Gear.ScroungedTag;
        string name = cw.Population.Items.Db.Find(item.Record)?.Name ?? item.Record;
        cw.Notice(string.Format(CultureInfo.InvariantCulture, ModText.Get(CaptivityLines.FoundNotice), name));
    }

    #endregion
}
