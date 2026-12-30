using System.Reflection;
using Meitou.Modding;
using OpenArms.Network;

namespace OpenArms.Tests;

/// <summary>
/// The settings that change play are made server-wide where the engine can (docs/open-arms.md "Multiplayer").
/// </summary>
public sealed class ServerSettingsTests
{
    /// <summary>
    /// A settings group of a game with <c>MakeServerWide</c>, recording the keys it is given.
    /// </summary>
    sealed class NewGroup
    {
        public List<string> Shared { get; } = [];

        public void MakeServerWide(params string[] keys) => Shared.AddRange(keys);
    }

    [Fact]
    public void Every_setting_but_the_windows_marks_is_server_wide()
    {
        var settings = typeof(OpenArmsSettings).GetProperties()
            .Where(p => p.GetCustomAttribute<SettingAttribute>() is not null)
            .Select(p => p.Name)
            .Where(name => name is not (nameof(OpenArmsSettings.SeenVersion) or nameof(OpenArmsSettings.ThanksSeen)));

        Assert.Equal(settings.Order(StringComparer.Ordinal), ServerSettings.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_game_with_server_wide_settings_gets_the_keys_and_an_older_one_nothing()
    {
        var group = new NewGroup();

        Assert.True(ServerSettings.Share(group));
        Assert.Equal(ServerSettings.Keys, group.Shared);
        Assert.False(ServerSettings.Share(new object()));
    }
}
