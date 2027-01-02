using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TrksCore.Internal.Ui;

/// <summary>One line of a display at the edge of the screen.</summary>
/// <param name="Share">How full the bar is, from 0 to 1. Null for a line that is only text.</param>
/// <param name="Color">Of the name. Null for the normal one.</param>
public sealed record UiHudLine(string Name, string Value = "", double? Share = null, double[]? Color = null);

/// <summary>
/// A small display at the edge of the screen with names and bars, for example the health of somebody. The player moves it with the mouse
/// whenever the mouse is free, and chooses size, background and a compact form in a UiHudDialog. A mod derives from it, says what the lines
/// are and calls Refresh when they change.
/// </summary>
public abstract class UiHud : HudElement
{
    public const int DefaultSize = 100, DefaultOpacity = 70;

    private readonly string setting;
    private bool isAdjusting, isHovered;
    private List<UiHudLine> shown = [];

    // Where the player holds the display while moving it, from its corner. Null if they do not.
    private (double X, double Y)? grip;

    /// <param name="setting">Begins the names under which the game saves what the player chose, for example "trksguilds-hud".</param>
    protected UiHud(ICoreClientAPI capi, string setting) : base(capi)
    {
        this.setting = setting;
        capi.Event.MouseDown += OnGrab;
        capi.Event.MouseMove += OnMove;
        capi.Event.MouseUp += OnRelease;
    }

    /// <summary>What it shows now. Without lines it is not on the screen.</summary>
    protected abstract List<UiHudLine> Lines { get; }

    /// <summary>Invented lines for the time in which the player adjusts the display and there is nothing to show.</summary>
    protected abstract List<UiHudLine> SampleLines { get; }

    /// <summary>Explains under the mouse pointer how to move it and where the settings are.</summary>
    protected abstract string Hint { get; }

    /// <summary>Distance from the upper edge of the screen until the player moves it.</summary>
    protected abstract int DefaultTop { get; }

    /// <summary>The name of the setting that hides it.</summary>
    protected virtual string HiddenSetting => setting + "-hidden";

    private string LargeSetting => setting + "-large";

    private string SizeSetting => setting + "-size";

    private string OpacitySetting => setting + "-opacity";

    private string LeftSetting => setting + "-left";

    private string TopSetting => setting + "-top";

    private static int DefaultLeft => (int)GuiStyle.DialogToScreenPadding;

    public override bool Focusable => false;

    public override bool ShouldReceiveKeyboardEvents() => false;

    public override bool ShouldReceiveMouseEvents() => false; // They come directly, see "Moving it".

    // ---- What the player chose. The game saves it with its own settings. ----

    public bool Visible
    {
        get => !capi.Settings.Bool[HiddenSetting];
        set => Change(() => capi.Settings.Bool[HiddenSetting] = !value);
    }

    /// <summary>Name and bar in one line instead of two.</summary>
    public bool Compact
    {
        get => !capi.Settings.Bool[LargeSetting];
        set => Change(() => capi.Settings.Bool[LargeSetting] = !value);
    }

    /// <summary>In percent.</summary>
    public int Size
    {
        get => Math.Clamp(capi.Settings.Int.Get(SizeSetting, DefaultSize), 50, 200);
        set => Change(() => capi.Settings.Int[SizeSetting] = value);
    }

    /// <summary>Of the background, in percent.</summary>
    public int Opacity
    {
        get => Math.Clamp(capi.Settings.Int.Get(OpacitySetting, DefaultOpacity), 0, 100);
        set => Change(() => capi.Settings.Int[OpacitySetting] = value);
    }

    /// <summary>Back to the look and the place of the beginning.</summary>
    public void Reset()
    {
        capi.Settings.Bool[LargeSetting] = false;
        capi.Settings.Int[SizeSetting] = DefaultSize;
        capi.Settings.Int[OpacitySetting] = DefaultOpacity;
        capi.Settings.Int[LeftSetting] = DefaultLeft;
        capi.Settings.Int[TopSetting] = DefaultTop;
        Compose();
    }

    /// <summary>While this is on, the display has a frame, and it shows the sample if there is nothing else.</summary>
    public bool IsAdjusting
    {
        get => isAdjusting;
        set
        {
            if (isAdjusting == value) return;
            LetGo();
            isAdjusting = value;
            Compose();
        }
    }

    /// <summary>Shows the lines of now. It costs nothing if they are still the same.</summary>
    public void Refresh()
    {
        var lines = LinesNow();
        bool isSame = lines.Count == shown.Count && lines.Zip(shown).All(pair => pair.First with { Color = null } == pair.Second with { Color = null } && (pair.First.Color ?? []).SequenceEqual(pair.Second.Color ?? []));
        if (!isSame) Compose();
    }

