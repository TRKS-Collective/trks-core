using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>The colours of the materials. Few of them, so the text stands out: browns, one metal, and gold only for what matters.</summary>
/// <param name="Edge">The leather around the window.</param>
/// <param name="Belt">The lighter leather of the title and the buttons.</param>
/// <param name="Inside">The surface inside of the edge.</param>
/// <param name="Field">The dark areas that text, slots and input fields lie in.</param>
/// <param name="Thread">The lace around the edge and the thread of the seams.</param>
/// <param name="Grain">How much of the leather's structure shows inside, from 0 to 1. The edge and the title show more of it.</param>
public sealed record LeatherColors(string Edge, string Belt, string Inside, string Field, string Primary, string Thread, string Metal, double Grain);

/// <summary>
/// The bag of somebody who travels at night: calm leather, a sewn edge, the title on a belt, and the paws of the wolf and the raccoon from
/// our logo in the lower corners. The structure of the leather is only for the edge. Everything that is read lies on dark, smooth areas.
/// </summary>
public class LeatherLook(LeatherColors colors) : UiLook
{
    public static readonly LeatherColors Brown = new("3b271c", "5d4030", "4b3629", "1f1611", "8a5429", "a48462", "a68a5c", Grain: 0.12);
    public static readonly LeatherColors Black = new("3e2a1e", "35271e", "1f1916", "13100e", "7a4826", "937353", "a87850", Grain: 0.04);
    public static readonly LeatherColors Night = new("3b2a21", "503a2e", "2a2c3d", "14151e", "86522b", "a08568", "8f8a8c", Grain: 0.1);

    /// <summary>How wide the leather around a window is, and how far the patches in its corners reach.</summary>
    public const double EdgeWidth = 9, PatchSize = 28;

    private const double EdgeGrain = 0.34;

    private static readonly AssetLocation Leather = new("trkscore", "gui/leather.png");
    private static readonly double[] Ivory = Hex("f3e8d6"), Sand = Hex("b3a28d"), Gold = Hex("e8b45c");
    private static readonly Color Dark = new(0.045, 0.025, 0.02, 0.9);

    private readonly double[] leather = Hex(colors.Edge), button = Hex(colors.Belt), primary = Hex(colors.Primary), inside = Hex(colors.Inside), pocket = Hex(colors.Field), thread = Hex(colors.Thread), metal = Hex(colors.Metal);

    public override double[] TextColor => Ivory;

    public override double[] MutedColor => Sand;

    public override double[] AccentColor => Gold;

    public override double[] FieldColor => inside;

    public override double TitleHeight => 44;

    protected override string TitleFontName => GuiStyle.DecorativeFontName;

    public double[] LeatherColor => leather;

    public double[] BeltColor => button;

    public double[] SlotColor => pocket;

    public override void DrawWindow(Context context, ICoreClientAPI api, double width, double height, double titleHeight)
    {
        DrawBag(context, api, 0, titleHeight / 2, width, height - titleHeight / 2, S(EdgeWidth));
        DrawBelt(context, api, 0, 0, width, titleHeight);
    }

    /// <summary>A calm surface with an edge of leather.</summary>
    /// <param name="edge">How wide the leather is. A narrow one has no patches in the corners.</param>
    public void DrawBag(Context context, ICoreClientAPI api, double x, double y, double width, double height, double edge, bool hasTitle = true)
    {
        // The belt is a little wider than the bag.
        double side = hasTitle ? S(3) : 0, round = S(hasTitle ? 11 : 6);
        x += side;
        width -= 2 * side;
        DrawMaterial(context, api, x, y, width, height, round, leather, EdgeGrain);
        double left = x + edge, top = y + edge, innerWidth = width - 2 * edge, innerHeight = height - 2 * edge;
        if (innerWidth < S(4) || innerHeight < S(4)) return;
        double innerRound = Math.Max(S(2), round - S(3));
        DrawMaterial(context, api, left, top, innerWidth, innerHeight, innerRound, inside, colors.Grain);
        // The edge lies higher and throws a shadow.
        for (int i = 0; i < 4; i++) Border(context, left + S(i), top + S(i), innerWidth - S(2 * i), innerHeight - S(2 * i), innerRound, S(1.3), new Color(0, 0, 0, 0.3 - 0.07 * i));
        Border(context, left - S(0.7), top - S(0.7), innerWidth + S(1.4), innerHeight + S(1.4), innerRound, S(1.2), Dark);
        DrawLace(context, x, y, width, height, edge);
        Border(context, x, y, width, height, round, S(1.2), Dark);
        if (!hasTitle || width < S(130) || height < S(90)) return;
        DrawPatch(context, api, x, y + height, 1, PressWolfPaw);
        DrawPatch(context, api, x + width, y + height, -1, PressRaccoonPaw);
    }

