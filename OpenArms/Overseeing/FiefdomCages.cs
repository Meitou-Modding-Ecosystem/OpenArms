using System.Reflection;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// Hands every cage and pole a desk runs off from Fiefdom (docs/open-arms.md "Overseer desk"): one cage filter given to Fiefdom's
/// <c>FiefdomApi.RegisterCageFilter</c>, by reflection (Open Arms doesn't build against Fiefdom), refuses them, so its guards, jailors, stewards and
/// porters leave them alone and keep to the cages no desk runs. The filter reads the desks live, so a cage leaves Fiefdom as soon as a desk picks
/// it and comes back when it is taken off. A Fiefdom without the hook changes nothing; <see cref="CageGuard"/> still keeps kept cages.
/// </summary>
public static class FiefdomCages
{
    /// <summary>
    /// The filter's id in Fiefdom.
    /// </summary>
    public const string Id = "open.arms";

    /// <summary>
    /// Fiefdom's call that takes a cage filter.
    /// </summary>
    public const string RegisterCall = "RegisterCageFilter";

    /// <summary>
    /// Whether Fiefdom may use <paramref name="cage"/>: no desk runs it.
    /// </summary>
    public static bool Allows(IReadOnlySet<string> run, string cage) => !run.Contains(cage);

    /// <summary>
    /// Gives Fiefdom's loaded API the filter over the cages <paramref name="run"/> names. False when Fiefdom isn't loaded, has no such call or
    /// refuses.
    /// </summary>
    public static bool Register(Func<IReadOnlySet<string>> run) => Register(Api(), run);

    /// <summary>
    /// Gives <paramref name="api"/>'s <see cref="RegisterCall"/> the filter over the cages <paramref name="run"/> names.
    /// </summary>
    public static bool Register(Type? api, Func<IReadOnlySet<string>> run)
    {
        var register = api?.GetMethod(RegisterCall, BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(Func<World, string, bool>)]);
        if (register is null) return false;

        Func<World, string, bool> allows = (_, cage) => Allows(run(), cage);
        try
        {
            return register.Invoke(null, [Id, allows]) is not false;
        }
        catch (Exception e) when (e is TargetInvocationException or ArgumentException or MemberAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Fiefdom's API type, if Fiefdom is loaded.
    /// </summary>
    static Type? Api() =>
        AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Fiefdom")?.GetType("Fiefdom.FiefdomApi");
}
