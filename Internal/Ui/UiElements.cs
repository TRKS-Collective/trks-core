using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace TrksCore.Internal.Ui;

/// <summary>Something that is painted once and never changes, such as a line or a bar.</summary>
/// <param name="draw">Gets the position and the size in real pixels.</param>
public sealed class UiDrawing(ICoreClientAPI capi, ElementBounds bounds, Action<Context, double, double, double, double> draw) : GuiElement(capi, bounds)
{
    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        draw(ctxStatic, Bounds.drawX, Bounds.drawY, Bounds.OuterWidth, Bounds.OuterHeight);
    }

    // In a part that scrolls every element gets the clicks, and this one often lies behind a button.
    public override void OnMouseDown(ICoreClientAPI api, MouseEvent mouse)
    {
    }
}

/// <summary>Something to click that looks different in different states. Each state is painted once, when it is needed first.</summary>
public abstract class UiControl(ICoreClientAPI capi, ElementBounds bounds) : GuiElementControl(capi, bounds)
{
    // More than any control needs, except for one that moves step by step, such as a slider.
    private const int MaxPictures = 30;

    private readonly Dictionary<object, LoadedTexture> pictures = new();

    protected bool IsHovered => Enabled && IsPositionInside(api.Input.MouseX, api.Input.MouseY);

    protected bool IsDown { get; private set; }

    public override bool Focusable => Enabled;

    /// <summary>Everything that decides how it looks right now. Needs to compare by value, like a tuple.</summary>
    protected abstract object State { get; }

    /// <summary>Paints the current state from 0, 0.</summary>
    protected abstract void Draw(Context context, double width, double height);

    protected abstract void OnClick(int x);

    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        ClearPictures();
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (!pictures.TryGetValue(State, out var picture))
        {
            if (pictures.Count >= MaxPictures) ClearPictures();
            picture = new LoadedTexture(api);
            using var image = new ImageSurface(Format.Argb32, Math.Max(1, Bounds.OuterWidthInt), Math.Max(1, Bounds.OuterHeightInt));
            using var context = genContext(image);
            Draw(context, Bounds.OuterWidth, Bounds.OuterHeight);
            generateTexture(image, ref picture);
            pictures[State] = picture;
        }
        api.Render.Render2DTexturePremultipliedAlpha(picture.TextureId, (int)Bounds.renderX, (int)Bounds.renderY, picture.Width, picture.Height);
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        if (!Enabled) return;
        base.OnMouseDownOnElement(api, args);
        IsDown = true;
    }

    public override void OnMouseUp(ICoreClientAPI api, MouseEvent args)
    {
        bool wasDown = IsDown;
        IsDown = false;
        if (!wasDown || !Enabled || !IsPositionInside(args.X, args.Y)) return;
        args.Handled = true;
        api.Gui.PlaySound("menubutton_press");
        OnClick(args.X);
    }

    public override void OnKeyDown(ICoreClientAPI api, KeyEvent args)
    {
        if (!HasFocus || !Enabled || args.KeyCode is not ((int)GlKeys.Enter or (int)GlKeys.KeypadEnter)) return;
        args.Handled = true;
        OnClick((int)(Bounds.absX + Bounds.OuterWidth) - 1);
    }

    public override void Dispose()
    {
        base.Dispose();
        ClearPictures();
    }

    private void ClearPictures()
    {
        foreach (var picture in pictures.Values) picture.Dispose();
        pictures.Clear();
    }

    /// <summary>Writes one line, cut off with "…" if it is too long.</summary>
    /// <param name="align">0 is left, 0.5 the middle and 1 right.</param>
    protected static void DrawText(Context context, CairoFont font, string text, double x, double width, double height, double align)
    {
        font.SetupContext(context);
        string shown = text;
        while (shown.Length > 1 && context.TextExtents(shown).XAdvance > width) shown = shown[..^2].TrimEnd() + "…";
        var size = context.FontExtents;
        context.MoveTo(x + (width - context.TextExtents(shown).XAdvance) * align, (height + size.Ascent - size.Descent) / 2);
        context.ShowText(shown);
    }
}

