using System.Numerics;
using GutenStructure.Localisation;
using Meitou.Game.Ui;

namespace OpenArms.Ui;

/// <summary>
/// The desk window's styles and its one action.
/// </summary>
public sealed record DeskStyles(string Window, string Title, string Head, string Text, string Hint, string Good, string Bad, string Button,
    string Tile, string Field, string Action, string Marker = "")
{
    /// <summary>
    /// Registers the styles and the action.
    /// </summary>
    public static DeskStyles Register(UiRegistration r, Action<UiActionContext> dispatch) => new(
        r.RegisterStyle("window", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.95f) }),
        r.RegisterStyle("title", LabelStyle(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f)),
        r.RegisterStyle("head", LabelStyle(new Vector4(0.85f, 0.75f, 0.5f, 1), 1)),
        r.RegisterStyle("text", LabelStyle(new Vector4(0.92f, 0.92f, 0.88f, 1), 0.95f)),
        r.RegisterStyle("hint", LabelStyle(new Vector4(0.68f, 0.68f, 0.64f, 1), 0.85f)),
        r.RegisterStyle("good", LabelStyle(new Vector4(0.55f, 0.85f, 0.5f, 1), 0.95f)),
        r.RegisterStyle("bad", LabelStyle(new Vector4(0.95f, 0.45f, 0.4f, 1), 0.95f)),
        r.RegisterStyle("button", ButtonStyle(new Vector4(0.24f, 0.21f, 0.16f, 1))),
        r.RegisterStyle("tile", new UiStyle { Background = new Vector4(0.12f, 0.11f, 0.09f, 1) }),
        r.RegisterStyle("field", new UiStyle { Background = new Vector4(0.3f, 0.27f, 0.2f, 1), Text = new Vector4(0.95f, 0.95f, 0.9f, 1) }),
        r.RegisterAction("act", dispatch),
        r.RegisterStyle("marker", new UiStyle { Background = new Vector4(0.95f, 0.8f, 0.4f, 1) }));

    /// <summary>
    /// A label's style.
    /// </summary>
    static UiStyle LabelStyle(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    /// <summary>
    /// A button's style.
    /// </summary>
    static UiStyle ButtonStyle(Vector4 background) => new()
    {
        Background = background,
        Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
        Disabled = new Vector4(0.14f, 0.13f, 0.12f, 1),
        Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
        TextAlign = "Center",
        TextScale = 0.9f,
    };
}

/// <summary>
/// Makes the desk window's nodes. Text is shrunk to fit its box rather than cut, down to <see cref="SmallestScale"/>; past that it is cut and the
/// whole text is the tooltip.
/// </summary>
/// <param name="styles">The window's styles.</param>
public sealed class DeskKit(DeskStyles styles)
{
    /// <summary>
    /// Separates the parts of an action's argument.
    /// </summary>
    public const char Separator = '\u001f';

    /// <summary>
    /// Roughly how wide one character is at scale 1.
    /// </summary>
    const float CharWidth = 7.2f;

    /// <summary>
    /// The smallest scale text shrinks to.
    /// </summary>
    public const float SmallestScale = 0.7f;

    /// <summary>
    /// Nodes made, for unique ids.
    /// </summary>
    int _made;

    /// <summary>
    /// The window's styles.
    /// </summary>
    public DeskStyles Styles => styles;

    /// <summary>
    /// An action's argument: a verb and its parts.
    /// </summary>
    public static string Args(string verb, params string[] args) => string.Join(Separator, [verb, .. args]);

    /// <summary>
    /// An argument's parts.
    /// </summary>
    public static string[] Parts(string argument) => argument.Split(Separator);

    /// <summary>
    /// The scale that fits <paramref name="text"/> in <paramref name="width"/> at <paramref name="scale"/> or below, and the text, cut only below
    /// <see cref="SmallestScale"/>.
    /// </summary>
    public static (string Text, float Scale) Fit(string text, float width, float scale = 1)
    {
        float wanted = text.Length * CharWidth * scale;
        if (wanted <= width || text.Length == 0) return (text, scale);

        float fitted = scale * width / wanted;
        if (fitted >= SmallestScale) return (text, fitted);

        int most = Math.Max(1, (int)(width / (CharWidth * SmallestScale)));
        return (text[..Math.Min(text.Length, most - 1)] + "…", SmallestScale);
    }

    /// <summary>
    /// <paramref name="text"/> broken into lines at spaces, each fitting <paramref name="width"/> at scale 1 (a single word too long keeps a line of
    /// its own).
    /// </summary>
    public static List<string> Wrap(string text, float width)
    {
        int most = Math.Max(1, (int)(width / CharWidth));
        var lines = new List<string>();
        string line = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length > 0 && line.Length + 1 + word.Length > most)
            {
                lines.Add(line);
                line = "";
            }

            line = line.Length == 0 ? word : line + " " + word;
        }

        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    /// <summary>
    /// A unique node id.
    /// </summary>
    public string Id(string kind) => $"openarms-desk-{kind}-{_made++}";

    /// <summary>
    /// A label, its <paramref name="tooltip"/> under its whole text when the label cuts it short.
    /// </summary>
    public UiNode Label(string text, float left, float top, float width, float height, string? style = null, string tooltip = "")
    {
        text = ModText.Get(text);
        var (shown, scale) = Fit(text, width);
        string full = shown == text ? "" : text;
        return new UiNode(Id("label"), UiNodeKind.Label)
        {
            Placement = new UiPlacement(width, height, Left: left, Top: top),
            Style = style ?? styles.Text,
            Text = shown,
            TextScale = scale,
            Tooltip = tooltip.Length == 0 ? full : full.Length == 0 ? tooltip : full + "\n" + tooltip,
        };
    }

    /// <summary>
    /// A button; <paramref name="id"/> a fixed node id (a drop target's, or one held across frames), <paramref name="pointer"/> the pointer events
    /// it gets besides the press.
    /// </summary>
    public UiNode Button(string caption, string argument, float left, float top, float width, float height, bool enabled = true, string tooltip = "",
        string? id = null, UiPointerEvents pointer = UiPointerEvents.None)
    {
        caption = ModText.Get(caption);
        tooltip = ModText.Get(tooltip);
        var (shown, scale) = Fit(caption, width - 8, 0.9f);
        return new UiNode(id ?? Id("button"), UiNodeKind.Button)
        {
            Placement = new UiPlacement(width, height, Left: left, Top: top),
            Style = styles.Button,
            Text = shown,
            TextScale = scale,
            Action = styles.Action,
            Argument = argument,
            Enabled = enabled,
            Tooltip = tooltip.Length > 0 ? tooltip : shown == caption ? "" : caption,
            Pointer = pointer,
        };
    }

    /// <summary>
    /// A box to hold other nodes.
    /// </summary>
    public UiNode Box(float left, float top, float width, float height, string style = "") =>
        new(Id("box"))
        {
            Placement = new UiPlacement(width, height, Left: left, Top: top),
            Style = style,
            Pickable = false,
        };

    /// <summary>
    /// A text box that sends its text with <paramref name="argument"/>.
    /// </summary>
    public UiNode TextBox(string id, string text, string argument, float left, float top, float width, float height) =>
        new(id, UiNodeKind.TextBox)
        {
            Placement = new UiPlacement(width, height, Left: left, Top: top),
            Style = styles.Field,
            Text = text,
            MaxLength = 40,
            Action = styles.Action,
            Argument = argument,
        };
}
