using System.Reflection;
using Meitou.Simulation;

namespace OpenArms.Warden;

/// <summary>
/// Rivalry Core (<c>rivalry.core</c>, optional) reached by reflection, so Open Arms neither builds against it nor needs it: the grudge ledger and the
/// one hostile party slot a return hunt takes (docs/open-arms.md "Return hunts"). Every call answers as if Rivalry Core were absent when it is, or
/// when a call fails.
/// </summary>
public sealed class RivalryLink
{
    /// <summary>
    /// Rivalry Core's mod id.
    /// </summary>
    public const string Id = "rivalry.core";

    /// <summary>
    /// The source name Open Arms' hunts hold their party slot under.
    /// </summary>
    public const string Source = "open.arms.return";

    /// <summary>
    /// Rivalry Core's entry, an <c>IRivalryApi</c>.
    /// </summary>
    readonly object _api;

    /// <summary>
    /// <c>IRivalryApi.In</c>, and the members of <c>IRivalryState</c>, <c>NotorietyLedger</c> and the two claim records it takes.
    /// </summary>
    readonly MethodInfo _in, _propose, _claim, _release, _travel, _grudge;

    /// <inheritdoc cref="_in"/>
    readonly PropertyInfo _notoriety;

    /// <inheritdoc cref="_in"/>
    readonly Type _candidate, _partyClaim;

    /// <summary>
    /// <c>PartyKind.Hostile</c>.
    /// </summary>
    readonly object _hostile;

    RivalryLink(object api, MethodInfo @in, Type state, Type candidate, Type partyClaim, object hostile)
    {
        _api = api;
        _in = @in;
        _candidate = candidate;
        _partyClaim = partyClaim;
        _hostile = hostile;
        _propose = state.GetMethod("Propose")!;
        _claim = state.GetMethod("ClaimParty")!;
        _release = state.GetMethod("ReleaseParty")!;
        _travel = state.GetMethod("TravelHours")!;
        _notoriety = state.GetProperty("Notoriety")!;
        _grudge = _notoriety.PropertyType.GetMethod("Grudge", [typeof(int), typeof(CharacterId)])!;
    }

    /// <summary>
    /// The link to Rivalry Core's entry <paramref name="entry"/>; null when there is none or it lacks a member Open Arms calls.
    /// </summary>
    public static RivalryLink? Of(object? entry)
    {
        if (entry is null) return null;

        try
        {
            var asm = entry.GetType().Assembly;
            var api = entry.GetType().GetInterface("Rivalry.IRivalryApi");
            var state = asm.GetType("Rivalry.IRivalryState");
            var candidate = asm.GetType("Rivalry.HostileCandidate");
            var claim = asm.GetType("Rivalry.PartyClaim");
            var kind = asm.GetType("Rivalry.PartyKind");
            if (api?.GetMethod("In", [typeof(World)]) is not { } @in || state is null || candidate is null || claim is null || kind is null) return null;

            var link = new RivalryLink(entry, @in, state, candidate, claim, Enum.Parse(kind, "Hostile"));
            return link._propose is null || link._claim is null || link._release is null || link._travel is null ? null : link;
        }
        catch (Exception e) when (e is AmbiguousMatchException or ArgumentException or NullReferenceException)
        {
            return null;
        }
    }

    /// <summary>
    /// The grudge <paramref name="faction"/> holds against <paramref name="who"/>; 0 without a Rivalry Core world.
    /// </summary>
    public float Grudge(World world, int faction, CharacterId who) => Call(world, s => (float)_grudge.Invoke(_notoriety.GetValue(s), [faction, who])!, 0f);

    /// <summary>
    /// Game hours from <paramref name="faction"/>'s nearest base to <paramref name="who"/>; 0 without a Rivalry Core world.
    /// </summary>
    public double TravelHours(World world, int faction, CharacterId who) => Call(world, s => (double)_travel.Invoke(s, [faction, who])!, 0d);

    /// <summary>
    /// Puts a hunt in the queue for the hostile party slot: true once it holds it (<c>IRivalryState.Propose</c>).
    /// </summary>
    public bool Propose(World world, string key, int faction, float grudge, double travelHours) =>
        Call(world, s => (bool)_propose.Invoke(s, [Activator.CreateInstance(_candidate, Source, key, faction, grudge, travelHours, ClaimHours)])!, false);

    /// <summary>
    /// Keeps the slot a hunt holds for another <see cref="ClaimHours"/>.
    /// </summary>
    public bool Renew(World world, string key, int faction) =>
        Call(world, s => (bool)_claim.Invoke(s, [Activator.CreateInstance(_partyClaim, Source, _hostile, key, ClaimHours, faction)])!, false);

    /// <summary>
    /// Gives back the slot a hunt held.
    /// </summary>
    public void Release(World world, string key) => Call(world, s => (bool)_release.Invoke(s, [Source, key])!, false);

    /// <summary>
    /// How long a claim on the slot lasts unrenewed (Rivalry Core's default).
    /// </summary>
    public const double ClaimHours = 6;

    /// <summary>
    /// Runs <paramref name="call"/> on Rivalry Core's state of <paramref name="world"/>; <paramref name="none"/> without one or when it throws.
    /// </summary>
    T Call<T>(World world, Func<object, T> call, T none)
    {
        try
        {
            return _in.Invoke(_api, [world]) is { } state ? call(state) : none;
        }
        catch (TargetInvocationException)
        {
            return none;
        }
    }
}
