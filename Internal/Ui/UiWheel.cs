using System;
using System.Collections.Generic;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace TrksCore.Internal.Ui;

/// <summary>One part of a UiWheel.</summary>
/// <param name="About">One sentence that stands in the middle while the mouse is on this part.</param>
/// <param name="ClosesWheel">False for a part that shows other parts.</param>
public sealed record UiWheelPart(UiIconKind Icon, string Name, string About, Action OnChosen, bool IsPossible = true, bool ClosesWheel = true);

/// <summary>What the middle of a UiWheel says.</summary>
/// <param name="Name">For whom the wheel is.</param>
/// <param name="Share">Shown as a ring, from 0 to 1, for example the health. Null without a ring.</param>
/// <param name="Value">The same as text.</param>
/// <param name="Hint">How to change to somebody else. Empty if that is not possible.</param>
public sealed record UiWheelMiddle(string Name, string State = "", double? Share = null, string Value = "", string Hint = "");

/// <summary>
/// A wheel of leather in the middle of the screen with things to choose, for quick orders. The mod derives from it and says which parts there
/// are. A click on the middle or the mouse wheel asks for the next one, a click outside closes it. Call Rebuild when something changed.
/// </summary>
public abstract class UiWheel(ICoreClientAPI capi) : GuiDialog(capi)
{
    /// <summary>Half of the size of the parts, without the leather around them.</summary>
    internal const double OuterRadius = 212, EdgeWidth = 13, InnerRadius = 104, InnerEdge = 8;

    private const double Size = 448, IconSize = 13, MaxTextWidth = 82, AboutWidth = 152;
    private const int Middle = -1, Outside = -2;

    private IReadOnlyList<UiWheelPart> parts = [];
    private UiWheelMiddle middle = new("");
    private int hovered = Middle;

    // The leather takes the longest to paint, so it is kept while only the mouse moves.
    private ImageSurface? ground;

    /// <summary>A name that no other window has.</summary>
    protected abstract string WheelId { get; }

    /// <summary>Clockwise, the first one is at the top.</summary>
    protected abstract IReadOnlyList<UiWheelPart> Parts { get; }

    protected abstract UiWheelMiddle MiddleText { get; }

    /// <summary>The player wants the next (1) or the one before (-1).</summary>
    protected virtual void OnNext(int step)
    {
    }

    public override string ToggleKeyCombinationCode => null!;

