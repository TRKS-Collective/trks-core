using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Config;

namespace TrksCore.Internal.Ui;

/// <summary>
/// A window in the look of the TRKS mods. A mod derives from it, says how big the content is and fills it in Build. Rebuild shows the
/// window again after something changed that needs other parts, and keeps the scroll position.
/// </summary>
public abstract class UiWindow(ICoreClientAPI capi) : GuiDialog(capi)
{
    private sealed record ScrollArea(GuiElementContainer Content, ElementBounds Visible, UiScrollbar Bar);

    private readonly Dictionary<string, GuiElement> parts = new();
    private GuiComposer? composer;
    private ScrollArea? scrollArea;
    private float scrolled; // in real pixels

    /// <summary>A name that no other window has. The game remembers the place of the window under it.</summary>
    protected abstract string WindowId { get; }

    protected abstract string Title { get; }

    /// <summary>Size of the content, without border and title.</summary>
    protected abstract (double Width, double Height) ContentSize { get; }

    /// <summary>The window handles its key itself unless this is overridden.</summary>
    public override string ToggleKeyCombinationCode => null!;

    public override bool PrefersUngrabbedMouse => true;

    /// <summary>The page that is on the screen. Null until the window opens for the first time.</summary>
    protected UiPage? Page { get; private set; }

    protected abstract void Build(UiPage page);

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        Rebuild();
    }

    public override void OnGuiClosed()
    {
        FinishTyping();
        base.OnGuiClosed();
    }

    /// <param name="toTop">True if the window shows something else now, so the old scroll position means nothing.</param>
    protected void Rebuild(bool toTop = false)
    {
        if (toTop) scrolled = 0;
        float before = scrolled;
        var look = UiLook.Current;
        var (width, height) = ContentSize;
        double outerWidth = width + 2 * look.Padding, outerHeight = look.TitleHeight + look.Padding + height + look.Padding;
        double barHeight = GuiStyle.TitleBarHeight, barY = (look.TitleHeight + 7 - barHeight) / 2;

        SingleComposer?.Dispose();
        parts.Clear();
        scrollArea = null;
        var window = ElementBounds.Fixed(0, 0, outerWidth, outerHeight).WithAlignment(EnumDialogArea.CenterMiddle);
        composer = capi.Gui.CreateCompo(WindowId, window);
        composer.AddStaticElement(new UiDrawing(capi, ElementBounds.Fixed(0, 0, outerWidth, outerHeight), (context, _, _, w, h) => look.DrawWindow(context, capi, w, h, GuiElement.scaled(look.TitleHeight))));
        composer.AddInteractiveElement(new UiTitleBar(capi, Title, composer, () => TryClose(), ElementBounds.Fixed(8, barY, outerWidth - 16, barHeight)));

        Page = new UiPage(capi, look.Padding, look.TitleHeight + look.Padding, width, height, parts, (element, key, isInteractive) =>
        {
            if (isInteractive) composer.AddInteractiveElement(element, key);
            else composer.AddStaticElement(element, key);
        });
        Build(Page);
        SingleComposer = composer.Compose(focusFirstElement: false);

        if (scrollArea == null) return;
        float visible = (float)scrollArea.Visible.InnerHeight, total = (float)scrollArea.Content.Bounds.OuterHeight;
        scrollArea.Bar.SetHeights(visible, total);
        scrollArea.Bar.CurrentYPosition = Math.Clamp(before, 0, Math.Max(0, total - visible));
        scrollArea.Bar.TriggerChanged();
    }

    /// <summary>Takes over what the player typed into the fields but did not confirm yet.</summary>
    protected void FinishTyping()
    {
        foreach (var input in parts.Values.OfType<UiTextInput>().ToList()) input.Finish();
    }

    /// <summary>A part of the page that scrolls. A window can have one of them. Call it last, its fields come after all others with the tab key.</summary>
    /// <param name="build">Fills it. It becomes as high as its lowest part.</param>
    protected void Scroll(UiPage page, double x, double y, double width, double height, Action<UiPage> build)
    {
        double inner = width - UiScrollbar.Width - 10;
        var visible = page.At(x, y, inner, height);
        var content = new GuiElementContainer(capi, ElementBounds.Fixed(0, 0, inner, height)) { Tabbable = true, unscaledCellSpacing = 0 };
        composer!.BeginClip(visible).AddInteractiveElement(content).EndClip();
        build(new UiPage(capi, 0, 0, inner, height, parts, (element, _, _) => content.Add(element)));

        var bar = new UiScrollbar(capi, value =>
        {
            scrolled = value;
            content.Bounds.fixedY = -value / RuntimeEnv.GUIScale;
            content.Bounds.CalcWorldBounds();
        }, page.At(x + width - UiScrollbar.Width, y, UiScrollbar.Width, height));
        page.Add(bar, isInteractive: true);
        scrollArea = new ScrollArea(content, visible, bar);
    }
}
