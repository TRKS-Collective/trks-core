using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;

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
        DrawText(context, look.ButtonFont, text, space, width - 2 * space, height, isTab ? 0 : 0.5);
        if (Enabled) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(0.4);
    }

    protected override void OnClick(int x) => onClick();
}

/// <summary>On or off.</summary>
public sealed class UiSwitch(ICoreClientAPI capi, ElementBounds bounds, bool isOn, Action<bool> onChanged) : UiControl(capi, bounds)
{
    public const double Width = 52, Height = 24;

    public bool IsOn { get; set; } = isOn;

    protected override object State => (IsOn, IsHovered);

    protected override void Draw(Context context, double width, double height) => UiLook.Current.DrawSwitch(context, width, height, IsOn, IsHovered);

    protected override void OnClick(int x)
    {
        IsOn = !IsOn;
        onChanged(IsOn);
    }
}

/// <summary>One of a few words. A click on the left side goes back, everywhere else it goes on.</summary>
public sealed class UiChoice(ICoreClientAPI capi, ElementBounds bounds, IReadOnlyList<string> values, string value, Action<string> onChanged) : UiControl(capi, bounds)
{
    /// <summary>Can also be a word that is not in the list, if it came from a file.</summary>
    public string Value { get; set; } = value;

    protected override object State => (Value, IsHovered);

    protected override void Draw(Context context, double width, double height)
    {
        var look = UiLook.Current;
        look.DrawInset(context, 0, 0, width, height);
        double arrow = scaled(24);
        DrawText(context, look.Text, Value, arrow, width - 2 * arrow, height, 0.5);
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

    private static void DrawArrow(Context context, double x, double y, double size)
    {
        context.MoveTo(x - size / 2, y - Math.Abs(size));
        context.LineTo(x + size / 2, y);
        context.LineTo(x - size / 2, y + Math.Abs(size));
        context.ClosePath();
        context.Fill();
    }
}

/// <summary>A line to type in. Tells its text when the player presses Enter or clicks somewhere else, not for each letter.</summary>
public sealed class UiTextInput : GuiElementTextInput
{
    private readonly Action<string>? onDone;
    private string known;

    public UiTextInput(ICoreClientAPI capi, ElementBounds bounds, string value, Action<string>? onDone = null, Action<string>? onTyped = null)
        : base(capi, bounds, onTyped, UiLook.Current.Text)
    {
        this.onDone = onDone;
        known = value;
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
        if (GetText() != known) SetValue(known);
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

public sealed class UiScrollbar(ICoreClientAPI capi, Action<float> onMoved, ElementBounds bounds) : GuiElementScrollbar(capi, onMoved, bounds)
{
    public const double Width = 12;

    private LoadedTexture groove = new(capi);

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
        double size = scaled(unscaledCloseIconSize), right = Bounds.drawX + Bounds.OuterWidth, top = Bounds.drawY + scaled(7);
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

        ctx.SetSourceRGBA(look.TextColor);
        api.Gui.Icons.DrawCross(ctx, right - size - scaled(12), top, scaled(2), size);
        if (!api.Settings.Bool["immersiveMouseMode"])
        {
            double menu = scaled(unscaledCloseIconSize + 2);
            api.Gui.Icons.Drawmenuicon_svg(ctx, (int)(right - size - menu - scaled(20)), (int)top + 1, (int)menu, (int)menu, look.TextColor);
        }
    }
}
