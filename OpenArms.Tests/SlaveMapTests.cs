using System.Numerics;
using Meitou.Simulation;
using OpenArms.Ui;

namespace OpenArms.Tests;

/// <summary>
/// The player's slaves on the world map (docs/open-arms.md "Slaves on the map").
/// </summary>
public sealed class SlaveMapTests
{
    [Fact]
    public void Each_slave_of_the_players_gets_a_yellow_character_dot_where_it_stands()
    {
        CharacterId slave = new(2, 1), stranger = new(3, 1);
        var characters = new[] { At(slave, 120, -40), At(stranger, 5, 5) };

        var marker = Assert.Single(SlaveMap.Markers(characters, new HashSet<CharacterId> { slave }));

        Assert.Equal(new Vector2(120, -40), marker.At);
        Assert.Equal("Character", marker.Group);
        Assert.Equal(SlaveMap.Colour, marker.Colour);
        Assert.True(marker.Colour.X > 0.9f && marker.Colour.Y > 0.7f && marker.Colour.Z < 0.3f);
        Assert.Equal(1, marker.FromLevel);
    }

    [Fact]
    public void A_slave_on_loan_names_its_borrower_on_the_map()
    {
        CharacterId lent = new(2, 1), home = new(3, 1);
        var loans = new Dictionary<CharacterId, string> { [lent] = "On loan to Shinobi Citizen until day 91, 01:53" };

        var markers = SlaveMap.Markers([At(lent, 0, 0), At(home, 5, 5)], new HashSet<CharacterId> { lent, home }, loans).ToList();

        Assert.Equal("Slave. On loan to Shinobi Citizen until day 91, 01:53", markers[0].Tooltip);
        Assert.Equal(SlaveMap.Tooltip, markers[1].Tooltip);
    }

    [Fact]
    public void No_slaves_means_no_dots()
    {
        Assert.Empty(SlaveMap.Markers([At(new CharacterId(2, 1), 0, 0)], new HashSet<CharacterId>()));
    }

    /// <summary>
    /// A character standing at X, Z.
    /// </summary>
    static CharacterSnapshot At(CharacterId id, float x, float z) => new(id, null, new Vector3(x, 0, z), 0, []);
}