    // A strip of raw leather that goes around the edge again and again, so it lies across it at an angle.
    private void DrawLace(Context context, double x, double y, double width, double height, double edge)
    {
        double step = S(15), lean = edge * 0.55, from = edge * 0.02, to = edge * 0.9;
        context.Save();
        context.LineCap = LineCap.Round;
        void Side(double length, System.Func<double, double, (double X, double Y)> place)
        {
            double free = edge * 1.4;
            int count = Math.Max(1, (int)((length - 2 * free) / step));
            double space = (length - 2 * free) / count;
            foreach (var (shift, size, color) in new[] { (S(0.8), S(2.8), new Color(0, 0, 0, 0.3)), (0, S(2.4), Mix(thread, 0.6)), (-S(0.3), S(1), With(thread, 0.35)) })
            {
                for (int i = 0; i < count; i++)
                {
                    double along = free + space * (i + 0.5);
                    var (x1, y1) = place(along - lean / 2, from);
                    var (x2, y2) = place(along + lean / 2, to);
                    context.MoveTo(x1 + shift * 0.6, y1 + shift);
                    context.LineTo(x2 + shift * 0.6, y2 + shift);
                }
                context.LineWidth = size;
                context.SetSourceRGBA(color.R, color.G, color.B, color.A);
                context.Stroke();
            }
        }
        // Nothing may stick out of the window.
        Box(context, x, y, width, height, S(5));
        context.Clip();
        Side(width, (along, across) => (x + along, y + across));
        Side(width, (along, across) => (x + width - along, y + height - across));
        Side(height, (along, across) => (x + width - across, y + along));
        Side(height, (along, across) => (x + across, y + height - along));
        context.Restore();
    }

    // A round piece of leather that is sewn over a lower corner.
    private void DrawPatch(Context context, ICoreClientAPI api, double x, double y, int direction, Action<Context, double, double, double> drawPaw)
    {
        double size = S(PatchSize);
        void Path(double radius)
        {
            context.NewPath();
            context.MoveTo(x, y);
            context.LineTo(x, y - radius);
            if (direction > 0) context.Arc(x, y, radius, -Math.PI / 2, 0);
            else context.ArcNegative(x, y, radius, -Math.PI / 2, -Math.PI);
            context.ClosePath();
        }

        double left = direction > 0 ? x : x - size;
        context.Save();
        Box(context, left - (direction > 0 ? 0 : S(20)), y - size - S(20), size + S(20), size + S(20), S(9)); // keeps the round corner of the window
        context.Clip();
        Path(size + S(1.5));
        context.SetSourceRGBA(0, 0, 0, 0.5);
        context.Fill();
        context.Save();
        Path(size);
        context.Clip();
        DrawMaterial(context, api, left, y - size, size, size, 0, button, EdgeGrain);
        context.Restore();
        Path(size);
        context.LineWidth = S(1.2);
        context.SetSourceRGBA(Dark.R, Dark.G, Dark.B, Dark.A);
        context.Stroke();
        context.Restore();
        DrawSeam(context, () =>
        {
            double radius = size - S(3.6), gap = 0.16;
            if (direction > 0) context.Arc(x, y, radius, -Math.PI / 2 + gap, -gap);
            else context.Arc(x, y, radius, -Math.PI + gap, -Math.PI / 2 - gap);
        }, 0.62);
        drawPaw(context, x + direction * size * 0.4, y - size * 0.38, size * 0.36);
    }

    // Four round toes and claws.
    private static void PressWolfPaw(Context context, double x, double y, double size) => Press(context, size, () =>
    {
        Oval(context, x, y + size * 0.3, size * 0.5, size * 0.4, 0);
        Oval(context, x - size * 0.66, y - size * 0.08, size * 0.19, size * 0.28, -0.4);
        Oval(context, x - size * 0.25, y - size * 0.5, size * 0.2, size * 0.3, -0.12);
        Oval(context, x + size * 0.25, y - size * 0.5, size * 0.2, size * 0.3, 0.12);
        Oval(context, x + size * 0.66, y - size * 0.08, size * 0.19, size * 0.28, 0.4);
    });

