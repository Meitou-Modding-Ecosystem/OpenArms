using System.Collections.Frozen;
using Meitou.Data;
using Meitou.Data.Fcs;
using OpenArms.Slavery;

namespace OpenArms.Capturing;

/// <summary>
/// The buildings a capturer puts captives in, and on which the menu row offers Capture in Town (docs/open-arms.md "Capturing"): every building
/// with a cage functionality, the cages and prisoner poles of every mod, but the peeler, which holds a captive to hurt it.
/// </summary>
public static class CaptureCages
{
    /// <summary>
    /// The record ids of the cages and poles in the merged data.
    /// </summary>
    public static FrozenSet<string> Records(GameDatabase db) => db.OfType(FcsRecordType.Building)
        .Where(b => SlaveGear.IsCage(db, b) && !IsPeeler(b.Name))
        .Select(b => b.StringId)
        .ToFrozenSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether a building's name is a peeler's.
    /// </summary>
    public static bool IsPeeler(string? name) => name?.Contains("Peeler", StringComparison.OrdinalIgnoreCase) == true;
}
