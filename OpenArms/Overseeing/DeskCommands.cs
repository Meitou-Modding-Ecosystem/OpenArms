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
/// Sets one of a pen's workplaces (a building site id; null for none).
/// </summary>
public sealed record SetWorkCommand(string Desk, string Cage, int Index, string? Site) : SimCommand;

/// <summary>
/// Gives the selected player characters the overseer job at a desk (one overseer per desk).
/// </summary>
public sealed record AssignOverseerCommand(string Desk) : SimCommand;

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
/// The player sets whether the overseer puts leg irons on the captive in a pen's cage.
/// </summary>
/// <param name="Desk">The desk's site id.</param>
/// <param name="Cage">The pen's cage.</param>
/// <param name="Irons">Whether it does.</param>
public sealed record SetIronsCommand(string Desk, string Cage, bool Irons) : SimCommand;

/// <summary>
/// The player sets whether a rent mission lends a pen's slave.
/// </summary>
/// <param name="Desk">The desk's site id.</param>
/// <param name="Cage">The pen's cage.</param>
/// <param name="Rent">Whether it does.</param>
public sealed record SetRentCommand(string Desk, string Cage, bool Rent) : SimCommand;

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
