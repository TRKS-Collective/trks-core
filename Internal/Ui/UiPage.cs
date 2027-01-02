using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TrksCore.Internal.Ui;

/// <summary>
/// Puts the parts of a window together. Positions start in the upper left corner of the page, in the units of the layout, and the
/// size of the interface that the player chose is added by the game. Parts with a key can be found again with Get.
/// </summary>
public sealed class UiPage
{
    private readonly ICoreClientAPI capi;
    private readonly Action<GuiElement, string?, bool> add;
    private readonly Dictionary<string, GuiElement> parts;
    private readonly double left, top;

    internal UiPage(ICoreClientAPI capi, double left, double top, double width, double height, Dictionary<string, GuiElement> parts, Action<GuiElement, string?, bool> add)
    {
        this.capi = capi;
        this.left = left;
        this.top = top;
        this.parts = parts;
        this.add = add;
        Width = width;
        Height = height;
    }

    public double Width { get; }

    public double Height { get; }

    /// <returns>The height of the text.</returns>
    public double Text(double x, double y, double width, string text, CairoFont? font = null, EnumTextOrientation align = EnumTextOrientation.Left)
    {
        font ??= UiLook.Current.Text;
        double height = HeightOf(text, font, width);
        Add(new GuiElementStaticText(capi, text, align, At(x, y, width, height), font));
        return height;
    }

    public double Muted(double x, double y, double width, string text) => Text(x, y, width, text, UiLook.Current.Muted);

    /// <summary>A title with a thin line below.</summary>
    /// <returns>The height with the space that belongs to it.</returns>
    public double Heading(double x, double y, double width, string text)
    {
        Text(x, y, width, text, UiLook.Current.Heading);
        Add(new UiDrawing(capi, At(x, y + 26, width, 2), (context, left, top, width, _) => UiLook.Current.DrawLine(context, left, top, width)));
        return 38;
    }

    /// <summary>A text that changes while the window is open, with GuiElementDynamicText.SetNewText.</summary>
    public GuiElementDynamicText ChangingText(double x, double y, double width, double height, string text, CairoFont? font = null, string? key = null)
        => Add(new GuiElementDynamicText(capi, text, font ?? UiLook.Current.Text, At(x, y, width, height)), key, true);

    public void Inset(double x, double y, double width, double height)
        => Add(new UiDrawing(capi, At(x, y, width, height), (context, left, top, width, height) => UiLook.Current.DrawInset(context, left, top, width, height)));

    /// <summary>A thin line between two rows.</summary>
    public void Divider(double x, double y, double width)
        => Add(new UiDrawing(capi, At(x, y, width, 1), (context, left, top, width, _) => UiLook.Current.DrawDivider(context, left, top, width)));

    /// <summary>A row that gets lighter under the mouse pointer. Add it before the buttons and fields that lie on it.</summary>
    /// <param name="onPointed">Runs when the pointer comes onto it, to explain it somewhere.</param>
    public void Row(double x, double y, double width, double height, Action onPointed)
        => Add(new UiRow(capi, At(x, y, width, height), onPointed), isInteractive: true);

    /// <summary>The caps of the keys that the player has set for something, such as "Ctrl" and "P".</summary>
    /// <param name="hotkey">The code it was registered with.</param>
    /// <returns>The width, or 0 if there is no such key.</returns>
    public double Keys(double x, double y, string hotkey)
    {
        var mapping = capi.Input.GetHotKeyByCode(hotkey)?.CurrentMapping;
        if (mapping == null) return 0;
        var font = UiLook.Current.KeyFont;
        double left = x;
        foreach (string key in mapping.ToString().Split(" + ", StringSplitOptions.RemoveEmptyEntries))
        {
            double width = Math.Max(24, font.GetTextExtents(key).XAdvance / RuntimeEnv.GUIScale + 16);
            Add(new UiDrawing(capi, At(left, y, width, 24), (context, left, top, width, height) => UiLook.Current.DrawKey(context, left, top, width, height)));
            Text(left, y + 2.5, width + 1, key, font, EnumTextOrientation.Center);
            left += width + 5;
        }
        return left - x - 5;
    }

    /// <param name="share">From 0 to 1.</param>
    /// <param name="color">The colour for everything that is switched on if it is missing.</param>
    public void Bar(double x, double y, double width, double share, double[]? color = null, double height = 15)
        => Add(new UiDrawing(capi, At(x, y, width, height), (context, left, top, width, height) => UiLook.Current.DrawBar(context, left, top, width, height, share, color ?? UiLook.Current.AccentColor)));

    public UiButton Button(double x, double y, double width, string text, Action onClick, UiButtonKind kind = UiButtonKind.Normal, string? key = null)
        => Add(new UiButton(capi, At(x, y, width, 32), text, onClick, kind), key, true);

