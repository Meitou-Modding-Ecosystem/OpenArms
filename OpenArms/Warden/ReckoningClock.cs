using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace OpenArms.Warden;

/// <summary>
/// A reckoning's time limit (docs/open-arms.md "Reckoning time"): the game ends a town assault 4 hours after it reaches the town; a reckoning
/// instead ends 4 hours after its first fight, and 12 hours after it reached the town at most. One Harmony prefix on the engine's assault step
/// hands it hours that time out only then; other raids keep the game's rule.
/// </summary>
public static class ReckoningClock
{
    #region Rule

    /// <summary>
    /// The game's own limit on an assault, in hours since it reached the town.
    /// </summary>
    public const double GameLimit = 4;

    /// <summary>
    /// How long a reckoning lasts after its first fight.
    /// </summary>
    public const double AfterFight = 4;

    /// <summary>
    /// The longest a reckoning lasts after it reached the town.
    /// </summary>
    public const double Longest = 12;

    /// <summary>
    /// Whether a reckoning <paramref name="hours"/> after it reached the town, <paramref name="sinceFight"/> after its first fight (null: none
    /// yet), has run out of time.
    /// </summary>
    public static bool TimedOut(double hours, double? sinceFight) => hours > Longest || sinceFight > AfterFight;

    /// <summary>
    /// The hours to hand the game's step so it times the reckoning out exactly when <see cref="TimedOut"/> says.
    /// </summary>
    public static double Seen(double hours, double? sinceFight) =>
        TimedOut(hours, sinceFight) ? Math.Max(hours, Math.BitIncrement(GameLimit)) : Math.Min(hours, GameLimit);

    #endregion

    #region Patch

    /// <summary>
    /// The engine's assault step, whose <c>hours</c> it reads for the time limit.
    /// </summary>
    const string Step = "UpdateAssault";

    /// <summary>
    /// Whether a campaign against a player town is a reckoning, by its campaign id and the town.
    /// </summary>
    static Func<string, int, bool> s_reckoning = (_, _) => false;

    /// <summary>
    /// The game hour of each running reckoning's first fight. Not saved: after a load the next fight seen starts the clock again, still within
    /// <see cref="Longest"/>.
    /// </summary>
    static readonly ConditionalWeakTable<CampaignInstance, StrongBox<double>> Fights = new();

    /// <summary>
    /// Patches the assault step; logs it when the running game has none of that shape, which then keeps the game's 4 hours for reckonings too.
    /// </summary>
    public static void Register(ModContext context, Func<string, int, bool> reckoning)
    {
        s_reckoning = reckoning;
        if (Target() is not { } target)
        {
            context.Log("reckoning clock target missing in this game: reckonings time out 4 hours after they arrive");
            return;
        }

        context.Harmony.Patch(target, prefix: new HarmonyMethod(typeof(ReckoningClock), nameof(StepPrefix)));
    }

    /// <summary>
    /// The assault step to patch, or null.
    /// </summary>
    public static MethodInfo? Target() => AccessTools.Method(typeof(PopulationSystem), Step,
        [typeof(World), typeof(WarManager), typeof(CampaignData), typeof(CampaignInstance), typeof(CampaignTown), typeof(double), typeof(double)]);

    // Harmony binds a patch's parameters by the original's names.
#pragma warning disable IDE1006

    /// <summary>
    /// Before the assault step of a reckoning: notes its first fight and hands on the hours its own limit gives.
    /// </summary>
    static void StepPrefix(World world, CampaignData c, CampaignInstance inst, ref double hours, double now)
    {
        if (c.Key != CampaignKey.AssaultTown || !s_reckoning(inst.CampaignId, inst.Target.PlayerTown)) return;

        if (!Fights.TryGetValue(inst, out var fight) && Fighting(world, inst)) Fights.Add(inst, fight = new StrongBox<double>(now));
        hours = Seen(hours, fight is null ? null : now - fight.Value);
    }

#pragma warning restore IDE1006

    /// <summary>
    /// Whether any raider of the campaign is in a fight.
    /// </summary>
    static bool Fighting(World world, CampaignInstance inst) => inst.Platoons.Any(id =>
        world.Platoons.Find(id) is { State: PlatoonState.Loaded } p && world.Squads.Find(p.SquadId) is { } squad
        && squad.Members.Any(m => world.Characters.TryResolveNext(m, out int s) && world.Characters.Cold(s) is { InCombat: true }));

    #endregion
}
