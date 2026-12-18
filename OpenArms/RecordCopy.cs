using GutenStructure.Localisation;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace OpenArms;

/// <summary>
/// New records made as copies of merged ones, so a copy keeps whatever look, links and parts any mod gave the original.
/// </summary>
public static class RecordCopy
{
    /// <summary>
    /// A new record (as a mod file adds one) with every field, link and part of <paramref name="from"/>, under its own id and name.
    /// </summary>
    public static FcsRecord Of(GameRecord from, string id, string name)
    {
        var record = new FcsRecord { StringId = id, Flags = 0x10, Name = ModText.Get(name), RecordType = from.Type };
        Fields(from, record);

        foreach (string list in from.ReferenceLists) record.References[list] = [.. from.GetReferences(list).Select(Link)];
        foreach (var instance in from.Instances.Values.Where(i => !i.IsCleared)) record.Instances.Add(Part(instance));
        return record;
    }

    /// <summary>
    /// Copies every field of a merged record but its links.
    /// </summary>
    static void Fields(GameRecord from, FcsRecord to)
    {
        foreach (var (key, value) in from.Bools) to.Bools[key] = value;
        foreach (var (key, value) in from.Floats) to.Floats[key] = value;
        foreach (var (key, value) in from.Ints) to.Ints[key] = value;
        foreach (var (key, value) in from.Vector3S) to.Vector3S[key] = value;
        foreach (var (key, value) in from.Vector4S) to.Vector4S[key] = value;
        foreach (var (key, value) in from.Strings) to.Strings[key] = value;
        foreach (var (key, value) in from.Filenames) to.Filenames[key] = value;
    }

    /// <summary>
    /// A merged link as a file's.
    /// </summary>
    static FcsReference Link(GameReference link) => new(link.TargetStringId, link.Values.Value0, link.Values.Value1, link.Values.Value2);

    /// <summary>
    /// A merged part (instance) as a file's.
    /// </summary>
    static FcsInstance Part(GameInstance instance)
    {
        var part = new FcsInstance { Id = instance.Id, Target = instance.Target, Position = instance.Position, Rotation = instance.Rotation };
        part.States.AddRange(instance.States);
        return part;
    }
}