    public override void Dispose()
    {
        capi.Event.MouseDown -= OnGrab;
        capi.Event.MouseMove -= OnMove;
        capi.Event.MouseUp -= OnRelease;
        base.Dispose();
    }

    private void Change(Action change)
    {
        change();
        Compose();
    }

    private List<UiHudLine> LinesNow()
    {
        var lines = Lines;
        return lines.Count == 0 && isAdjusting ? SampleLines : lines;
    }

    // ---- Moving it ----

    // These run before any window gets the mouse, so they have to leave alone what belongs to a window above.

    /// <summary>Whether the mouse is free, lies on the display and no window is in between.</summary>
    private bool IsUnderMouse(int x, int y)
    {
        if (!IsOpened() || capi.Input.MouseGrabbed || SingleComposer?.Bounds.PointInside(x, y) != true) return false;
        return !capi.Gui.OpenedGuis.Any(window => window != this && window.DialogType == EnumDialogType.Dialog && window.ShouldReceiveMouseEvents()
            && window.Composers.Values.Any(composer => composer.Bounds.PointInside(x, y)));
    }

    private void OnGrab(MouseEvent args)
    {
        // With an item in the hand of the mouse, the click is about the item.
        if (args.Button != EnumMouseButton.Left || !IsUnderMouse(args.X, args.Y) || capi.World.Player?.InventoryManager?.MouseItemSlot?.Empty == false) return;
        isHovered = true;
        Compose(isHeld: true); // Without the hint, it would cover the view.
        grip = (args.X - SingleComposer.Bounds.absX, args.Y - SingleComposer.Bounds.absY);
        args.Handled = true;
    }

    private void OnMove(MouseEvent args)
    {
        // The mouse went back to looking around, for example because the player closed the last window with a key.
        if (capi.Input.MouseGrabbed) LetGo();

        if (grip is not { } held || SingleComposer?.Bounds is not { } bounds)
        {
            bool isUnderMouse = IsUnderMouse(args.X, args.Y);
            if (isUnderMouse == isHovered) return;
            isHovered = isUnderMouse;
            Compose();
            return;
        }
        double scale = RuntimeEnv.GUIScale;
        var (left, top) = OnScreen((args.X - held.X) / scale, (args.Y - held.Y) / scale, bounds.fixedWidth, bounds.fixedHeight);
        bounds.fixedX = left;
        bounds.fixedY = top;
        bounds.CalcWorldBounds();
    }

    private void OnRelease(MouseEvent args)
    {
        if (grip == null || args.Button != EnumMouseButton.Left) return;
        LetGo();
        args.Handled = true;
    }

    /// <summary>Keeps the place and shows what changed in the meantime.</summary>
    private void LetGo()
    {
        if (grip == null) return;
        grip = null;
        capi.Settings.Int[LeftSetting] = (int)Math.Round(SingleComposer.Bounds.fixedX);
        capi.Settings.Int[TopSetting] = (int)Math.Round(SingleComposer.Bounds.fixedY);
        Compose();
    }

    /// <summary>The nearest place where all of it is visible, also after the player changed the size of the game window.</summary>
    private (double Left, double Top) OnScreen(double left, double top, double width, double height)
    {
        double scale = RuntimeEnv.GUIScale;
        return (Math.Max(0, Math.Min(left, capi.Render.FrameWidth / scale - width)), Math.Max(0, Math.Min(top, capi.Render.FrameHeight / scale - height)));
    }

    // ---- Drawing it ----

    /// <summary>Paints it again, also after the player chose another look for the windows.</summary>
    internal void Compose() => Compose(isHeld: false);

