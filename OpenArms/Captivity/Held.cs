using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// One enslaved player character this step: its lasting id, its record, where it stands and its owner faction's index.
/// </summary>
/// <param name="Id">Its lasting id.</param>
/// <param name="Captive">Its record.</param>
/// <param name="Who">The character.</param>
/// <param name="Owner">The owner faction's index.</param>
public readonly record struct Held(ulong Id, PlayerCaptive Captive, Found Who, int Owner);

/// <summary>
/// A day out of the cage under guard, as it goes (not saved: after a load the day picks up from its step).
/// </summary>
public sealed class Outing
{
    /// <summary>
    /// The owner's other slaves taken along.
    /// </summary>
    public List<CharacterId> Slaves { get; } = [];

    /// <summary>
    /// The machine the slaves work, or null for the rubbish round.
    /// </summary>
    public string? Site { get; set; }

    /// <summary>
    /// The units of the dig's ore the player held as it started; -1 before.
    /// </summary>
    public int Baseline { get; set; } = -1;

    /// <summary>
    /// The guard's stop on the rubbish round.
    /// </summary>
    public int Stop { get; set; }

    /// <summary>
    /// The game hour of the next order.
    /// </summary>
    public double Next { get; set; }

    /// <summary>
    /// The game hour the step began.
    /// </summary>
    public double Began { get; set; } = double.NaN;

    /// <summary>
    /// Whether the step's opening is done (its lines queued, its orders given).
    /// </summary>
    public bool Opened { get; set; }

    /// <summary>
    /// Whether the guards are marching the slaves back to their cells.
    /// </summary>
    public bool Returning { get; set; }

    /// <summary>
    /// Starts a new step.
    /// </summary>
    public void Begin(double now)
    {
        Began = now;
        Opened = false;
        Next = now;
        Stop = 0;
    }
}
