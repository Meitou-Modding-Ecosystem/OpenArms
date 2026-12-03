using System.Text.Json;
using Meitou.Modding;

namespace OpenArms.Tests;

/// <summary>
/// The manifest and the code agree: the loader refuses a mod whose entry is missing or whose id differs from what its code registers under.
/// </summary>
public sealed class ManifestTests
{
    [Fact]
    public void The_manifest_names_the_entry_and_its_id()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));
        var root = manifest.RootElement;

        var entry = typeof(OpenArmsMod).Assembly.GetType(root.GetProperty("entry").GetString()!);

        Assert.NotNull(entry);
        Assert.True(typeof(IMod).IsAssignableFrom(entry));
        Assert.Equal(OpenArmsMod.Id, root.GetProperty("id").GetString());
    }

    /// <summary>
    /// Fiefdom is optional and reached by reflection, which falls back to the desk's menu, so its range has no upper bound: Meitou refuses Open Arms
    /// outright while an installed Fiefdom is outside the range (Fiefdom 0.6.0 against <c>&lt;0.6.0</c> did).
    /// </summary>
    [Fact]
    public void The_optional_fiefdom_range_has_no_upper_bound()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "meitou.json")));

        var fiefdom = manifest.RootElement.GetProperty("dependencies").EnumerateArray().Single(d => d.GetProperty("id").GetString() == "fiefdom");

        Assert.True(fiefdom.GetProperty("optional").GetBoolean());
        Assert.DoesNotContain("<", fiefdom.GetProperty("version").GetString(), StringComparison.Ordinal);
    }
}
