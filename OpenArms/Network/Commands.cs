using Meitou.Data.Gameplay.Ai;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;
using OpenArms.Captivity;
using OpenArms.Capturing;
using OpenArms.Overseeing;

namespace OpenArms.Network;

/// <summary>
/// Open Arms' commands across machines (docs/open-arms.md "Multiplayer"): each command type's codec and the check a server runs on one a joined
/// player sends. A player may change only their own faction's desks, cages and poles, and order only their own faction's characters.
/// </summary>
public static class Commands
{
    /// <summary>
    /// Registers every command type of the mod.
    /// </summary>
    public static void Register(ModContext context) => Register(new ContextSink(context));

    /// <summary>
    /// Hands every command type of the mod to <paramref name="sink"/>.
    /// </summary>
    public static void Register(ICommandSink sink)
    {
        Desks(sink);
        Caravans(sink);
        Captivity(sink);
        Capture(sink);
    }

    #region Desks

    /// <summary>
    /// The overseer desk window's commands: each names a desk the sender's faction owns.
    /// </summary>
    static void Desks(ICommandSink sink)
    {
        sink.Add("add-pen", Codec<AddPenCommand>.Of(static (w, c) => Pen(w, c.Desk, c.Cage),
            static (r, t) => new AddPenCommand(r.ReadString(), r.ReadString()) { Tick = t }), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("remove-pen", Codec<RemovePenCommand>.Of(static (w, c) => Pen(w, c.Desk, c.Cage),
            static (r, t) => new RemovePenCommand(r.ReadString(), r.ReadString()) { Tick = t }), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("rename-pen", Codec<RenamePenCommand>.Of(WriteRename, ReadRename), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-hours", Codec<SetHoursCommand>.Of(WriteHours, ReadHours), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-work", Codec<SetWorkCommand>.Of(WriteWork, ReadWork), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-caravan", Codec<SetCaravanCommand>.Of(static (w, c) =>
        {
            Pen(w, c.Desk, c.Cage);
            w.Write((byte)c.Kind);
        }, static (r, t) => new SetCaravanCommand(r.ReadString(), r.ReadString(), (CaravanKind)r.ReadByte()) { Tick = t }),
            static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-town", Codec<SetTownCommand>.Of(static (w, c) =>
        {
            w.Write(c.Desk);
            w.Write((byte)c.Mission);
            w.WriteMaybe(c.Town);
        }, static (r, t) => new SetTownCommand(r.ReadString(), (Mission)r.ReadByte(), r.ReadMaybe()) { Tick = t }), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-auto-work", Codec<SetAutoWorkCommand>.Of(WriteAutoWork, ReadAutoWork), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("slave-work", Codec<SlaveWorkCommand>.Of(static (w, c) =>
        {
            w.Write(c.Site);
            w.Write(c.Enable);
        }, static (r, t) => new SlaveWorkCommand(r.ReadString(), r.ReadBoolean()) { Tick = t }), static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("assign-overseer", Codec<AssignOverseerCommand>.Of(WriteAssignOverseer, ReadAssignOverseer), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-ration", Codec<SetRationCommand>.Of(WriteRation, ReadRation), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-follows", Codec<SetFollowsCommand>.Of(WriteFollows, ReadFollows), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("set-irons", Codec<SetIronsCommand>.Of(WriteIrons, ReadIrons), static (world, c) => OwnsSite(world, c, c.Desk));
        sink.Add("take-offered-job", Codec<TakeOfferedJobCommand>.Of(WriteOffered, ReadOffered), static (world, c) => OwnsSite(world, c, c.Site));
    }

    static void WriteAssignOverseer(BinaryWriter w, AssignOverseerCommand c)
    {
        w.Write(c.Desk);
        w.Write((int)c.Type);
    }

    static AssignOverseerCommand ReadAssignOverseer(BinaryReader r, long tick) => new(r.ReadString(), (TaskType)r.ReadInt32()) { Tick = tick };

    static void WriteOffered(BinaryWriter w, TakeOfferedJobCommand c)
    {
        w.Write((int)c.Type);
        w.Write(c.Site);
    }

    static TakeOfferedJobCommand ReadOffered(BinaryReader r, long tick) => new((TaskType)r.ReadInt32(), r.ReadString()) { Tick = tick };

    static void Pen(BinaryWriter w, string desk, string cage)
    {
        w.Write(desk);
        w.Write(cage);
    }

    static void WriteRename(BinaryWriter w, RenamePenCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.Write(c.Name);
    }

    static RenamePenCommand ReadRename(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadString()) { Tick = tick };

    static void WriteHours(BinaryWriter w, SetHoursCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.Write(c.Start);
        w.Write(c.Stop);
    }

    static SetHoursCommand ReadHours(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadInt32(), r.ReadInt32()) { Tick = tick };

    static void WriteWork(BinaryWriter w, SetWorkCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.WriteMaybe(c.Site);
    }

    static SetWorkCommand ReadWork(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadMaybe()) { Tick = tick };

    static void WriteAutoWork(BinaryWriter w, SetAutoWorkCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.WriteList(c.Sites, static (w, s) => w.Write(s));
        w.Write(c.BySkill);
    }

    static SetAutoWorkCommand ReadAutoWork(BinaryReader r, long tick) =>
        new(r.ReadString(), r.ReadString(), r.ReadList(static r => r.ReadString()), r.ReadBoolean()) { Tick = tick };

    static void WriteRation(BinaryWriter w, SetRationCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.Write((byte)c.Ration);
    }

    static SetRationCommand ReadRation(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), (Ration)r.ReadByte()) { Tick = tick };