/// <summary>A button, also as an entry in a list of pages.</summary>
public sealed class UiButton(ICoreClientAPI capi, ElementBounds bounds, string text, Action onClick, UiButtonKind kind = UiButtonKind.Normal) : UiControl(capi, bounds)
{
    public string Text => text;

    public bool IsSelected { get; set; }

    protected override object State => (IsHovered, IsDown, IsSelected, Enabled);

    protected override void Draw(Context context, double width, double height)
    {
        var look = UiLook.Current;
        bool isTab = kind == UiButtonKind.Tab;
        if (!Enabled) context.PushGroup();
        look.DrawButton(context, width, height, kind, IsHovered, IsDown, IsSelected);
        double space = scaled(isTab ? 14 : 8);
        var font = look.ButtonFont;
        if (kind is UiButtonKind.Tab or UiButtonKind.TopTab && !IsSelected && !IsHovered) font.WithColor([look.TextColor[0], look.TextColor[1], look.TextColor[2], 0.72]);
        DrawText(context, font, text, space, width - 2 * space, height, isTab ? 0 : 0.5);
        if (Enabled) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(0.4);
    }

    protected override void OnClick(int x) => onClick();
}

/// <summary>A row of a list that gets a little lighter under the mouse pointer and tells the window about it.</summary>
public sealed class UiRow(ICoreClientAPI capi, ElementBounds bounds, Action onPointed) : GuiElement(capi, bounds)
{
    private LoadedTexture? light;
    private bool wasPointed;

    public override void ComposeElements(Context ctxStatic, ImageSurface surface) => Bounds.CalcWorldBounds();

    // It lies behind the switches and fields of its row. The game gives a click only to the first element that takes it.
    public override void OnMouseDown(ICoreClientAPI api, MouseEvent mouse)
    {
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        bool isPointed = IsPositionInside(api.Input.MouseX, api.Input.MouseY);
        if (isPointed && !wasPointed) onPointed();
        wasPointed = isPointed;
        if (!isPointed) return;
        if (light == null)
        {
            light = new LoadedTexture(api);
            using var image = new ImageSurface(Format.Argb32, Math.Max(1, Bounds.OuterWidthInt), Math.Max(1, Bounds.OuterHeightInt));
            using var context = genContext(image);
            RoundRectangle(context, 0, 0, image.Width, image.Height, scaled(4));
            context.SetSourceRGBA(1, 0.88, 0.68, 0.07);
            context.Fill();
            generateTexture(image, ref light);
        }
        api.Render.Render2DTexturePremultipliedAlpha(light.TextureId, (int)Bounds.renderX, (int)Bounds.renderY, light.Width, light.Height);
    }

    public override void Dispose()
    {
        base.Dispose();
        light?.Dispose();
        light = null;
    }
}

/// <summary>The picture of an item or a block. It only shows it, nobody can take it.</summary>
public sealed class UiItem(ICoreClientAPI capi, ElementBounds bounds, ItemStack stack) : GuiElement(capi, bounds)
{
    private readonly DummySlot slot = new(stack);

    public override void ComposeElements(Context ctxStatic, ImageSurface surface) => Bounds.CalcWorldBounds();

    public override void OnMouseDown(ICoreClientAPI api, MouseEvent mouse)
    {
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        // In a long list most of them are out of sight.
        if (InsideClipBounds is { } visible && (Bounds.renderY + Bounds.InnerHeight < visible.renderY || Bounds.renderY > visible.renderY + visible.InnerHeight)) return;
        api.Render.RenderItemstackToGui(slot, Bounds.renderX + Bounds.InnerWidth / 2, Bounds.renderY + Bounds.InnerHeight / 2, 100, (float)(Bounds.InnerWidth * 0.55), ColorUtil.WhiteArgb, deltaTime, showStackSize: false);
    }
}

/// <summary>On or off.</summary>
public sealed class UiSwitch(ICoreClientAPI capi, ElementBounds bounds, bool isOn, Action<bool> onChanged) : UiControl(capi, bounds)
{
    public const double Width = 52, Height = 24;

    public bool IsOn { get; set; } = isOn;

    protected override object State => (IsOn, IsHovered, Enabled);

    protected override void Draw(Context context, double width, double height)
    {
        if (!Enabled) context.PushGroup();
        UiLook.Current.DrawSwitch(context, width, height, IsOn, IsHovered);
        if (Enabled) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(0.4);
    }

