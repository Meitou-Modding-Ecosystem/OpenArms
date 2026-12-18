using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenArms.Captivity;
using OpenArms.Overseeing;

namespace OpenArms.Tests;

/// <summary>
/// The translations of what the shared catalogue tests can't find in the code: the dialogue and bark lines, kept in arrays, and the desk's
/// statuses, kept English and translated where they are shown.
/// </summary>
public sealed partial class LineTranslationTests
{
    #region Tests

    /// <summary>
    /// The languages Kenshi ships, each with a catalogue in <c>OpenArms/Locale</c>.
    /// </summary>
    static readonly string[] Languages = ["de_DE", "es_ES", "fr_FR", "it_IT", "ja_JP", "ko_KR", "pt_BR", "ru_RU", "zh_CN"];

    [Fact]
    public void Every_line_and_status_is_in_every_catalogue()
    {
        var texts = Lines().Concat(Statuses()).Distinct().ToList();

        Assert.NotEmpty(texts);
        foreach (string code in Languages)
        {
            var catalogue = Catalogue(code);
            var missing = texts.Where(t => !catalogue.ContainsKey(t)).Take(20).ToList();
            Assert.True(missing.Count == 0, $"{code} lacks: " + string.Join(" | ", missing));
        }
    }

    [Fact]
    public void Translated_lines_keep_the_punctuation_rule_and_their_tokens()
    {
        foreach (string code in Languages)
        {
            var catalogue = Catalogue(code);
            foreach (string line in Lines())
            {
                if (!catalogue.TryGetValue(line, out string? shown)) continue;

                Assert.DoesNotMatch("[-;\u2013\u2014\uff1b]", shown);
                Assert.Equal(Tokens(line), Tokens(shown));
            }
        }
    }

    #endregion

    #region Texts

    /// <summary>
    /// Every line the conversation, the barks and playing as a slave say, in English.
    /// </summary>
    static IEnumerable<string> Lines() =>
    [
        .. PrisonerDialogue.Build().SelectMany(r => r.Strings.Where(s => s.Key.StartsWith("text", StringComparison.Ordinal)).Select(s => s.Value))
            .Where(t => !t.StartsWith("Press the ", StringComparison.Ordinal)),
        .. OpenArms.Lines.OverseerLetOut, .. OpenArms.Lines.OverseerLock, .. OpenArms.Lines.OverseerCorpse, .. OpenArms.Lines.OverseerFeed,
        OpenArms.Lines.DeskHasOverseer, .. OpenArms.Lines.OverseerCrippled, .. OpenArms.Lines.OverseerIrons, .. OpenArms.Lines.OverseerChase,
        .. OpenArms.Lines.OverseerCaught, .. OpenArms.Lines.OverseerPunish, .. OpenArms.Lines.OverseerOverhears, .. OpenArms.Lines.RebelWhisper,
        .. OpenArms.Lines.RebelRise, .. OpenArms.Lines.RebelFlee, .. OpenArms.Lines.SellSlaves, .. OpenArms.Lines.SlaverBuys,
        .. OpenArms.Lines.SlaverSeesNone, .. OpenArms.Lines.LoanSlaves, .. OpenArms.Lines.BorrowerTakes, .. OpenArms.Lines.BorrowerSeesNone,
        .. OpenArms.Lines.LoanCollected, .. OpenArms.Lines.OverseerToMarket, .. OpenArms.Lines.OverseerToRent, .. OpenArms.Lines.OverseerToFetch,
        .. OpenArms.Lines.OverseerNoSlaver, .. OpenArms.Lines.OverseerNoBorrower, .. OpenArms.Lines.OverseerToJail, .. OpenArms.Lines.OverseerNoJail,
        .. OpenArms.Lines.OverseerJailed, .. CaptivityLines.All(),
    ];

    /// <summary>
    /// The statuses the desk and the cages' bars show, translated only there.
    /// </summary>
    static IEnumerable<string> Statuses() =>
    [
        .. Constants(typeof(DeskViews)), .. Constants(typeof(CageAssignment)), Loans.LoanOver, Rebellion.RebellionSystem.Whispering,
        Rebellion.RebellionSystem.Rebelling,
    ];

    /// <summary>
    /// A type's public string constants.
    /// </summary>
    static IEnumerable<string> Constants(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!);

    /// <summary>
    /// A line's tokens: the game's <c>/INSULT/</c> kind and format placeholders, in order of appearance sorted.
    /// </summary>
    static string[] Tokens(string text) => [.. Token().Matches(text).Select(m => m.Value).Order(StringComparer.Ordinal)];

    [GeneratedRegex(@"/[A-Z_]+/|\{\d+\}")]
    private static partial Regex Token();

    #endregion

    #region Catalogues

    /// <summary>
    /// A language's catalogue, read from the repository.
    /// </summary>
    static Dictionary<string, string> Catalogue(string code)
    {
        string root = typeof(LineTranslationTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "MeitouRepositoryRoot").Value!;
        string path = Path.Combine(root, "OpenArms", "Locale", code + ".json");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))!;
    }

    #endregion
}
