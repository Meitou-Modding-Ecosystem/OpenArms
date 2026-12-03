using Meitou.Data.Textures;

namespace OpenArms.Tests;

/// <summary>
/// The loading screen pictures (docs/open-arms.md "Loading screens"): <c>OpenArms/gui/loading_screen_openarms_&lt;n&gt;.dds</c>, each a 1920 x 1080
/// DDS the game's reader takes, numbered from 1 with no gap.
/// </summary>
public sealed class LoadingScreenTests
{
    [Fact]
    public void Every_picture_is_a_numbered_full_hd_dds()
    {
        var files = Directory.GetFiles(GuiPath(), "*.dds").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(7, files.Length);
        Assert.Equal(Enumerable.Range(1, files.Length).Select(n => $"loading_screen_openarms_{n}.dds").Order(StringComparer.Ordinal), files);
        foreach (var file in files)
        {
            var dds = DdsReader.Read(File.ReadAllBytes(Path.Combine(GuiPath(), file!)));
            Assert.Equal((1920, 1080), (dds.Width, dds.Height));
        }
    }

    /// <summary>
    /// <c>OpenArms/gui</c> under the first folder above the test's output that has a README.md.
    /// </summary>
    static string GuiPath()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "README.md"))) return Path.Combine(dir.FullName, "OpenArms", "gui");

        throw new DirectoryNotFoundException("No README.md above " + AppContext.BaseDirectory);
    }
}