    protected override void OnClick(int x)
    {
        IsOn = !IsOn;
        onChanged(IsOn);
    }
}

/// <summary>A small field in a colour, to show it or to choose it.</summary>
/// <param name="code">Such as "#FF9D1C".</param>
/// <param name="onChosen">Null if it only shows the colour.</param>
public sealed class UiSwatch(ICoreClientAPI capi, ElementBounds bounds, string code, Action? onChosen) : UiControl(capi, bounds)
{
    public string Code { get; set; } = code;

    public bool IsSelected { get; set; }

    public override bool Focusable => onChosen != null;

    protected override object State => (Code, IsSelected, IsHovered && onChosen != null);

    protected override void Draw(Context context, double width, double height)
    {
        UiLook.Current.DrawInput(context, 0, 0, width, height);
        int rgb = ColorUtil.Hex2Int(Code);
        double border = scaled(IsSelected ? 4 : IsHovered && onChosen != null ? 1 : 2);
        RoundRectangle(context, border, border, width - 2 * border, height - 2 * border, scaled(2));
        context.SetSourceRGB((rgb >> 16 & 255) / 255.0, (rgb >> 8 & 255) / 255.0, (rgb & 255) / 255.0);
        context.Fill();
        if (!IsSelected) return;
        double line = scaled(2);
        RoundRectangle(context, line / 2, line / 2, width - line, height - line, scaled(4));
        context.SetSourceRGBA(UiLook.Current.AccentColor);
        context.LineWidth = line;
        context.Stroke();
    }

    protected override void OnClick(int x) => onChosen?.Invoke();
}

/// <summary>One of a few words. A click on the left side goes back, everywhere else it goes on.</summary>
public sealed class UiChoice(ICoreClientAPI capi, ElementBounds bounds, IReadOnlyList<string> values, string value, Action<string> onChanged, IReadOnlyList<string>? names = null) : UiControl(capi, bounds)
{
    /// <summary>Can also be a word that is not in the list, if it came from a file.</summary>
    public string Value { get; set; } = value;

    protected override object State => (Value, IsHovered);

    protected override void Draw(Context context, double width, double height)
    {
        var look = UiLook.Current;
        look.DrawInput(context, 0, 0, width, height);
        double arrow = scaled(24);
        DrawText(context, look.Text, NameOfValue, arrow, width - 2 * arrow, height, 0.5);
        var color = IsHovered ? look.AccentColor : look.MutedColor;
        context.SetSourceRGBA(color[0], color[1], color[2], color[3]);
        DrawArrow(context, arrow / 2, height / 2, -scaled(5));
        DrawArrow(context, width - arrow / 2, height / 2, scaled(5));
    }

    protected override void OnClick(int x)
    {
        int step = x < Bounds.absX + Bounds.OuterWidth / 2 ? -1 : 1;
        int current = values.ToList().IndexOf(Value);
        Value = values[current < 0 ? 0 : (current + step + values.Count) % values.Count];
        onChanged(Value);
    }

    private string NameOfValue => names != null && values.ToList().IndexOf(Value) is >= 0 and var index && index < names.Count ? names[index] : Value;

    private static void DrawArrow(Context context, double x, double y, double size)
    {
        context.MoveTo(x - size / 2, y - Math.Abs(size));
        context.LineTo(x + size / 2, y);
        context.LineTo(x - size / 2, y + Math.Abs(size));
        context.ClosePath();
        context.Fill();
    }
}

/// <summary>A whole number that the player drags to, or changes with the arrow keys after a click.</summary>
public sealed class UiSlider(ICoreClientAPI capi, ElementBounds bounds, int value, int min, int max, string unit, Action<int> onChanged) : UiControl(capi, bounds)
{
    private const double Knob = 14, NumberWidth = 52;

    /// <summary>Setting it does not call the function for changes.</summary>
    public int Value { get; set; } = value;

    protected override object State => (Value, IsHovered || IsDown);