    // Five long fingers, almost like a hand.
    private static void PressRaccoonPaw(Context context, double x, double y, double size) => Press(context, size, () =>
    {
        Oval(context, x, y + size * 0.36, size * 0.42, size * 0.34, 0);
        for (int i = -2; i <= 2; i++)
        {
            double angle = i * 0.52, far = size * (i == 0 ? 0.62 : 0.66);
            Oval(context, x + Math.Sin(angle) * far * 1.05, y + size * 0.16 - Math.Cos(angle) * far, size * 0.115, size * 0.36, angle);
        }
    });

    // Pressed into the leather: dark, with light on the lower edge.
    private static void Press(Context context, double size, Action path)
    {
        context.NewPath();
        context.Save();
        context.Translate(0, size * 0.1);
        path();
        context.SetSourceRGBA(1, 0.8, 0.55, 0.3);
        context.Fill();
        context.Restore();
        path();
        context.SetSourceRGBA(0.07, 0.03, 0.015, 0.78);
        context.Fill();
    }

    /// <summary>The belt that carries the title and closes the bag.</summary>
    public void DrawBelt(Context context, ICoreClientAPI api, double x, double y, double width, double height)
    {
        FillVertical(context, x + S(3), y + height, width - S(6), S(6), 0, new Color(0, 0, 0, 0.5), new Color(0, 0, 0, 0));
        DrawMaterial(context, api, x, y, width, height, S(5), button, EdgeGrain * 0.7);
        // It is thick, so it looks round.
        using (var round = new LinearGradient(0, y, 0, y + height))
        {
            round.AddColorStop(0, new Color(1, 0.85, 0.6, 0.07));
            round.AddColorStop(0.5, new Color(0, 0, 0, 0));
            round.AddColorStop(1, new Color(0, 0, 0, 0.3));
            Box(context, x, y, width, height, S(5));
            context.SetSource(round);
            context.Fill();
        }
        DrawSeam(context, x + S(8), y + height - S(4), x + width - S(8), y + height - S(4), 0.6);
        Border(context, x, y, width, height, S(5), S(1.3), Dark);
    }

    /// <summary>A round piece of dark metal with the paw of the wolf, left of the title.</summary>
    public void DrawMedallion(Context context, double x, double y, double radius)
    {
        DrawStud(context, x, y, radius);
        context.Arc(x, y, radius * 0.8, 0, 2 * Math.PI);
        context.SetSourceRGBA(0.1, 0.09, 0.11, 0.75);
        context.Fill();
        var (red, green, blue) = (Gold[0], Gold[1], Gold[2]);
        double size = radius * 0.72;
        context.NewPath();
        Oval(context, x, y + size * 0.3, size * 0.46, size * 0.36, 0);
        Oval(context, x - size * 0.62, y - size * 0.1, size * 0.17, size * 0.25, -0.4);
        Oval(context, x - size * 0.24, y - size * 0.5, size * 0.18, size * 0.27, -0.12);
        Oval(context, x + size * 0.24, y - size * 0.5, size * 0.18, size * 0.27, 0.12);
        Oval(context, x + size * 0.62, y - size * 0.1, size * 0.17, size * 0.25, 0.4);
        context.SetSourceRGBA(red, green, blue, 0.9);
        context.Fill();
    }

    /// <summary>A piece of leather without a frame, for the chat and other parts that lie over the world.</summary>
    public void DrawPanel(Context context, ICoreClientAPI api, double x, double y, double width, double height, double alpha = 1)
    {
        if (alpha < 1) context.PushGroup();
        DrawMaterial(context, api, x, y, width, height, S(3), inside, colors.Grain);
        Border(context, x, y, width, height, S(3), S(1.5), Dark);
        Border(context, x + S(1.5), y + S(1.5), width - S(3), height - S(3), S(2), S(1), new Color(thread[0], thread[1], thread[2], 0.25));
        if (alpha >= 1) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(alpha);
    }

    public override void DrawHud(Context context, ICoreClientAPI api, double x, double y, double width, double height, double opacity)
    {
        if (opacity > 0) DrawPanel(context, api, x, y, width, height, opacity);
    }

