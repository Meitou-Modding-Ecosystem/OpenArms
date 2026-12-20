using GutenStructure.Localisation;
using Meitou.Data;
using OpenArms.Overseeing;

namespace OpenArms.Prisoners;

/// <summary>
/// The keys work hours are booked under (docs/open-arms.md "Prisoners window"), kept free of any language so each player's game names them: a
/// building's record, a caravan's mission, or a loan.
/// </summary>
public static class Jobs
{
    /// <summary>
    /// The key of time on loan to a borrower.
    /// </summary>
    public const string Loan = "loan";

    /// <summary>
    /// The key of work at a building of <paramref name="record"/>.
    /// </summary>
    public static string Building(string record) => "b:" + record;

    /// <summary>
    /// The key of work on a caravan's <paramref name="mission"/>.
    /// </summary>
    public static string Of(Mission mission) => "m:" + mission;

    /// <summary>
    /// A key's shown name: the building's name in the game data, the mission's caption, or "On loan".
    /// </summary>
    public static string Name(string key, GameDatabase? data)
    {
        if (key == Loan) return ModText.Get(LoanName);
        if (key.StartsWith("b:", StringComparison.Ordinal)) return data?.Find(key[2..])?.Name ?? key[2..];
        if (key.StartsWith("m:", StringComparison.Ordinal) && Enum.TryParse<Mission>(key[2..], out var mission)) return ModText.Get(MissionName(mission));

        return key;
    }

    /// <summary>
    /// The shown name of a mission's work.
    /// </summary>
    static string MissionName(Mission mission) => mission switch
    {
        Mission.MineCopper => ModText.Mark("Mining copper with the caravan"),
        Mission.MineIron => ModText.Mark("Mining iron with the caravan"),
        Mission.MineStone => ModText.Mark("Mining stone with the caravan"),
        _ => ModText.Mark("Working with the caravan"),
    };

    /// <summary>
    /// The shown name of time on loan.
    /// </summary>
    static readonly string LoanName = ModText.Mark("Rented out");
}