    protected override void Draw(Context context, double width, double height)
    {
        var look = UiLook.Current;
        double knob = scaled(Knob), track = width - scaled(NumberWidth), share = (Value - min) / (double)Math.Max(1, max - min);
        double left = (track - knob) * Math.Clamp(share, 0, 1);
        look.DrawBar(context, 0, height / 2 - scaled(5), track, scaled(10), (left + knob / 2) / track, look.AccentColor);
        context.Save();
        context.Translate(left, 0);
        look.DrawHandle(context, knob, height);
        context.Restore();
        DrawText(context, look.Text, Value + unit, track, width - track, height, 1);
    }

    public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
    {
        base.OnMouseDownOnElement(api, args);
        if (IsDown) MoveTo(args.X);
    }

    public override void OnMouseMove(ICoreClientAPI api, MouseEvent args)
    {
        if (IsDown) MoveTo(args.X);
    }

    public override void OnKeyDown(ICoreClientAPI api, KeyEvent args)
    {
        if (!HasFocus || args.KeyCode is not ((int)GlKeys.Left or (int)GlKeys.Right)) return;
        args.Handled = true;
        Change(Value + (args.KeyCode == (int)GlKeys.Left ? -1 : 1));
    }

    // Everything happens while the mouse is down.
    protected override void OnClick(int x)
    {
    }

    private void MoveTo(int x)
    {
        double knob = scaled(Knob), track = Bounds.OuterWidth - scaled(NumberWidth) - knob;
        Change(min + (int)Math.Round((x - Bounds.absX - knob / 2) / track * (max - min)));
    }

    private void Change(int newValue)
    {
        newValue = Math.Clamp(newValue, min, max);
        if (newValue == Value) return;
        Value = newValue;
        onChanged(newValue);
    }
}

/// <summary>One of many, in a list that opens. For a few short words, UiChoice is quicker.</summary>
public sealed class UiDropDown : GuiElementDropDown
{
    public UiDropDown(ICoreClientAPI capi, ElementBounds bounds, string[] values, string[] names, int selected, Action<string> onChanged)
        : base(capi, values, names, selected, (value, _) => onChanged(value), bounds, UiLook.Current.Text, multiSelect: false)
    {
    }

    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        // The game paints its own border along with the rest, so that lands on a surface that nobody sees.
        using (var unseen = new ImageSurface(Format.Argb32, 1, 1))
        using (var context = genContext(unseen)) base.ComposeElements(context, unseen);
        UiLook.Current.DrawInput(ctxStatic, Bounds.drawX, Bounds.drawY, Bounds.OuterWidth, Bounds.OuterHeight);
        using (var glow = UiLook.Current.PaintFocus(highlightBounds.OuterWidth, highlightBounds.OuterHeight)) generateTexture(glow, ref highlightTexture);
        DrawArrow(ref arrowDownButtonReleased, UiLook.Current.MutedColor);
        DrawArrow(ref arrowDownButtonPressed, UiLook.Current.AccentColor);
    }

    private void DrawArrow(ref LoadedTexture picture, double[] color)
    {
        using var image = new ImageSurface(Format.Argb32, (int)scaled(20), (int)Bounds.InnerHeight);
        using var context = genContext(image);
        double middle = image.Width / 2.0, top = image.Height / 2.0 - scaled(2.5);
        context.MoveTo(middle - scaled(5), top);
        context.LineTo(middle + scaled(5), top);
        context.LineTo(middle, top + scaled(6));
        context.ClosePath();
        context.SetSourceRGBA(color);
        context.Fill();
        generateTexture(image, ref picture);
    }
}

/// <summary>A line to type in. Tells its text when the player presses Enter or clicks somewhere else, not for each letter.</summary>
public sealed class UiTextInput : GuiElementTextInput
{
    private readonly Action<string>? onDone, onTyped;
    private string known;
    private LoadedTexture still;
    private string? stillText;

    public UiTextInput(ICoreClientAPI capi, ElementBounds bounds, string value, Action<string>? onDone = null, Action<string>? onTyped = null)
        : base(capi, bounds, null, UiLook.Current.Text)
    {
        this.onDone = onDone;
        this.onTyped = onTyped;
        known = value;
        still = new LoadedTexture(capi);
    }

    /// <summary>Replaces the text, unless the player has typed something that is not finished yet.</summary>
    public void Update(string value)
    {
        bool isUntouched = GetText() == known;
        known = value;
        if (isUntouched && GetText() != value) SetValue(value);
    }

