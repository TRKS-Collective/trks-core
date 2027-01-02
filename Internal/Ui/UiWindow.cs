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
    private readonly List<(UiTextArea Area, UiScrollbar Bar, float Visible)> textAreas = new();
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

    /// <summary>Runs after Build, when all parts are ready. For heights of lists and for the field that gets the cursor.</summary>
    protected virtual void OnBuilt(UiPage page)
    {
    }

    /// <summary>Where the window is until the player moves it. In the middle of the screen unless this is overridden.</summary>
    protected virtual ElementBounds PlaceOf(double width, double height) => ElementBounds.Fixed(0, 0, width, height).WithAlignment(EnumDialogArea.CenterMiddle);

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

    /// <summary>Paints the window again after the player chose another look.</summary>
    internal void Refresh()
    {
        if (!IsOpened()) return;
        FinishTyping();
        Rebuild();
    }

    /// <param name="toTop">True if the window shows something else now, so the old scroll position means nothing.</param>
    protected void Rebuild(bool toTop = false)
    {
        if (toTop) scrolled = 0;
        float before = scrolled;
        var look = UiLook.Current;
        var (width, height) = ContentSize;
        double outerWidth = width + 2 * look.Padding, outerHeight = look.TitleHeight + look.Padding + height + look.Padding;
        double barHeight = GuiStyle.TitleBarHeight, barY = (look.TitleHeight - barHeight) / 2;

        SingleComposer?.Dispose();
        parts.Clear();
        scrollArea = null;
        textAreas.Clear();
        composer = capi.Gui.CreateCompo(WindowId, PlaceOf(outerWidth, outerHeight));
        composer.AddStaticElement(new UiDrawing(capi, ElementBounds.Fixed(0, 0, outerWidth, outerHeight), (context, _, _, w, h) => look.DrawWindow(context, capi, w, h, GuiElement.scaled(look.TitleHeight))));
        composer.AddInteractiveElement(new UiTitleBar(capi, Title, composer, () => TryClose(), ElementBounds.Fixed(8, barY, outerWidth - 16, barHeight)));

        Page = new UiPage(capi, look.Padding, look.TitleHeight + look.Padding, width, height, parts, (element, key, isInteractive) =>
        {
            if (isInteractive) composer.AddInteractiveElement(element, key);
            else composer.AddStaticElement(element, key);
        });
        Build(Page);
        GuiElementItemSlotGridBase.UpdateLastSlotGridFlag(composer); // The game does this when it adds slots itself.
        SingleComposer = composer.Compose(focusFirstElement: false);

        RestoreScroll(before);
        foreach (var (area, bar, visible) in textAreas) bar.SetHeights(visible, HeightOf(area));
        OnBuilt(Page);
    }

    private void RestoreScroll(float before)
    {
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

    /// <summary>Puts the cursor into a field.</summary>
    protected void Focus(string key)
    {
        if (Page?.Get<GuiElement>(key) is { } part) SingleComposer.FocusElement(part.TabIndex);
    }

    /// <summary>Shows a short message in a changing text of the page, red if something went wrong.</summary>
    protected void ShowMessage(string text, bool isError, string key)
    {
        if (Page?.Get<GuiElementDynamicText>(key) is not { } line) return;
        line.Font.Color = isError ? GuiStyle.ErrorTextColor : GuiStyle.SuccessTextColor;
        line.SetNewText(text, forceRedraw: true);
    }

    /// <summary>A field for a longer text that scrolls along while the player writes.</summary>
    protected UiTextArea ScrollText(UiPage page, double x, double y, double width, double height, string value, Action<string> onTyped, string key)
    {
        double inner = width - UiScrollbar.Width - 6;
        page.Inset(x, y, inner, height);
        var visible = page.At(x + 5, y + 4, inner - 10, height - 8);
        UiScrollbar? bar = null;
        UiTextArea? area = null;
        area = new UiTextArea(capi, ElementBounds.Fixed(0, 0, inner - 10, height - 8), value, text =>
        {
            bar!.SetNewTotalHeight(HeightOf(area!));
            onTyped(text);
        });
        parts[key] = area;
        composer!.BeginClip(visible).AddInteractiveElement(area, key).EndClip();

        bar = page.Scrollbar(x + width - UiScrollbar.Width, y, height, offset =>
        {
            area.Bounds.fixedY = -offset / RuntimeEnv.GUIScale;
            area.Bounds.CalcWorldBounds();
        }, key + "-bar", visible);
        area.OnCursorMoved = (left, top) =>
        {
            bar.EnsureVisible(left, top);
            bar.EnsureVisible(left, top + area.Font.GetFontExtents().Height + GuiElement.scaled(12));
        };
        textAreas.Add((area, bar, (float)GuiElement.scaled(height - 8)));
        return area;
    }

    // The game makes the field itself higher than its text if the player has a larger interface.
    private static float HeightOf(UiTextArea area) => (float)(area.GetLines().Count * area.Font.GetFontExtents().Height + GuiElement.scaled(12));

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
