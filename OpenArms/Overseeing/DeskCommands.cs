using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;

namespace OpenArms.Overseeing;

/// <summary>
/// Adds a cage or pole to a desk.
/// </summary>
public sealed record AddPenCommand(string Desk, string Cage) : SimCommand;

/// <summary>
/// Takes a cage or pole off a desk.
/// </summary>
public sealed record RemovePenCommand(string Desk, string Cage) : SimCommand;

/// <summary>
/// Names a pen; empty for the cage's own name.
/// </summary>
public sealed record RenamePenCommand(string Desk, string Cage, string Name) : SimCommand;

/// <summary>
/// Sets a pen's work hours.
/// </summary>
public sealed record SetHoursCommand(string Desk, string Cage, int Start, int Stop) : SimCommand;

/// <summary>
/// Sets a pen's primary work (a building site id; null for none).
/// </summary>
public sealed record SetWorkCommand(string Desk, string Cage, string? Site) : SimCommand;

/// <summary>
/// Sets what a pen's slave does with the overseer's caravan.
/// </summary>
public sealed record SetCaravanCommand(string Desk, string Cage, CaravanKind Kind) : SimCommand;

/// <summary>
/// Picks the town a desk's trips for a dealing mission go to (a town key, <see cref="DealerTowns.KeyOf"/>; null for the default).
/// </summary>
public sealed record SetTownCommand(string Desk, Mission Mission, string? Town) : SimCommand;

/// <summary>
/// Sets a pen's auto-work: the workplaces its slave falls back to, in order, and whether it tries them best skill first.
/// </summary>
public sealed record SetAutoWorkCommand(string Desk, string Cage, IReadOnlyList<string> Sites, bool BySkill) : SimCommand;

/// <summary>
/// A workplace's Enable or Disable Slave Work: adds it to the end of the auto-work list of every pen whose desk's base it is in, or takes it off
/// every such list.
/// </summary>
public sealed record SlaveWorkCommand(string Site, bool Enable) : SimCommand;

/// <summary>
/// Gives the first selected player character the overseer job, or a mission's, at a desk (one overseer per desk).
/// </summary>
/// <param name="Desk">The desk's site id.</param>
/// <param name="Type">The job: <see cref="OverseerJob.Type"/> or a mission's (<see cref="Missions.Jobs"/>).</param>
public sealed record AssignOverseerCommand(string Desk, TaskType Type) : SimCommand;

/// <summary>
/// Sets a pen's ration.
/// </summary>
/// <param name="Desk">The desk's site id.</param>
/// <param name="Cage">The pen's cage.</param>
/// <param name="Ration">The ration.</param>
public sealed record SetRationCommand(string Desk, string Cage, Ration Ration) : SimCommand;

/// <summary>
/// Sends a pen's slave with the overseer's caravan, or calls it home.
/// </summary>
public sealed record SetFollowsCommand(string Desk, string Cage, bool Follows) : SimCommand;

/// <summary>
/// The player sets whether the overseer auto-shackles the captive in a pen's cage.
/// </summary>
/// <param name="Desk">The desk's site id.</param>
/// <param name="Cage">The pen's cage.</param>
/// <param name="Irons">Whether it does.</param>
public sealed record SetIronsCommand(string Desk, string Cage, bool Irons) : SimCommand;

/// <summary>
/// Puts the caravan's slave nearest a travel pole on it.
/// </summary>
public sealed record PoleCommand(string Site) : SimCommand;

/// <summary>
/// Takes the caravan's slave off a travel pole.
/// </summary>
public sealed record UnpoleCommand(string Site) : SimCommand;

/// <summary>
/// Sends an overseer leading a caravan to work a site with its slaves.
/// </summary>
public sealed record AssignSlavesCommand(string Site, CharacterId Overseer) : SimCommand;

/// <summary>
/// The F10 row asks an overseer with a mission to set out now (<see cref="TripDebug"/>).
/// </summary>
/// <param name="Overseer">The overseer.</param>
public sealed record StartTripCommand(CharacterId Overseer) : SimCommand;