    public override bool PrefersUngrabbedMouse => true;

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        hovered = Middle;
        Rebuild();
    }

    /// <summary>Asks for the parts and the middle again and paints them.</summary>
    protected internal void Rebuild()
    {
        parts = Parts;
        middle = MiddleText;
        if (hovered >= parts.Count) hovered = Middle;
        ground?.Dispose();
        ground = null;
        Compose();
    }

    public override void OnGuiClosed()
    {
        base.OnGuiClosed();
        ground?.Dispose();
        ground = null;
    }

    // ---- The mouse ----

    /// <summary>The number of the part, or Middle or Outside.</summary>
    private int PartAt(int mouseX, int mouseY)
    {
        var bounds = SingleComposer.Bounds;
        double x = (mouseX - bounds.absX - bounds.OuterWidth / 2) / RuntimeEnv.GUIScale, y = (mouseY - bounds.absY - bounds.OuterHeight / 2) / RuntimeEnv.GUIScale;
        double distance = Math.Sqrt(x * x + y * y);
        if (distance < InnerRadius) return Middle;
        if (distance > OuterRadius + 5 || parts.Count == 0) return Outside;

        // The angle from the top, clockwise.
        double angle = GameMath.Mod(Math.Atan2(x, -y) + Math.PI / parts.Count, 2 * Math.PI);
        return (int)(angle / (2 * Math.PI) * parts.Count) % parts.Count;
    }

    public override void OnMouseMove(MouseEvent args)
    {
        base.OnMouseMove(args);
        int part = PartAt(args.X, args.Y);
        if (part == hovered) return;
        hovered = part;
        Compose();
    }

    public override void OnMouseDown(MouseEvent args)
    {
        args.Handled = true;
        int part = PartAt(args.X, args.Y);
        if (part == Outside) TryClose();
        else if (part == Middle) OnNext(args.Button == EnumMouseButton.Right ? -1 : 1);
        else if (parts[part].IsPossible) Choose(parts[part]);
    }

    public override void OnMouseWheel(MouseWheelEventArgs args)
    {
        OnNext(args.DeltaYInt > 0 ? -1 : 1);
        args.SetHandled();
    }

    private void Choose(UiWheelPart part)
    {
        if (part.ClosesWheel) TryClose();
        else capi.Gui.PlaySound("menubutton_press");
        part.OnChosen();
    }

    // ---- Drawing it ----

    private void Compose()
    {
        SingleComposer?.Dispose();
        SingleComposer = capi.Gui.CreateCompo(WheelId, ElementBounds.Fixed(EnumDialogArea.CenterMiddle, 0, 0, Size, Size))
            .AddStaticElement(new UiDrawing(capi, ElementBounds.Fixed(0, 0, Size, Size), (context, x, y, width, height) => Draw(context, x + width / 2, y + height / 2)))
            .Compose();
    }

    private void Draw(Context context, double x, double y)
    {
        var look = UiLook.Current;
        int lit = hovered >= 0 && parts[hovered].IsPossible ? hovered : -1;
        PaintGround(context, look, x, y);
        if (lit >= 0) look.DrawWheelPart(context, x, y, parts.Count, lit);

        // With many parts the names have less room.
        const double middleOfParts = (InnerRadius + InnerEdge + OuterRadius - EdgeWidth) / 2;
        double radius = GuiElement.scaled(middleOfParts), textWidth = Math.Min(MaxTextWidth, 2 * Math.PI * middleOfParts / parts.Count - 14);
        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            double angle = i * 2 * Math.PI / parts.Count, partX = x + Math.Sin(angle) * radius, partY = y - Math.Cos(angle) * radius;
            double alpha = part.IsPossible ? 1 : 0.35;
            var font = look.Name.WithFontSize(13).WithColor(Faded(look.TextColor, alpha));
            var lines = Wrap(context, font, part.Name, textWidth, 2);
            double iconY = partY - GuiElement.scaled(lines.Count > 1 ? 20 : 13);
            UiIcon.Draw(context, part.Icon, partX, iconY, GuiElement.scaled(IconSize), i == lit ? look.AccentColor : look.TextColor, alpha * 0.92);
            Write(context, font, lines, partX, partY + GuiElement.scaled(lines.Count > 1 ? 15 : 16));
        }
        DrawMiddle(context, look, x, y);
    }

    private void PaintGround(Context context, UiLook look, double x, double y)
    {
        int size = (int)Math.Ceiling(GuiElement.scaled(Size));
        if (ground?.Width != size)
        {
            ground?.Dispose();
            ground = new ImageSurface(Format.Argb32, size, size);
            using var painter = GuiElement.GenContext(ground);
            look.DrawWheel(painter, capi, size / 2.0, size / 2.0, parts.Count);
        }
        context.SetSourceSurface(ground, (int)(x - size / 2.0), (int)(y - size / 2.0));
        context.Paint();
    }

    private void DrawMiddle(Context context, UiLook look, double x, double y)
    {
        look.DrawWheelMiddle(context, x, y, middle.Share, isLit: hovered == Middle && middle.Hint != "");
        double S(double size) => GuiElement.scaled(size);
        void One(CairoFont font, string text, double offset, int lines = 1) => Write(context, font, Wrap(context, font, text, AboutWidth, lines), x, y + S(offset));

        if (hovered < 0)
        {
            One(look.Title.WithFontSize(21), middle.Name, -34);
            One(look.Muted, middle.State, -8);
            One(look.Name.WithFontSize(14), middle.Value, 14);
            One(look.Muted.WithFontSize(12), middle.Hint, 48, 2);
            return;
        }
        var part = parts[hovered];
        // The circle is narrow up here. If both do not fit, the name is enough.
        var small = look.Muted.WithFontSize(12);
        string both = middle.State == "" ? middle.Name : $"{middle.Name}, {middle.State}";
        small.SetupContext(context);
        One(small, context.TextExtents(both).XAdvance <= S(AboutWidth) ? both : middle.Name, -60);
        One(look.Heading, part.Name, -35);
        One(look.Text.WithFontSize(13), part.About, 10, 4);
        One(look.Muted.WithFontSize(12), middle.Value, 62);
    }

    private static double[] Faded(double[] color, double alpha) => [color[0], color[1], color[2], alpha];

    /// <summary>Breaks the text into lines. What does not fit into the last one gets cut.</summary>
    private static List<string> Wrap(Context context, CairoFont font, string text, double width, int maxLines)
    {
        font.SetupContext(context);
        bool Fits(string line) => context.TextExtents(line).XAdvance <= GuiElement.scaled(width);

        var lines = new List<string>();
        string current = "";
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string longer = current == "" ? word : $"{current} {word}";
            if (current == "" || Fits(longer) || lines.Count == maxLines - 1) current = longer;
            else
            {
                lines.Add(current);
                current = word;
            }
        }
        if (current != "") lines.Add(current);
        for (int i = 0; i < lines.Count; i++)
        {
            if (Fits(lines[i])) continue;
            int length = lines[i].Length - 1;
            while (length > 1 && !Fits(lines[i][..length].TrimEnd() + "…")) length--;
            lines[i] = lines[i][..length].TrimEnd() + "…";
        }
        return lines;
    }

    /// <summary>Writes the lines around their middle.</summary>
    private static void Write(Context context, CairoFont font, List<string> lines, double x, double y)
    {
        font.SetupContext(context);
        double lineHeight = GuiElement.scaled(font.UnscaledFontsize * 1.22), baseline = y - lineHeight * (lines.Count - 1) / 2 + GuiElement.scaled(font.UnscaledFontsize) * 0.35;
        foreach (string line in lines)
        {
            context.NewPath();
            context.MoveTo(x - context.TextExtents(line).XAdvance / 2, baseline);
            context.ShowText(line);
            baseline += lineHeight;
        }
        context.NewPath();
    }
}