    /// <summary>Tells the text if it is new. Call it before the window closes.</summary>
    public void Finish()
    {
        string text = GetText();
        if (text == known) return;
        known = text;
        onDone?.Invoke(text);
    }

    public override void ComposeTextElements(Context ctx, ImageSurface surface)
    {
        // The game paints its own border along with the rest, so that lands on a surface that nobody sees.
        using var unseen = new ImageSurface(Format.Argb32, (int)(Bounds.drawX + Bounds.OuterWidth) + 8, (int)(Bounds.drawY + Bounds.OuterHeight) + 8);
        using var context = genContext(unseen);
        base.ComposeTextElements(context, unseen);
        using (var glow = UiLook.Current.PaintFocus(highlightBounds.OuterWidth, highlightBounds.OuterHeight)) generateTexture(glow, ref highlightTexture);
        if (GetText() != known) SetValue(known);
        OnTextChanged = onTyped; // Not earlier, because the first text was not typed.
    }

    /// <summary>
    /// The game cuts the text to the field alone and forgets that the field can lie in a part that scrolls. The text would then be seen
    /// outside of the window, and everything after it would be cut to this field.
    /// </summary>
    public override void RenderInteractiveElements(float deltaTime)
    {
        if (!api.Render.ScissorStack.TryPeek(out var visible) || visible == null)
        {
            base.RenderInteractiveElements(deltaTime);
            return;
        }

        double top = Bounds.renderY, bottom = top + Bounds.OuterHeight, visibleBottom = visible.renderY + visible.InnerHeight;
        if (bottom <= visible.renderY || top >= visibleBottom) return;
        if (top < visible.renderY || bottom > visibleBottom)
        {
            RenderStill();
            return;
        }
        base.RenderInteractiveElements(deltaTime);
        api.Render.PushScissor(visible);
        api.Render.PopScissor(); // Puts the border of the scrolling part back.
    }

    // Only the text, for a field that is partly scrolled out of sight.
    private void RenderStill()
    {
        string shown = GetText();
        if (stillText != shown)
        {
            stillText = shown;
            using var image = new ImageSurface(Format.Argb32, Math.Max(1, (int)Bounds.InnerWidth), Math.Max(1, (int)Bounds.InnerHeight));
            using var context = genContext(image);
            Font.SetupContext(context);
            context.MoveTo(3, (int)((image.Height - context.FontExtents.Height) / 2 + context.FontExtents.Ascent));
            context.ShowText(shown);
            generateTexture(image, ref still);
        }
        api.Render.Render2DTexturePremultipliedAlpha(still.TextureId, (int)Bounds.renderX, (int)Bounds.renderY, still.Width, still.Height);
    }

    public override void Dispose()
    {
        base.Dispose();
        still.Dispose();
    }

    public override void OnFocusLost()
    {
        base.OnFocusLost();
        Finish();
    }

    public override void OnKeyDown(ICoreClientAPI api, KeyEvent args)
    {
        if (HasFocus && args.KeyCode is (int)GlKeys.Enter or (int)GlKeys.KeypadEnter)
        {
            args.Handled = true;
            Finish();
            return;
        }
        base.OnKeyDown(api, args);
    }
}

/// <summary>A field for a longer text. It grows with its text, so it belongs into a part that scrolls, see UiWindow.ScrollText.</summary>
public sealed class UiTextArea(ICoreClientAPI capi, ElementBounds bounds, string value, Action<string> onTyped) : GuiElementTextArea(capi, bounds, null, UiLook.Current.Text)
{
    public override void ComposeTextElements(Context ctx, ImageSurface surface)
    {
        using (var unseen = new ImageSurface(Format.Argb32, 1, 1))
        using (var context = genContext(unseen)) base.ComposeTextElements(context, unseen);
        SetValue(value, setCaretPosToEnd: false);
        OnTextChanged = onTyped; // Not earlier, because the first text was not typed.
    }
}

public sealed class UiScrollbar(ICoreClientAPI capi, Action<float> onMoved, ElementBounds bounds) : GuiElementScrollbar(capi, onMoved, bounds)
{
    public const double Width = 12;

    private LoadedTexture groove = new(capi);