    /// <summary>Pages next to each other. They continue in a second row if the names are too long for one.</summary>
    /// <param name="dividedFrom">The tab that starts a new row with a few words in front, because it and the following ones are something else.</param>
    /// <returns>The height with the space that belongs to it.</returns>
    public double Tabs(double x, double y, double width, IReadOnlyList<(string Value, string Name)> tabs, string selected, Action<string> onClick, string? dividedFrom = null, string divider = "")
    {
        const double height = 32;
        double left = 0, row = y;
        foreach (var (value, name) in tabs)
        {
            double size = UiLook.Current.ButtonFont.GetTextExtents(name).XAdvance / RuntimeEnv.GUIScale + 24;
            if (value == dividedFrom && divider != "")
            {
                double space = UiLook.Current.Muted.GetTextExtents(divider).XAdvance / RuntimeEnv.GUIScale + 4;
                if (left > 0) row += height;
                Muted(x, row + 8, space, divider);
                left = space;
            }
            else if (left > 0 && left + size > width) (left, row) = (0, row + height);
            Add(new UiButton(capi, At(x + left, row, size, height), name, () => onClick(value), UiButtonKind.TopTab) { IsSelected = value == selected }, null, true);
            left += size + 2;
        }
        return row + height - y + 8;
    }

    public UiSwitch Switch(double x, double y, bool isOn, Action<bool> onChanged, string? key = null)
        => Add(new UiSwitch(capi, At(x, y, UiSwitch.Width, UiSwitch.Height), isOn, onChanged), key, true);

    public UiChoice Choice(double x, double y, double width, IReadOnlyList<string> values, string value, Action<string> onChanged, string? key = null, IReadOnlyList<string>? names = null)
        => Add(new UiChoice(capi, At(x, y, width, 30), values, value, onChanged, names), key, true);

    public UiSlider Slider(double x, double y, double width, int value, int min, int max, string unit, Action<int> onChanged, string? key = null)
        => Add(new UiSlider(capi, At(x, y, width, 20), value, min, max, unit, onChanged), key, true);

    /// <param name="names">What the player reads for each value.</param>
    public UiDropDown DropDown(double x, double y, double width, string[] values, string[] names, string value, Action<string> onChanged, string? key = null)
        => Add(new UiDropDown(capi, At(x, y, width, 30), values, names, Math.Max(0, Array.IndexOf(values, value)), onChanged), key, true);

    /// <summary>The bar for a list that draws its own lines, such as a RowList. Tell it the heights with SetHeights.</summary>
    /// <param name="wheelArea">The list, if the window has more than one bar.</param>
    public UiScrollbar Scrollbar(double x, double y, double height, Action<float> onMoved, string key, ElementBounds? wheelArea = null)
        => Add(new UiScrollbar(capi, onMoved, At(x, y, UiScrollbar.Width, height)) { WheelArea = wheelArea }, key, true);

    /// <summary>The slots of an inventory. The window has to call OnGuiClosed of it when it closes.</summary>
    public GuiElementItemSlotGrid Slots(double x, double y, IInventory inventory, int columns, int rows, Action<object> sendPacket, string key)
    {
        double size = GuiElementPassiveItemSlot.unscaledSlotSize + GuiElementItemSlotGridBase.unscaledSlotPadding;
        return Add(new GuiElementItemSlotGrid(capi, inventory, sendPacket, columns, null, At(x, y, columns * size, rows * size)), key, true);
    }

    /// <param name="onDone">Gets the text after Enter or a click somewhere else.</param>
    /// <param name="onTyped">Gets it after each letter.</param>
    public UiTextInput Input(double x, double y, double width, string value, Action<string>? onDone = null, Action<string>? onTyped = null, string? key = null, string? placeholder = null)
    {
        Add(new UiDrawing(capi, At(x, y, width, 30), (context, left, top, width, height) => UiLook.Current.DrawInput(context, left, top, width, height)));
        var input = Add(new UiTextInput(capi, At(x + 7, y + 1, width - 14, 28), value, onDone, onTyped), key, true);
        if (placeholder != null) input.SetPlaceHolderText(placeholder);
        return input;
    }

    /// <summary>A small explanation that appears under the mouse pointer.</summary>
    public void Hint(double x, double y, double width, double height, string text)
        => Add(new GuiElementHoverText(capi, text, UiLook.Current.Text.WithFontSize(14), 300, At(x, y, width, height), UiLook.Current.HintBackground), isInteractive: true);

    public T? Get<T>(string key) where T : GuiElement => parts.GetValueOrDefault(key) as T;

    /// <summary>All parts of a kind, also the ones without a key.</summary>
    internal IEnumerable<T> All<T>() => parts.Values.OfType<T>();

    /// <summary>For parts that are not in here, such as a RowList. The bounds come from At.</summary>
    public T Add<T>(T element, string? key = null, bool isInteractive = false) where T : GuiElement
    {
        key ??= "part" + parts.Count;
        parts[key] = element;
        add(element, key, isInteractive);
        return element;
    }

    public ElementBounds At(double x, double y, double width, double height) => ElementBounds.Fixed(left + x, top + y, width, height);

    public double HeightOf(string text, CairoFont font, double width) => capi.Gui.Text.GetMultilineTextHeight(font, text, GuiElement.scaled(width)) / RuntimeEnv.GUIScale;
}