    /// <summary>A pocket for an item: dark inside, with a rim of leather.</summary>
    /// <param name="tint">The colour of pockets that only take certain items.</param>
    public void DrawSlot(Context context, double width, double height, double[]? tint = null)
    {
        double[] top = [pocket[0] * 0.8, pocket[1] * 0.8, pocket[2] * 0.8], bottom = [pocket[0] * 1.45, pocket[1] * 1.45, pocket[2] * 1.45];
        if (tint != null)
        {
            top = [top[0] * 0.75 + tint[0] * 0.2, top[1] * 0.75 + tint[1] * 0.2, top[2] * 0.75 + tint[2] * 0.2];
            bottom = [bottom[0] * 0.7 + tint[0] * 0.3, bottom[1] * 0.7 + tint[1] * 0.3, bottom[2] * 0.7 + tint[2] * 0.3];
        }
        // On a dark window the rim has to be lighter than the title, or nobody sees where a slot ends.
        double[] rimColor = colors.Grain < 0.1 ? [leather[0] * 1.35, leather[1] * 1.35, leather[2] * 1.35] : button;
        double rim = S(1.8);
        FillVertical(context, 0, 0, width, height, S(5), Mix(rimColor, 1.15), Mix(rimColor, 0.85));
        Border(context, 0, 0, width, height, S(5), S(0.9), Dark);
        FillVertical(context, rim, rim, width - 2 * rim, height - 2 * rim, S(3.5), With(top, 1), With(bottom, 1));
        FillVertical(context, rim, rim, width - 2 * rim, height * 0.3, S(3), new Color(0, 0, 0, 0.5), new Color(0, 0, 0, 0));
        Border(context, rim, rim, width - 2 * rim, height - 2 * rim, S(3.5), S(0.9), new Color(0, 0, 0, 0.75));
    }

    /// <param name="grain">How much of the structure shows, from 0 to 1.</param>
    private static void DrawMaterial(Context context, ICoreClientAPI api, double x, double y, double width, double height, double radius, double[] color, double grain)
    {
        context.Save();
        Box(context, x, y, width, height, radius);
        context.Clip();
        context.Rectangle(x, y, width, height);
        GuiElement.fillWithPattern(api, context, Leather, scale: 1.6f).Filter = Filter.Bilinear;
        // The picture is grey with 0.5 in the middle, so more of that grey leaves less of the structure.
        context.Rectangle(x, y, width, height);
        context.SetSourceRGBA(0.5, 0.5, 0.5, 1 - grain);
        context.Fill();
        // Multiply makes it darker, so the colour is twice as light.
        context.Operator = Operator.Multiply;
        context.Rectangle(x, y, width, height);
        var tint = Mix(color, 2);
        context.SetSourceRGB(tint.R, tint.G, tint.B);
        context.Fill();
        context.Restore();
    }

    private void DrawSeam(Context context, double fromX, double fromY, double toX, double toY, double size) => DrawSeam(context, () =>
    {
        context.MoveTo(fromX, fromY);
        context.LineTo(toX, toY);
    }, size);

    // A groove, then the thread in it, with a shadow below.
    private void DrawSeam(Context context, Action path, double size = 1)
    {
        context.Save();
        context.NewPath();
        path();
        context.LineWidth = S(2.6 * size);
        context.SetSourceRGBA(0, 0, 0, 0.3);
        context.Stroke();
        context.LineCap = LineCap.Round;
        context.SetDash([S(5.5 * size), S(4.4 * size)], 0);
        context.Translate(0, S(0.9 * size));
        path();
        context.LineWidth = S(1.7 * size);
        context.SetSourceRGBA(0, 0, 0, 0.5);
        context.Stroke();
        context.Translate(0, -S(0.9 * size));
        path();
        context.SetSourceRGBA(thread[0], thread[1], thread[2], 0.85);
        context.LineWidth = S(1.5 * size);
        context.Stroke();
        context.Restore();
    }

    private void DrawStud(Context context, double x, double y, double radius)
    {
        context.Arc(x, y + S(1), radius + S(1), 0, 2 * Math.PI);
        context.SetSourceRGBA(0, 0, 0, 0.5);
        context.Fill();
        using var shine = new RadialGradient(x - radius * 0.35, y - radius * 0.4, 0, x, y, radius);
        shine.AddColorStop(0, Mix(metal, 1.6));
        shine.AddColorStop(0.55, Mix(metal, 0.9));
        shine.AddColorStop(1, Mix(metal, 0.4));
        context.Arc(x, y, radius, 0, 2 * Math.PI);
        context.SetSource(shine);
        context.Fill();
    }