    /// <summary>Where the mouse wheel moves this bar. Needed if a window has more than one of them.</summary>
    public ElementBounds? WheelArea { get; init; }

    // Without anything to scroll there is no bar either.
    private bool CanScroll => totalHeight > visibleHeight + 1;

    public override void ComposeElements(Context ctxStatic, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        using (var image = new ImageSurface(Format.Argb32, Math.Max(1, Bounds.OuterWidthInt), Math.Max(1, Bounds.OuterHeightInt)))
        using (var context = genContext(image))
        {
            UiLook.Current.DrawInset(context, 0, 0, image.Width, image.Height);
            generateTexture(image, ref groove);
        }
        RecomposeHandle();
    }

    public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
    {
        int x = api.Input.MouseX, y = api.Input.MouseY;
        if (WheelArea == null || WheelArea.PointInside(x, y) || Bounds.PointInside(x, y)) base.OnMouseWheel(api, args);
    }

    public override void RecomposeHandle()
    {
        Bounds.CalcWorldBounds();
        using var image = new ImageSurface(Format.Argb32, Math.Max(1, (int)Bounds.InnerWidth), Math.Max(1, (int)currentHandleHeight));
        using var context = genContext(image);
        if (CanScroll) UiLook.Current.DrawHandle(context, image.Width, image.Height);
        generateTexture(image, ref handleTexture);
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (!CanScroll) return;
        api.Render.Render2DTexturePremultipliedAlpha(groove.TextureId, (int)Bounds.renderX, (int)Bounds.renderY, groove.Width, groove.Height);
        base.RenderInteractiveElements(deltaTime);
    }

    public override void Dispose()
    {
        base.Dispose();
        groove.Dispose();
    }
}

/// <summary>The title with the cross. Moving the window and remembering its place come from the title bar of the game.</summary>
public sealed class UiTitleBar(ICoreClientAPI capi, string title, GuiComposer composer, Action onClose, ElementBounds bounds)
    : GuiElementDialogTitleBar(capi, title, composer, onClose, UiLook.Current.Title, bounds)
{
    public override void ComposeTextElements(Context ctx, ImageSurface surface)
    {
        // Only the painting of the game is left out, it also finds the places of the icons here.
        using (var unseen = new ImageSurface(Format.Argb32, surface.Width, surface.Height))
        using (var context = genContext(unseen)) base.ComposeTextElements(context, unseen);

        var look = UiLook.Current;
        double logo = Bounds.OuterHeight + scaled(2), textX = Bounds.drawX + scaled(16);
        UiLook.DrawLogo(ctx, api, textX, Bounds.drawY - scaled(1), logo);
        textX += logo + scaled(9);

        look.Title.SetupContext(ctx);
        var extents = ctx.FontExtents;
        double baseline = Bounds.drawY + (Bounds.OuterHeight + extents.Ascent - extents.Descent) / 2;
        ctx.MoveTo(textX + scaled(1.5), baseline + scaled(1.5));
        ctx.SetSourceRGBA(0, 0, 0, 0.7);
        ctx.ShowText(text);
        ctx.MoveTo(textX, baseline);
        ctx.SetSourceRGBA(look.TextColor);
        ctx.ShowText(text);

        DrawIcons(ctx, api, Bounds, hasMenu: false);
    }

    /// <summary>The cross and the menu of a title bar.</summary>
    /// <param name="hasMenu">True to show the menu even if the mouse is always free.</param>
    internal static void DrawIcons(Context context, ICoreClientAPI api, ElementBounds bounds, bool hasMenu)
    {
        double size = scaled(unscaledCloseIconSize), right = bounds.drawX + bounds.OuterWidth, top = bounds.drawY + scaled(7);
        var color = UiLook.Current.TextColor;
        context.SetSourceRGBA(color);
        api.Gui.Icons.DrawCross(context, right - size - scaled(12), top, scaled(2), size);
        if (!hasMenu && api.Settings.Bool["immersiveMouseMode"]) return;
        double menu = scaled(unscaledCloseIconSize + 2);
        api.Gui.Icons.Drawmenuicon_svg(context, (int)(right - size - menu - scaled(20)), (int)top + 1, (int)menu, (int)menu, color);
    }
}
