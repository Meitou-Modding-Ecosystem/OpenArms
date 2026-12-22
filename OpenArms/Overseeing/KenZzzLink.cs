using System.Reflection;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// KenZzz's readings of a character (docs/open-arms.md "With KenZzz"): its stamina, whether Auto-Sleep wants it in bed now and whether Auto-Sleep sent
/// it there. Found by reflection on <see cref="ApiType"/>, never through an assembly reference, so Open Arms runs with or without KenZzz in either
/// load order.
/// </summary>
/// <param name="stamina">The character's stamina, 0 to 100; null when KenZzz does not track it.</param>
/// <param name="wantsInBed">Whether Auto-Sleep wants the character in bed now.</param>
/// <param name="sentToBed">Whether Auto-Sleep sent the character to bed: on its way there or lying in it.</param>
public sealed class KenZzzLink(Func<World, CharacterId, float?> stamina, Func<World, CharacterId, bool> wantsInBed,
    Func<World, CharacterId, bool> sentToBed)
{
    /// <summary>
    /// KenZzz's static API type (KenZzz 0.15.0 on).
    /// </summary>
    public const string ApiType = "KenZzz.KenZzzApi";

    /// <summary>
    /// The link found last, kept once found.
    /// </summary>
    static KenZzzLink? s_found;

    /// <summary>
    /// The number of loaded assemblies at the last search that found none, so a search runs again only once another assembly loads.
    /// </summary>
    static int s_searchedAt = -1;

    /// <summary>
    /// The link to the loaded KenZzz, or null when KenZzz (0.15.0 or newer) is not loaded.
    /// </summary>
    public static KenZzzLink? Loaded
    {
        get
        {
            if (s_found is not null) return s_found;

            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            if (assemblies.Length == s_searchedAt) return null;

            s_searchedAt = assemblies.Length;
            s_found = Find(assemblies);
            return s_found;
        }
    }

    /// <summary>
    /// The link to the KenZzz API in <paramref name="assemblies"/>, or null when none has it with all three readings.
    /// </summary>
    public static KenZzzLink? Find(IEnumerable<Assembly> assemblies)
    {
        foreach (var assembly in assemblies)
        {
            if (assembly.IsDynamic || assembly.GetType(ApiType, throwOnError: false) is not { } api) continue;
            if (Link(api) is { } link) return link;
        }

        return null;
    }

    /// <summary>
    /// The link over <paramref name="api"/>'s readings, or null when one is missing or of another shape.
    /// </summary>
    public static KenZzzLink? Link(Type api)
    {
        var stamina = Reading<float?>(api, "Stamina");
        var wants = Reading<bool>(api, "WantsInBed");
        var sent = Reading<bool>(api, "SentToBed");
        return stamina is null || wants is null || sent is null ? null : new KenZzzLink(stamina, wants, sent);
    }

    /// <summary>
    /// The public static method <paramref name="name"/>(World, CharacterId) of <paramref name="api"/> answering <typeparamref name="T"/>, or null.
    /// </summary>
    static Func<World, CharacterId, T>? Reading<T>(Type api, string name)
    {
        var method = api.GetMethod(name, BindingFlags.Public | BindingFlags.Static, [typeof(World), typeof(CharacterId)]);
        return method?.ReturnType == typeof(T) ? method.CreateDelegate<Func<World, CharacterId, T>>() : null;
    }

    /// <summary>
    /// The stamina of <paramref name="who"/>, 0 to 100; null when KenZzz does not track it.
    /// </summary>
    public float? Stamina(World world, CharacterId who) => stamina(world, who);

    /// <summary>
    /// Whether Auto-Sleep wants <paramref name="who"/> in bed now (its faction's option, Sleep by Day and Sleep at Night).
    /// </summary>
    public bool WantsInBed(World world, CharacterId who) => wantsInBed(world, who);

    /// <summary>
    /// Whether Auto-Sleep sent <paramref name="who"/> to bed and it is on its way or lying there.
    /// </summary>
    public bool SentToBed(World world, CharacterId who) => sentToBed(world, who);
}