    public override void DrawWheel(Context context, ICoreClientAPI api, double x, double y, int count)
    {
        double outer = S(UiWheel.OuterRadius), inner = S(UiWheel.InnerRadius), partsFrom = inner + S(UiWheel.InnerEdge), partsTo = outer - S(UiWheel.EdgeWidth);
        using (var shadow = new RadialGradient(x, y + S(3), outer - S(4), x, y + S(3), outer + S(9)))
        {
            shadow.AddColorStop(0, new Color(0, 0, 0, 0.5));
            shadow.AddColorStop(1, new Color(0, 0, 0, 0));
            Ring(context, x, y + S(3), inner, outer + S(9), 0, 2 * Math.PI);
            context.SetSource(shadow);
            context.Fill();
        }
        DrawRing(context, api, x, y, inner, outer, 0, 2 * Math.PI, leather, EdgeGrain);
        DrawRing(context, api, x, y, partsFrom, partsTo, 0, 2 * Math.PI, inside, colors.Grain);

        for (int i = 0; i < count && count > 1; i++)
        {
            double angle = StartOfPart(i, count), cos = Math.Cos(angle), sin = Math.Sin(angle), from = partsFrom + S(4), to = partsTo - S(4), stud = (partsTo + outer) / 2;
            DrawSeam(context, x + cos * from, y + sin * from, x + cos * to, y + sin * to, 0.7);
            context.NewPath();
            DrawStud(context, x + cos * stud, y + sin * stud, S(3.6));
        }
        foreach (double radius in new[] { inner, partsFrom, partsTo, outer })
        {
            context.NewPath();
            context.Arc(x, y, radius, 0, 2 * Math.PI);
            context.LineWidth = S(1.3);
            context.SetSourceRGBA(Dark.R, Dark.G, Dark.B, Dark.A);
            context.Stroke();
        }
    }

    // Without the structure of the leather, because it is painted each time the mouse reaches another part.
    public override void DrawWheelPart(Context context, double x, double y, int count, int part)
    {
        double from = S(UiWheel.InnerRadius + UiWheel.InnerEdge + 1), to = S(UiWheel.OuterRadius - UiWheel.EdgeWidth - 1), start = StartOfPart(part, count), step = 2 * Math.PI / count;
        Ring(context, x, y, from, to, start + 0.012, start + step - 0.012);
        using var light = new RadialGradient(x, y, from, x, y, to);
        light.AddColorStop(0, Mix(primary, 0.85));
        light.AddColorStop(1, Mix(primary, 1.1));
        context.SetSource(light);
        context.FillPreserve();
        context.LineWidth = S(1.8);
        context.SetSourceRGB(Gold[0], Gold[1], Gold[2]);
        context.Stroke();
    }

    public override void DrawWheelMiddle(Context context, double x, double y, double? share, bool isLit)
    {
        double radius = S(UiWheel.InnerRadius), ring = radius - S(7);
        context.NewPath();
        context.Arc(x, y, radius - S(0.5), 0, 2 * Math.PI);
        var ground = Mix(pocket, isLit ? 1.35 : 1);
        context.SetSourceRGBA(ground.R, ground.G, ground.B, 0.97);
        context.Fill();
        if (share is not { } filled) return;
        context.Save();
        context.LineCap = LineCap.Round;
        context.LineWidth = S(5);
        context.Arc(x, y, ring, 0, 2 * Math.PI);
        var empty = Mix(leather, 1.2);
        context.SetSourceRGBA(empty.R, empty.G, empty.B, 1);
        context.Stroke();
        if (filled > 0)
        {
            var color = HealthColor(filled);
            context.Arc(x, y, ring, -Math.PI / 2, -Math.PI / 2 + Math.Min(1, filled) * 2 * Math.PI);
            context.SetSourceRGB(color[0], color[1], color[2]);
            context.Stroke();
        }
        context.Restore();
    }

    // Cairo counts angles from the right side, a wheel begins at the top.
    private static double StartOfPart(int part, int count) => -Math.PI / 2 + (part - 0.5) * 2 * Math.PI / count;

    private static void DrawRing(Context context, ICoreClientAPI api, double x, double y, double inner, double outer, double from, double to, double[] color, double grain)
    {
        context.Save();
        Ring(context, x, y, inner, outer, from, to);
        context.Clip();
        DrawMaterial(context, api, x - outer, y - outer, 2 * outer, 2 * outer, 0, color, grain);
        context.Restore();
    }

    private static void Ring(Context context, double x, double y, double inner, double outer, double from, double to)
    {
        context.NewPath();
        context.Arc(x, y, outer, from, to);
        context.ArcNegative(x, y, inner, to, from);
        context.ClosePath();
    }

