using System.Collections.Frozen;
using Meitou.Simulation;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Overseeing;
using OpenArms.Slavery;

namespace OpenArms.Network;

/// <summary>
/// Publishes <see cref="OpenArmsView"/> with each snapshot from what the mod's systems worked out last (docs/open-arms.md "Multiplayer"). The
/// systems replace each part whole when it changes, so a part that is the same object as last time is handed over again and the view itself is
/// kept while nothing changed.
/// </summary>
public sealed class ViewSource(Func<CaptiveSystem?> captives, Func<CaptivitySystem?> captivity, Func<CaptureSystem?> capture,
    Func<OverseerSystem?> overseers) : ISnapshotSource
{
    /// <summary>
    /// The view published last.
    /// </summary>
    OpenArmsView _last = OpenArmsView.Empty;

    public object? Publish(World world)
    {
        var next = Build();
        if (!Same(next, _last)) _last = next;
        return _last;
    }

    /// <summary>
    /// The view from the systems now, with the leaders copied only when they changed.
    /// </summary>
    OpenArmsView Build()
    {
        var desks = overseers();
        var c = captives();
        return new OpenArmsView
        {
            Readings = c?.Readings ?? OpenArmsView.Empty.Readings,
            Slaves = c?.Slaves ?? OpenArmsView.Empty.Slaves,
            Captivity = captivity()?.View ?? CaptivityView.Empty,
            Capture = capture()?.View ?? CaptureView.Empty,
            Desks = desks?.Views ?? OpenArmsView.Empty.Desks,
            Assigned = desks?.Assigned ?? OpenArmsView.Empty.Assigned,
            CaravanLeaders = Leaders(desks?.CaravanLeaders),
            Poles = desks?.Poles ?? OpenArmsView.Empty.Poles,
            Errands = desks?.Errands ?? CaravanErrands.Empty,
            Homes = desks?.Homes ?? OpenArmsView.Empty.Homes,
        };
    }

    /// <summary>
    /// The caravan leaders: last time's set while they are the same, else a frozen copy (the overseers' system keeps them in a live table).
    /// </summary>
    IReadOnlySet<CharacterId> Leaders(IEnumerable<CharacterId>? leaders)
    {
        if (leaders is null) return OpenArmsView.Empty.CaravanLeaders;

        var now = leaders.ToList();
        return now.Count == _last.CaravanLeaders.Count && now.All(_last.CaravanLeaders.Contains) ? _last.CaravanLeaders : now.ToFrozenSet();
    }

    /// <summary>
    /// Whether every part of <paramref name="a"/> is the same object as in <paramref name="b"/>.
    /// </summary>
    public static bool Same(OpenArmsView a, OpenArmsView b) =>
        ReferenceEquals(a.Readings, b.Readings) && ReferenceEquals(a.Slaves, b.Slaves) && ReferenceEquals(a.Captivity, b.Captivity)
        && ReferenceEquals(a.Capture, b.Capture) && ReferenceEquals(a.Desks, b.Desks) && ReferenceEquals(a.Assigned, b.Assigned)
        && ReferenceEquals(a.CaravanLeaders, b.CaravanLeaders) && ReferenceEquals(a.Poles, b.Poles) && ReferenceEquals(a.Errands, b.Errands)
        && ReferenceEquals(a.Homes, b.Homes);
}

/// <summary>
/// The view the interface reads (docs/open-arms.md "Multiplayer"): taken from the shown snapshot once a frame, on the host and on a joined player's
/// game alike.
/// </summary>
public sealed class ViewFeed
{
    /// <summary>
    /// The view of the snapshot shown now (<see cref="OpenArmsView.Empty"/> before a world runs).
    /// </summary>
    public OpenArmsView Current { get; private set; } = OpenArmsView.Empty;

    /// <summary>
    /// Takes the view out of <paramref name="snapshot"/>.
    /// </summary>
    public void Take(WorldSnapshot? snapshot) => Current = snapshot?.Extra<OpenArmsView>() ?? OpenArmsView.Empty;
}
