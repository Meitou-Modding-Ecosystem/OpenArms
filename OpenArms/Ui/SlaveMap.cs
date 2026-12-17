using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;
using Meitou.Simulation;
using OpenArms.Slavery;

namespace OpenArms.Ui;

/// <summary>
/// The player's slaves on the world map (docs/open-arms.md "Slaves on the map"): a yellow character dot at each one in the world, so a caravan's
/// slaves can be found. The game draws only the player's own characters, and a slave keeps its own faction.
/// </summary>
/// <param name="system">The captives' system of the running world, which publishes the player's slaves.</param>
public sealed class SlaveMap(Func<CaptiveSystem?> system, Func<IReadOnlyDictionary<CharacterId, string>?>? loans = null) : IUiExtension
{
    /// <summary>
    /// The extension's id: apart from the mod's other extensions.
    /// </summary>
    public const string ExtensionId = OpenArmsMod.Id + ".map";

    /// <summary>
    /// The dot's tint: yellow, a colour the map uses for nothing else.
    /// </summary>
    public static readonly Vector4 Colour = new(1f, 0.84f, 0.18f, 1);

    /// <summary>
    /// The map's character image group, which the game draws the player's characters with.
    /// </summary>
    public const string Group = "Character";

    /// <summary>
    /// The first zoom level the dots show at: the game's characters are hidden at the whole-map level too.
    /// </summary>
    public const int FromLevel = 1;

    /// <summary>
    /// The size against the group's image that matches the game's character dots: the map draws a mod's marker at 0.85 of a place's size from
    /// zoom level 1, a character at its full size.
    /// </summary>
    public const float Scale = 1 / 0.85f;

    /// <summary>
    /// The dot's tooltip.
    /// </summary>
    public static readonly string Tooltip = ModText.Mark("Slave");

    public string Id => ExtensionId;

    public void Register(UiRegistration registration) => registration.AddMapMarkers(Markers);

    /// <summary>
    /// A dot at each of the player's slaves in the snapshot the map is drawn from.
    /// </summary>
    IEnumerable<UiMapMarker> Markers(UiMapContext context) =>
        system() is { } captives ? Markers(context.Snapshot.Characters, captives.Slaves, loans?.Invoke()) : [];

    /// <summary>
    /// A dot at each character of <paramref name="characters"/> that is one of <paramref name="slaves"/> and not the player's own (the game draws
    /// those already).
    /// </summary>
    public static IEnumerable<UiMapMarker> Markers(IEnumerable<CharacterSnapshot> characters, IReadOnlySet<CharacterId> slaves,
        IReadOnlyDictionary<CharacterId, string>? loans = null) =>
        slaves.Count == 0 ? [] : characters
            .Where(c => !c.IsPlayer && slaves.Contains(c.Id))
            .Select(c => Marker(c, loans));

    /// <summary>
    /// A slave's marker: <see cref="Tooltip"/>, and for one on loan whom it is lent to and until when.
    /// </summary>
    static UiMapMarker Marker(CharacterSnapshot c, IReadOnlyDictionary<CharacterId, string>? loans)
    {
        string tip = loans is not null && loans.TryGetValue(c.Id, out var loan) ? Tooltip + ". " + loan : Tooltip;
        return new UiMapMarker(new Vector2(c.Position.X, c.Position.Z), Group, Colour, Tooltip: tip, FromLevel: FromLevel, Scale: Scale);
    }
}