    public override void DrawInset(Context context, double x, double y, double width, double height)
    {
        // Smooth on purpose: most of these areas have text on them.
        FillBox(context, x, y, width, height, S(4), With(pocket, 0.94));
        FillVertical(context, x, y, width, Math.Min(S(5), height), S(4), new Color(0, 0, 0, 0.3), new Color(0, 0, 0, 0));
        Border(context, x, y, width, height, S(4), S(1), new Color(0, 0, 0, 0.55));
        FillBox(context, x + S(3), y + height - S(1), width - S(6), S(1), 0, new Color(1, 0.9, 0.75, 0.09));
    }

    public override void DrawInput(Context context, double x, double y, double width, double height)
    {
        FillBox(context, x, y, width, height, S(4), Mix(pocket, 1.5));
        FillVertical(context, x, y, width, Math.Min(S(5), height), S(4), new Color(0, 0, 0, 0.35), new Color(0, 0, 0, 0));
        Border(context, x, y, width, height, S(4), S(1), With(thread, 0.38));
    }

    public override void DrawButton(Context context, double width, double height, UiButtonKind kind, bool isHovered, bool isDown, bool isSelected)
    {
        if (kind == UiButtonKind.TopTab)
        {
            if (isHovered && !isSelected) FillBox(context, 0, S(4), width, height - S(8), S(4), new Color(1, 0.9, 0.75, 0.07));
            if (isSelected) FillBox(context, S(10), height - S(3), width - S(20), S(3), S(1.5), Mix(Gold, 1));
            return;
        }
        if (kind == UiButtonKind.Tab)
        {
            if (isSelected) FillBox(context, 0, 0, width, height, S(4), With(button, 0.9));
            else if (isHovered) FillBox(context, 0, 0, width, height, S(4), new Color(1, 0.9, 0.75, 0.07));
            if (isSelected) FillBox(context, 0, S(5), S(3), height - S(10), S(1.5), Mix(Gold, 1));
            return;
        }
        double light = (isDown ? 0.8 : 1) * (isHovered && !isSelected ? 1.2 : 1);
        var color = kind == UiButtonKind.Primary ? primary : button;
        FillVertical(context, 0, 0, width, height, S(4), Mix(color, 1.12 * light), Mix(color, 0.86 * light));
        Border(context, 0, 0, width, height, S(4), S(1), new Color(0.03, 0.01, 0, 0.8));
        Border(context, S(1), S(1), width - S(2), height - S(2), S(3.5), S(1), With(metal, kind == UiButtonKind.Primary ? 0.65 : 0.3));
        if (isSelected) Border(context, S(1), S(1), width - S(2), height - S(2), S(4), S(2), Mix(Gold, 1));
    }

    public override void DrawKey(Context context, double x, double y, double width, double height)
    {
        // Light like the keys of an old typewriter, and a little higher than what is around it.
        FillBox(context, x, y + S(2), width, height - S(2), S(4), Mix(thread, 0.45));
        FillVertical(context, x, y, width, height - S(3), S(4), Mix(Ivory, 0.97), Mix(Ivory, 0.84));
        Border(context, x, y, width, height - S(3), S(4), S(1), new Color(0.12, 0.07, 0.03, 0.5));
    }

    public override void DrawSwitch(Context context, double width, double height, bool isOn, bool isHovered)
    {
        DrawInput(context, 0, 0, width, height);
        if (isOn) FillVertical(context, S(2), S(2), width - S(4), height - S(4), S(3), Mix(Gold, 0.85), Mix(Gold, 0.62));
        double knob = height - S(4), x = isOn ? width - knob - S(2) : S(2);
        DrawStud(context, x + knob / 2, height / 2, knob / 2 - S(isHovered ? 0 : 1));
    }

    /// <summary>The small box of the game when it is switched on.</summary>
    public void DrawChecked(Context context, double size, double alpha)
    {
        FillVertical(context, 0, 0, size, size, S(2), With(Gold, 0.95 * alpha), With([Gold[0] * 0.6, Gold[1] * 0.55, Gold[2] * 0.5], 0.95 * alpha));
        Border(context, 0, 0, size, size, S(2), S(1), new Color(0, 0, 0, 0.6));
    }

    public override void DrawHandle(Context context, double width, double height)
    {
        FillVertical(context, 0, 0, width, height, S(4), Mix(thread, 0.62), Mix(thread, 0.5));
        Border(context, 0, 0, width, height, S(4), S(1), new Color(0.03, 0.01, 0, 0.8));
        if (width < S(8)) return;
        FillBox(context, width / 2 - S(0.5), S(5), S(1), Math.Max(0, height - S(10)), 0, With(thread, 0.5));
    }
}