    static void WriteFollows(BinaryWriter w, SetFollowsCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.Write(c.Follows);
    }

    static SetFollowsCommand ReadFollows(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadBoolean()) { Tick = tick };

    static void WriteIrons(BinaryWriter w, SetIronsCommand c)
    {
        Pen(w, c.Desk, c.Cage);
        w.Write(c.Irons);
    }

    static SetIronsCommand ReadIrons(BinaryReader r, long tick) => new(r.ReadString(), r.ReadString(), r.ReadBoolean()) { Tick = tick };

    #endregion

    #region Caravans

    /// <summary>
    /// The travel pole's and the machine's buttons and the trip debug row: a pole the sender's faction owns, an overseer of theirs.
    /// </summary>
    static void Caravans(ICommandSink sink)
    {
        sink.Add("pole", Codec<PoleCommand>.Of(static (w, c) => w.Write(c.Site), static (r, t) => new PoleCommand(r.ReadString()) { Tick = t }),
            static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("unpole", Codec<UnpoleCommand>.Of(static (w, c) => w.Write(c.Site),
            static (r, t) => new UnpoleCommand(r.ReadString()) { Tick = t }), static (world, c) => OwnsSite(world, c, c.Site));
        sink.Add("assign-slaves", Codec<AssignSlavesCommand>.Of(WriteAssign, ReadAssign), static (world, c) => Orders(world, c, c.Overseer));
        sink.Add("start-trip", Codec<StartTripCommand>.Of(static (w, c) => w.Write(c.Overseer),
            static (r, t) => new StartTripCommand(r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Overseer));
    }

    static void WriteAssign(BinaryWriter w, AssignSlavesCommand c)
    {
        w.Write(c.Site);
        w.Write(c.Overseer);
    }

    static AssignSlavesCommand ReadAssign(BinaryReader r, long tick) => new(r.ReadString(), r.ReadId()) { Tick = tick };

    #endregion

    #region Captivity

    /// <summary>
    /// Playing as a slave: each command names the sender's own enslaved character.
    /// </summary>
    static void Captivity(ICommandSink sink)
    {
        sink.Add("ask-guard", Codec<AskGuardCommand>.Of(WriteAsk, ReadAsk), static (world, c) => Orders(world, c, c.Player));
        sink.Add("bribe", Codec<BribeCommand>.Of(WriteBribe, ReadBribe), static (world, c) => Orders(world, c, c.Player));
        sink.Add("ask-master", Codec<AskMasterCommand>.Of(static (w, c) => Pair(w, c.Player, c.Guard),
            static (r, t) => new AskMasterCommand(r.ReadId(), r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Player));
        sink.Add("thank-master", Codec<ThankMasterCommand>.Of(static (w, c) => Pair(w, c.Player, c.Master),
            static (r, t) => new ThankMasterCommand(r.ReadId(), r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Player));
        sink.Add("scrounge", Codec<ScroungeCommand>.Of(WriteScrounge, ReadScrounge), static (world, c) => Orders(world, c, c.Player));
        sink.Add("talk-slave", Codec<TalkSlaveCommand>.Of(static (w, c) => Pair(w, c.Player, c.Slave),
            static (r, t) => new TalkSlaveCommand(r.ReadId(), r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Player));
        sink.Add("whisper", Codec<WhisperCommand>.Of(static (w, c) => Pair(w, c.Player, c.Slave),
            static (r, t) => new WhisperCommand(r.ReadId(), r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Player));
        sink.Add("set-hour", Codec<SetHourCommand>.Of(WriteHour, ReadHour), static (world, c) => Orders(world, c, c.Player));
        sink.Add("take-runaway", Codec<TakeRunawayCommand>.Of(static (w, c) => Pair(w, c.Player, c.Slave),
            static (r, t) => new TakeRunawayCommand(r.ReadId(), r.ReadId()) { Tick = t }), static (world, c) => Orders(world, c, c.Player));
    }

    static void Pair(BinaryWriter w, CharacterId a, CharacterId b)
    {
        w.Write(a);
        w.Write(b);
    }

    static void WriteAsk(BinaryWriter w, AskGuardCommand c)
    {
        Pair(w, c.Player, c.Guard);
        w.Write(c.Question);
    }

    static AskGuardCommand ReadAsk(BinaryReader r, long tick) => new(r.ReadId(), r.ReadId(), r.ReadInt32()) { Tick = tick };

    static void WriteBribe(BinaryWriter w, BribeCommand c)
    {
        Pair(w, c.Player, c.Guard);
        w.Write((byte)c.Unlock);
    }

    static BribeCommand ReadBribe(BinaryReader r, long tick) => new(r.ReadId(), r.ReadId(), (Unlock)r.ReadByte()) { Tick = tick };

    static void WriteScrounge(BinaryWriter w, ScroungeCommand c)
    {
        w.Write(c.Player);
        w.Write(c.Container);
    }

    static ScroungeCommand ReadScrounge(BinaryReader r, long tick) => new(r.ReadId(), r.ReadString()) { Tick = tick };

    static void WriteHour(BinaryWriter w, SetHourCommand c)
    {
        Pair(w, c.Player, c.Slave);
        w.Write(c.Choice);
    }

    static SetHourCommand ReadHour(BinaryReader r, long tick) => new(r.ReadId(), r.ReadId(), r.ReadInt32()) { Tick = tick };

    #endregion

    #region Capture

    /// <summary>
    /// The Capture menu rows: every character named is the sender's.
    /// </summary>
    static void Capture(ICommandSink sink)
    {
        sink.Add("capture", Codec<CaptureCommand>.Of(WriteCapture, ReadCapture), static (world, c) => OrdersAll(world, c, c.Characters));
        sink.Add("take-out", Codec<TakeOutCommand>.Of(WriteTakeOut, ReadTakeOut), static (world, c) => OrdersAll(world, c, c.Characters));
        sink.Add("return-to-cage", Codec<ReturnToCageCommand>.Of(WriteReturn, ReadReturn), static (world, c) => OrdersAll(world, c, c.Characters));
    }

    static void WriteReturn(BinaryWriter w, ReturnToCageCommand c)
    {
        w.WriteList(c.Characters, static (w, id) => w.Write(id));
        w.Write(c.Slave);
        w.Write(c.Shift);
    }

    static ReturnToCageCommand ReadReturn(BinaryReader r, long tick) => new(r.ReadList(static r => r.ReadId()), r.ReadId(), r.ReadBoolean()) { Tick = tick };

    static void WriteCapture(BinaryWriter w, CaptureCommand c)
    {
        w.WriteList(c.Characters, static (w, id) => w.Write(id));
        w.Write(c.Target);
        w.Write(c.Shift);
        w.WriteMaybe(c.Site);
    }

    static CaptureCommand ReadCapture(BinaryReader r, long tick) =>
        new(r.ReadList(static r => r.ReadId()), r.ReadId(), r.ReadBoolean(), r.ReadMaybe()) { Tick = tick };

    static void WriteTakeOut(BinaryWriter w, TakeOutCommand c)
    {
        w.WriteList(c.Characters, static (w, id) => w.Write(id));
        w.Write(c.Prisoner);
        w.WriteMaybe(c.Site);
    }

    static TakeOutCommand ReadTakeOut(BinaryReader r, long tick) => new(r.ReadList(static r => r.ReadId()), r.ReadId(), r.ReadMaybe()) { Tick = tick };

    #endregion

    #region Checks

    /// <summary>
    /// The faction of the seat <paramref name="command"/> came from, or -1.
    /// </summary>
    public static int SeatFaction(World world, SimCommand command) =>
        world.Players.SeatOf(command) is { Faction.Index: >= 0 and var faction } ? faction : -1;

    /// <summary>
    /// Whether the building <paramref name="site"/> belongs to the sender's faction.
    /// </summary>
    public static bool OwnsSite(World world, SimCommand command, string site) =>
        SeatFaction(world, command) is >= 0 and var faction && world.Buildings.Find(site) is { } building && building.Owner == faction;

    /// <summary>
    /// Whether <paramref name="character"/> is of the sender's faction.
    /// </summary>
    public static bool Orders(World world, SimCommand command, CharacterId character) =>
        SeatFaction(world, command) is >= 0 and var faction && world.Characters.TryResolveNext(character, out int slot)
        && world.Characters.Cold(slot) is { } cold && cold.Faction == faction;

    /// <summary>
    /// Whether every one of <paramref name="characters"/> is of the sender's faction (and there is one).
    /// </summary>
    public static bool OrdersAll(World world, SimCommand command, IReadOnlyList<CharacterId> characters) =>
        characters.Count is > 0 and <= MaxCharacters && characters.All(c => Orders(world, command, c));

    /// <summary>
    /// The most characters one command may name: more than any squad.
    /// </summary>
    public const int MaxCharacters = 256;

    #endregion
}

/// <summary>
/// Where the mod's command types go: the mod's context in the game, a list in the tests.
/// </summary>
public interface ICommandSink
{
    /// <summary>
    /// Takes the command type <typeparamref name="T"/> by <paramref name="name"/>, with its codec and its check.
    /// </summary>
    void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand;
}

/// <summary>
/// Registers command types with the mod's context.
/// </summary>
sealed class ContextSink(ModContext context) : ICommandSink
{
    public void Add<T>(string name, ICommandCodec<T> codec, Func<World, T, bool> allow) where T : SimCommand =>
        context.RegisterCommand(name, codec, allow);
}

/// <summary>
/// A command codec from a writer and a reader.
/// </summary>
public sealed class Codec<T>(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) : ICommandCodec<T> where T : SimCommand
{
    /// <summary>
    /// The codec of <paramref name="write"/> and <paramref name="read"/>.
    /// </summary>
    public static Codec<T> Of(Action<BinaryWriter, T> write, Func<BinaryReader, long, T> read) => new(write, read);

    public void Write(BinaryWriter writer, T command) => write(writer, command);

    public T Read(BinaryReader reader, long tick) => read(reader, tick);
}
