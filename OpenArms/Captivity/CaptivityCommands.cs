using Meitou.Simulation;

namespace OpenArms.Captivity;

/// <summary>
/// An enslaved player character asks a guard one of the small talk questions (<see cref="CaptivityLines.Questions"/>).
/// </summary>
public sealed record AskGuardCommand(CharacterId Player, CharacterId Guard, int Question) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character offers a guard a small bribe for one unlock tonight.
/// </summary>
public sealed record BribeCommand(CharacterId Player, CharacterId Guard, Unlock Unlock) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character at full standing asks a guard to fetch the master.
/// </summary>
public sealed record AskMasterCommand(CharacterId Player, CharacterId Guard) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character thanks the master who came to free it: the master frees it.
/// </summary>
public sealed record ThankMasterCommand(CharacterId Player, CharacterId Master) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character searches a container for something useful.
/// </summary>
public sealed record ScroungeCommand(CharacterId Player, string Container) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character talks with a fellow slave.
/// </summary>
public sealed record TalkSlaveCommand(CharacterId Player, CharacterId Slave) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character asks a fellow slave to rise with it.
/// </summary>
public sealed record WhisperCommand(CharacterId Player, CharacterId Slave) : SimCommand, IPausedCommand;

/// <summary>
/// An enslaved player character tells a fellow slave who agreed the hour of the revolt (<see cref="CaptivityLines.Hours"/>).
/// </summary>
public sealed record SetHourCommand(CharacterId Player, CharacterId Slave, int Choice) : SimCommand, IPausedCommand;

/// <summary>
/// The player takes a slave who escaped with it into its squad.
/// </summary>
public sealed record TakeRunawayCommand(CharacterId Player, CharacterId Slave) : SimCommand, IPausedCommand;