    private void Compose(bool isHeld)
    {
        // Building it anew would take it out of the hand of the player.
        if (grip != null) return;

        shown = LinesNow();
        if (!isAdjusting && !Visible || shown.Count == 0)
        {
            isHovered = false;
            TryClose();
            return;
        }

        var look = UiLook.Current;
        double scale = Size / 100.0;
        bool compact = Compact;
        double width = (compact ? 160 : 200) * scale, padding = (compact ? 6 : 9) * scale, rowHeight = (compact ? 20 : 38) * scale, barHeight = (compact ? 17 : 10) * scale;
        double titleHeight = 19 * scale; // Lines without a bar.
        double height = shown.Sum(line => line.Share == null ? titleHeight : rowHeight) + 2 * padding;
        double valueWidth = (compact ? 48 : 56) * scale, textInset = compact ? 5 * scale : 0;
        double nameWidth = width - 2 * (padding + textInset) - valueWidth;

        // Outlined, so it stays readable without a background.
        CairoFont Font(double[]? color = null) => look.Text.WithColor(color ?? look.TextColor).WithFontSize((float)((compact ? 12 : 14) * scale)).WithStroke([0, 0, 0, 0.7], 1.5 * scale);
        var valueFont = Font().WithOrientation(EnumTextOrientation.Right);

        var (left, top) = OnScreen(capi.Settings.Int.Get(LeftSetting, DefaultLeft), capi.Settings.Int.Get(TopSetting, DefaultTop), width, height);
        SingleComposer?.Dispose();
        var composer = capi.Gui.CreateCompo(setting, ElementBounds.Fixed(EnumDialogArea.LeftTop, left, top, width, height));
        composer.AddStaticElement(new UiDrawing(capi, ElementBounds.Fixed(0, 0, width, height), (context, x, y, w, h) =>
        {
            look.DrawHud(context, capi, x, y, w, h, Opacity / 100.0);
            if (isAdjusting || isHovered) look.DrawHudFrame(context, x, y, w, h);
        }));

        double y = padding;
        foreach (var line in shown)
        {
            var font = Font(line.Color);
            if (line.Share is not { } share)
            {
                double space = width - 2 * (padding + textInset);
                composer.AddStaticText(Shorten(line.Name, font, space), font, ElementBounds.Fixed(padding + textInset, y, space, titleHeight));
                y += titleHeight;
                continue;
            }
            double textY = compact ? y + scale : y;
            composer.AddStaticElement(new UiDrawing(capi, ElementBounds.Fixed(padding, compact ? y : y + 21 * scale, width - 2 * padding, barHeight), (context, barX, barY, w, h) => look.DrawBar(context, barX, barY, w, h, share, UiLook.HealthColor(share))));
            composer.AddStaticText(Shorten(line.Name, font, nameWidth), font, ElementBounds.Fixed(padding + textInset, textY, nameWidth, 20 * scale));
            composer.AddStaticText(line.Value, valueFont, ElementBounds.Fixed(width - padding - textInset - valueWidth, textY, valueWidth, 20 * scale));
            y += rowHeight;
        }
        if (isHovered && !isHeld && !isAdjusting) composer.AddHoverText(Hint, look.Muted, 280, ElementBounds.Fixed(0, 0, width, height), look.HintBackground, "hint");
        SingleComposer = composer.Compose();
        TryOpen();
    }

    /// <summary>Cut to one line, because a second one would lie on the bar.</summary>
    private static string Shorten(string name, CairoFont font, double width)
    {
        bool Fits(string text) => font.GetTextExtents(text).Width < GuiElement.scaled(width) - 2;

        if (Fits(name)) return name;
        int length = name.Length - 1;
        while (length > 1 && !Fits(name[..length] + "…")) length--;
        return name[..length].TrimEnd() + "…";
    }
}

/// <summary>Small window for the look of a UiHud. While it is open, the display is visible even if there is nothing to show.</summary>
/// <param name="title">What the display is, for example "Health of the members".</param>
public class UiHudDialog(ICoreClientAPI capi, UiHud hud, string windowId, Func<string> title) : UiWindow(capi)
{
    private const double Width = 400, ButtonWidth = 190, LabelWidth = 120;

    protected override string WindowId => windowId;

    protected override string Title => title();

    protected override (double Width, double Height) ContentSize => (Width, 240);

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        hud.Visible = true;
        hud.IsAdjusting = true;
    }

    public override void OnGuiClosed()
    {
        base.OnGuiClosed();
        hud.IsAdjusting = false;
    }

    protected override void Build(UiPage page)
    {
        page.Muted(0, 0, Width, CoreText.Texts.Local("hud-move"));
        page.Text(0, 68, Width - UiSwitch.Width - 10, CoreText.Texts.Local("hud-compact"));
        page.Switch(Width - UiSwitch.Width, 66, hud.Compact, on => hud.Compact = on);
        page.Text(0, 110, LabelWidth, CoreText.Texts.Local("hud-size"));
        page.Slider(LabelWidth, 110, Width - LabelWidth, hud.Size, 60, 160, " %", value => hud.Size = value);
        page.Text(0, 148, LabelWidth, CoreText.Texts.Local("hud-background"));
        page.Slider(LabelWidth, 148, Width - LabelWidth, hud.Opacity, 0, 100, " %", value => hud.Opacity = value);
        page.Button(0, page.Height - 32, ButtonWidth, CoreText.Texts.Local("hud-reset"), () =>
        {
            hud.Reset();
            Rebuild();
        });
        page.Button(Width - ButtonWidth, page.Height - 32, ButtonWidth, CoreText.Texts.Local("hud-done"), () => TryClose(), UiButtonKind.Primary);
    }
}
