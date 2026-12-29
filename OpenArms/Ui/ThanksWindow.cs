using System.Diagnostics;
using System.Numerics;
using GutenStructure.Localisation;
using GutenStructure.WhatsNew;
using Meitou.Game.Ui;
using Meitou.Modding;

namespace OpenArms.Ui;

/// <summary>
/// The thank-you window (docs/open-arms.md "Thank you"): once for each player, the first time a world is ready after Open Arms is installed or
/// updated to a version with it, it thanks them for trying the mod and asks for suggestions on the Workshop page. It waits for the What's new
/// windows (its own mod's and others', <see cref="WhatsNewWindow.OpenSlot"/>) and holds that slot while open, so no two windows stack. Its X,
/// Close, Esc or a click outside it closes it for good (the hidden setting <see cref="OpenArmsSettings.ThanksSeen"/>). Host thread.
/// </summary>
/// <param name="seen">Whether the player has closed the window before.</param>
/// <param name="keep">Keeps the window as seen (must change the registered setting so the game saves it).</param>
/// <param name="ready">Whether a world is ready.</param>
/// <param name="waiting">Whether the mod's own What's new window has releases to list or lists them now.</param>
/// <param name="slot">Reads and sets the shared window slot (null: the process-wide <see cref="WhatsNewWindow.OpenSlot"/>).</param>
internal sealed class ThanksWindow(Func<bool> seen, Action keep, Func<bool> ready, Func<bool> waiting,
    (Func<string?> Get, Action<string?> Set)? slot = null) : IUiExtension
{
    #region Setup

    /// <summary>
    /// The Workshop page the window opens.
    /// </summary>
    public const string WorkshopUrl = "https://steamcommunity.com/sharedfiles/filedetails/?id=3849771364";

    /// <summary>
    /// The window's title.
    /// </summary>
    public static readonly string Title = ModText.Mark("Thank you for trying Open Arms!");

    /// <summary>
    /// The window's paragraphs.
    /// </summary>
    public static readonly string[] Paragraphs =
    [
        ModText.Mark("If you have any suggestions, please leave a comment on the mod's Steam Workshop page."),
        ModText.Mark("I especially want to hear how playing as a slave goes for you. It is very hard to build that part for every situation you can end up in, so every story you share helps."),
    ];

    /// <summary>
    /// The button that opens the Workshop page.
    /// </summary>
    public static readonly string OpenText = ModText.Mark("Open the Workshop page");

    /// <summary>
    /// The button that closes the window.
    /// </summary>
    public static readonly string CloseText = ModText.Mark("Close");

    /// <summary>
    /// Adds the window to the mod, after <see cref="WhatsNewWindow.Add"/>: <paramref name="settings"/> is the group holding the hidden
    /// <see cref="OpenArmsSettings.ThanksSeen"/>. During <see cref="IMod.Initialize"/>.
    /// </summary>
    internal static ThanksWindow Add(ModContext context, ModSettingsGroup settings, WhatsNewWindow whatsNew)
    {
        var mark = settings.Settings.FirstOrDefault(s => s.Key == nameof(OpenArmsSettings.ThanksSeen))
            ?? throw new InvalidOperationException($"{context.Id}: its settings need a hidden bool {nameof(OpenArmsSettings.ThanksSeen)}.");
        var window = new ThanksWindow(() => mark.Get() is true, () => mark.Set(true), () => context.Tick > 0, () => whatsNew.Shown.Count > 0);
        context.AddUi(window);
        return window;
    }

    public string Id => OpenArmsMod.Id + ".thanks";

    #endregion

    #region State

    /// <summary>
    /// The shared slot's holder name for this window (another mod's What's new window waits while it is open).
    /// </summary>
    public const string SlotName = OpenArmsMod.Id + ".thanks";

    /// <summary>
    /// The shared window slot.
    /// </summary>
    readonly (Func<string?> Get, Action<string?> Set) _slot = slot ?? (
        () => AppDomain.CurrentDomain.GetData(WhatsNewWindow.OpenSlot) as string,
        holder => AppDomain.CurrentDomain.SetData(WhatsNewWindow.OpenSlot, holder));

    /// <summary>
    /// Whether the window is open now.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Opens the window once a world is ready, the player has not closed it before, and no What's new window is waiting or open.
    /// </summary>
    public void Decide()
    {
        if (IsOpen || seen() || !ready() || waiting()) return;
        if (!Free(_slot.Get())) return;

        _slot.Set(SlotName);
        IsOpen = true;
    }

    /// <summary>
    /// Whether the shared window slot, held by <paramref name="holder"/>, lets this window open.
    /// </summary>
    public static bool Free(string? holder) => holder is null || holder == SlotName;

    /// <summary>
    /// Closes the window for good and frees the shared slot.
    /// </summary>
    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        keep();
        if (_slot.Get() == SlotName) _slot.Set(null);
    }

    #endregion

    #region Window

    /// <summary>
    /// The window's size and margin, pixels.
    /// </summary>
    const float Width = 560, Height = 300, Margin = 20;

    /// <summary>
    /// The most characters a row of a paragraph holds (labels do not wrap by themselves).
    /// </summary>
    const int WrapAt = 62;

    /// <summary>
    /// The registered styles and actions.
    /// </summary>
    string _dim = "", _panel = "", _title = "", _text = "", _button = "", _close = "", _open = "";

    /// <summary>
    /// Registers the styles, the actions, Esc and the control, on the overlay's Popup layer.
    /// </summary>
    public void Register(UiRegistration registration)
    {
        _dim = registration.RegisterStyle("thanks-dim", new UiStyle { Background = new Vector4(0, 0, 0, 0.45f) });
        _panel = registration.RegisterStyle("thanks-panel", new UiStyle { Background = new Vector4(0.07f, 0.07f, 0.06f, 0.97f) });
        _title = registration.RegisterStyle("thanks-title", Label(new Vector4(0.95f, 0.85f, 0.55f, 1), 1.15f));
        _text = registration.RegisterStyle("thanks-text", Label(new Vector4(0.92f, 0.92f, 0.88f, 1), 0.95f));
        _button = registration.RegisterStyle("thanks-button", new UiStyle
        {
            Background = new Vector4(0.24f, 0.21f, 0.16f, 1),
            Hover = new Vector4(0.36f, 0.31f, 0.22f, 1),
            Text = new Vector4(0.95f, 0.92f, 0.85f, 1),
            TextAlign = "Center",
        });
        _close = registration.RegisterAction("thanks-close", _ => Close());
        _open = registration.RegisterAction("thanks-open", _ => OpenWorkshop());
        registration.AddKeyInput(Key);
        string control = registration.RegisterControl("thanks", _ => Frame());
        registration.Contribute(UiSlots.Overlay, frame => frame.CreateControl(control), order: 31);
    }

    /// <summary>
    /// Esc closes the window while it is open.
    /// </summary>
    bool Key(UiKeyInput input)
    {
        if (!input.Cancel || !IsOpen) return false;

        Close();
        return true;
    }

    /// <summary>
    /// The window this frame: first, whether to open it.
    /// </summary>
    UiNode Frame()
    {
        Decide();
        if (!IsOpen) return new UiNode("thanks") { Visible = false };

        return Build();
    }

    /// <summary>
    /// The window's nodes: a dim backdrop (a click on it closes the window) under the panel with the title, the paragraphs and the two buttons.
    /// </summary>
    public UiNode Build()
    {
        var root = new UiNode("thanks") { Pickable = false, Layer = PrisonerWindow.WindowLayer };
        root.Children.Add(new UiNode("thanks-backdrop", UiNodeKind.Button) { Style = _dim, Action = _close });
        var placement = new UiPlacement(Width, Height, Left: new UiLength(-Width / 2, 0.5f), Top: new UiLength(-Height / 2, 0.5f));
        var panel = new UiNode("thanks-panel") { Placement = placement, Style = _panel };
        panel.Children.Add(Text("thanks-title", ModText.Get(Title), Margin, 14, Width - Margin * 2 - 40, 28, _title));
        panel.Children.Add(Button("thanks-x", "×", Width - Margin - 30, 14, 30, _close));

        float y = 58;
        int n = 0;
        foreach (string paragraph in Paragraphs)
        {
            foreach (string row in WhatsNewWindow.Wrap(ModText.Get(paragraph), WrapAt))
            {
                panel.Children.Add(Text($"thanks-l{n++}", row, Margin, y, Width - Margin * 2, 22, _text));
                y += 22;
            }

            y += 12;
        }

        panel.Children.Add(Button("thanks-open", ModText.Get(OpenText), Margin, Height - Margin - 32, 260, _open));
        panel.Children.Add(Button("thanks-close", ModText.Get(CloseText), Width - Margin - 140, Height - Margin - 32, 140, _close));
        root.Children.Add(panel);
        return root;
    }

    /// <summary>
    /// Opens the Workshop page in the system browser; nothing on a host without one.
    /// </summary>
    static void OpenWorkshop()
    {
        try
        {
            Process.Start(new ProcessStartInfo(WorkshopUrl) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception)
        {
        }
    }

    /// <summary>
    /// A button.
    /// </summary>
    UiNode Button(string id, string text, float left, float top, float width, string action) =>
        new(id, UiNodeKind.Button) { Placement = new UiPlacement(width, 32, Left: left, Top: top), Style = _button, Text = text, Action = action };

    /// <summary>
    /// A text node.
    /// </summary>
    static UiNode Text(string id, string text, float left, float top, float width, float height, string style) =>
        new(id, UiNodeKind.Label) { Placement = new UiPlacement(width, height, Left: left, Top: top), Style = style, Text = text };

    /// <summary>
    /// A label style.
    /// </summary>
    static UiStyle Label(Vector4 colour, float scale) => new() { Text = colour, TextScale = scale, TextAlign = "Left VCenter" };

    #endregion
}
