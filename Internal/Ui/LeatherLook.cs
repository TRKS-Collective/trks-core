using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>The colours of the materials. Everything else is the same for all of them.</summary>
/// <param name="Edge">The leather around the window.</param>
/// <param name="Belt">The lighter leather of the title and the buttons.</param>
/// <param name="Cloth">The woven cloth that the content lies on.</param>
/// <param name="IsLined">False if there is dark leather instead of cloth.</param>
/// <param name="Lining">The colour of slots and lowered areas. Without it they are a darker cloth.</param>
/// <param name="Lace">The strip of raw leather that is wound around the edge, and the thread of the seams.</param>
public sealed record LeatherColors(string Edge, string Belt, string Primary, string Cloth, string Lace, string Metal, bool IsLined = true, string Lining = "");

/// <summary>
/// The bag of somebody who travels at night: cloth in the colour of dusk, an edge of leather with a lace wound around it, the title on a
/// belt, and the paws of the wolf and the raccoon from our logo pressed into the corners.
/// </summary>
public class LeatherLook(LeatherColors colors) : UiLook
{
    public static readonly LeatherColors Dusk = new("3d2619", "6a4128", "b0601f", "3a3c55", "c79a66", "8e8a90");
    public static readonly LeatherColors Hide = new("2f1c12", "6f4529", "b0601f", "47301f", "c79a66", "8e8a90", IsLined: false);
    public static readonly LeatherColors Satchel = new("36210f", "7a4c2c", "b0601f", "5e3d26", "d3a673", "8e8a90", IsLined: false, Lining: "3d4164");
    public static readonly LeatherColors Ash = new("3a271b", "6a4128", "b0601f", "4a4744", "c79a66", "8e8a90");

    /// <summary>How wide the leather around a window is, and how far the patches in its corners reach.</summary>
    public const double EdgeWidth = 9, PatchSize = 28;

    private static readonly AssetLocation Grain = new("trkscore", "gui/leather.png"), Weave = new("trkscore", "gui/cloth.png");
    private static readonly double[] Ivory = Hex("f4e9d8"), Mist = Hex("bfb9c9"), Amber = Hex("ffad45");
    private static readonly Color Dark = new(0.045, 0.025, 0.02, 0.9);

    private readonly double[] leather = Hex(colors.Edge), button = Hex(colors.Belt), primary = Hex(colors.Primary), cloth = Hex(colors.Cloth), lining = Hex(colors.Lining == "" ? colors.Cloth : colors.Lining), thread = Hex(colors.Lace), metal = Hex(colors.Metal);

    public override double[] TextColor => Ivory;

    public override double[] MutedColor => Mist;

    public override double[] AccentColor => Amber;

    public override double TitleHeight => 44;

    protected override string TitleFontName => GuiStyle.DecorativeFontName;

    public double[] LeatherColor => leather;

    public double[] BeltColor => button;

    public double[] SlotColor => [lining[0] * 0.42, lining[1] * 0.42, lining[2] * 0.42];

    public override void DrawWindow(Context context, ICoreClientAPI api, double width, double height, double titleHeight)
    {
        DrawBag(context, api, 0, titleHeight / 2, width, height - titleHeight / 2, S(EdgeWidth));
        DrawBelt(context, api, 0, 0, width, titleHeight);
    }

    /// <summary>Cloth with an edge of leather.</summary>
    /// <param name="edge">How wide the leather is. A narrow one has no patches in the corners.</param>
    public void DrawBag(Context context, ICoreClientAPI api, double x, double y, double width, double height, double edge, bool hasTitle = true)
    {
        // The belt is a little wider than the bag.
        double side = hasTitle ? S(3) : 0, round = S(hasTitle ? 9 : 5);
        x += side;
        width -= 2 * side;
        DrawMaterial(context, api, Grain, x, y, width, height, round, leather);
        double left = x + edge, top = y + edge, innerWidth = width - 2 * edge, innerHeight = height - 2 * edge;
        if (innerWidth < S(4) || innerHeight < S(4)) return;
        double innerRound = Math.Max(S(2), round - S(3));
        DrawMaterial(context, api, colors.IsLined ? Weave : Grain, left, top, innerWidth, innerHeight, innerRound, cloth, isVignette: true);
        // The leather lies on the cloth and throws a shadow on it.
        for (int i = 0; i < 6; i++) Border(context, left + S(i), top + S(i), innerWidth - S(2 * i), innerHeight - S(2 * i), innerRound, S(1.3), new Color(0, 0, 0, 0.4 - 0.065 * i));
        Border(context, left - S(0.7), top - S(0.7), innerWidth + S(1.4), innerHeight + S(1.4), innerRound, S(1.2), Dark);
        DrawLace(context, x, y, width, height, edge);
        Border(context, x, y, width, height, round, S(1.2), Dark);
        if (!hasTitle || width < S(130) || height < S(90)) return;
        DrawPatch(context, api, x, y + height, 1, DrawWolfPaw);
        DrawPatch(context, api, x + width, y + height, -1, DrawRaccoonPaw);
    }

    // A strip of raw leather that goes around the edge again and again, so it lies across it at an angle.
    private void DrawLace(Context context, double x, double y, double width, double height, double edge)
    {
        double step = S(11), lean = edge * 0.55, from = edge * 0.02, to = edge * 0.9;
        context.Save();
        context.LineCap = LineCap.Round;
        void Side(double length, System.Func<double, double, (double X, double Y)> place)
        {
            double free = edge * 1.4;
            int count = Math.Max(1, (int)((length - 2 * free) / step));
            double space = (length - 2 * free) / count;
            foreach (var (shift, size, color) in new[] { (S(1.1), S(3.6), new Color(0, 0, 0, 0.5)), (0, S(2.9), Mix(thread, 0.72)), (-S(0.5), S(1.1), new Color(Math.Min(1, thread[0] * 1.2), thread[1] * 1.15, thread[2] * 1.1, 0.8)) })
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
        DrawMaterial(context, api, Grain, left, y - size, size, size, 0, button);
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
    private static void DrawWolfPaw(Context context, double x, double y, double size) => Press(context, size, () =>
    {
        Oval(context, x, y + size * 0.3, size * 0.5, size * 0.4, 0);
        Oval(context, x - size * 0.66, y - size * 0.08, size * 0.19, size * 0.28, -0.4);
        Oval(context, x - size * 0.25, y - size * 0.5, size * 0.2, size * 0.3, -0.12);
        Oval(context, x + size * 0.25, y - size * 0.5, size * 0.2, size * 0.3, 0.12);
        Oval(context, x + size * 0.66, y - size * 0.08, size * 0.19, size * 0.28, 0.4);
    });

    // Five long fingers, almost like a hand.
    private static void DrawRaccoonPaw(Context context, double x, double y, double size) => Press(context, size, () =>
    {
        Oval(context, x, y + size * 0.36, size * 0.42, size * 0.34, 0);
        for (int i = -2; i <= 2; i++)
        {
            double angle = i * 0.52, far = size * (i == 0 ? 0.62 : 0.66);
            Oval(context, x + Math.Sin(angle) * far * 1.05, y + size * 0.16 - Math.Cos(angle) * far, size * 0.115, size * 0.36, angle);
        }
    });

    private static void Oval(Context context, double x, double y, double radiusX, double radiusY, double angle)
    {
        context.Save();
        context.Translate(x, y);
        context.Rotate(angle);
        context.Scale(radiusX, radiusY);
        context.NewSubPath();
        context.Arc(0, 0, 1, 0, 2 * Math.PI);
        context.ClosePath();
        context.Restore();
    }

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
        DrawMaterial(context, api, Grain, x, y, width, height, S(5), button);
        // It is thick, so it looks round.
        using (var round = new LinearGradient(0, y, 0, y + height))
        {
            round.AddColorStop(0, new Color(0, 0, 0, 0.25));
            round.AddColorStop(0.22, new Color(1, 0.8, 0.5, 0.16));
            round.AddColorStop(0.55, new Color(0, 0, 0, 0));
            round.AddColorStop(1, new Color(0, 0, 0, 0.45));
            Box(context, x, y, width, height, S(5));
            context.SetSource(round);
            context.Fill();
        }
        foreach (double line in new[] { y + S(4), y + height - S(4) }) DrawSeam(context, x + S(8), line, x + width - S(8), line, 0.65);
        Border(context, x, y, width, height, S(5), S(1.3), Dark);
    }

    /// <summary>A round piece of dark metal with the paw of the wolf, left of the title.</summary>
    public void DrawMedallion(Context context, double x, double y, double radius)
    {
        DrawStud(context, x, y, radius);
        context.Arc(x, y, radius * 0.8, 0, 2 * Math.PI);
        context.SetSourceRGBA(0.1, 0.09, 0.11, 0.75);
        context.Fill();
        var (red, green, blue) = (Amber[0], Amber[1], Amber[2]);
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
        DrawMaterial(context, api, Grain, x, y, width, height, S(3), leather, isVignette: true);
        Border(context, x, y, width, height, S(3), S(1.5), Dark);
        Border(context, x + S(1.5), y + S(1.5), width - S(3), height - S(3), S(2), S(1), new Color(thread[0], thread[1], thread[2], 0.25));
        if (alpha >= 1) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(alpha);
    }

    /// <summary>A pocket for an item: dark inside, with a rim of leather.</summary>
    /// <param name="tint">The colour of pockets that only take certain items.</param>
    public void DrawSlot(Context context, double width, double height, double[]? tint = null)
    {
        double[] top = [lining[0] * 0.25, lining[1] * 0.25, lining[2] * 0.25], bottom = [lining[0] * 0.58, lining[1] * 0.58, lining[2] * 0.58];
        if (tint != null)
        {
            top = [top[0] * 0.75 + tint[0] * 0.2, top[1] * 0.75 + tint[1] * 0.2, top[2] * 0.75 + tint[2] * 0.2];
            bottom = [bottom[0] * 0.7 + tint[0] * 0.3, bottom[1] * 0.7 + tint[1] * 0.3, bottom[2] * 0.7 + tint[2] * 0.3];
        }
        double rim = S(2.6);
        FillVertical(context, 0, 0, width, height, S(5), Mix(button, 1.25), Mix(button, 0.8));
        Border(context, 0, 0, width, height, S(5), S(0.9), Dark);
        FillVertical(context, rim, rim, width - 2 * rim, height - 2 * rim, S(3.5), With(top, 1), With(bottom, 1));
        FillVertical(context, rim, rim, width - 2 * rim, height * 0.3, S(3), new Color(0, 0, 0, 0.5), new Color(0, 0, 0, 0));
        Border(context, rim, rim, width - 2 * rim, height - 2 * rim, S(3.5), S(0.9), new Color(0, 0, 0, 0.75));
    }

    private static void DrawMaterial(Context context, ICoreClientAPI api, AssetLocation picture, double x, double y, double width, double height, double radius, double[] color, bool isVignette = false)
    {
        context.Save();
        Box(context, x, y, width, height, radius);
        context.Clip();
        context.Rectangle(x, y, width, height);
        GuiElement.fillWithPattern(api, context, picture, scale: 1.6f).Filter = Filter.Bilinear;
        // The picture is grey with 0.5 in the middle. Multiply makes it darker, so the colour is twice as light.
        context.Operator = Operator.Multiply;
        context.Rectangle(x, y, width, height);
        var tint = Mix(color, 1.9);
        context.SetSourceRGB(tint.R, tint.G, tint.B);
        context.Fill();
        context.Operator = Operator.Over;
        if (isVignette)
        {
            using var worn = new RadialGradient(x + width * 0.5, y + height * 0.45, 0, x + width * 0.5, y + height * 0.5, Math.Sqrt(width * width + height * height) / 2);
            worn.AddColorStop(0, new Color(1, 0.95, 0.6, 0.05));
            worn.AddColorStop(0.5, new Color(0, 0, 0, 0.02));
            worn.AddColorStop(1, new Color(0, 0, 0, 0.38));
            context.Rectangle(x, y, width, height);
            context.SetSource(worn);
            context.Fill();
        }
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

    public override void DrawInset(Context context, double x, double y, double width, double height)
    {
        // Pressed into the cloth, so the shadow is at the top.
        FillBox(context, x, y, width, height, S(3), colors.Lining == "" ? With([cloth[0] * 0.2, cloth[1] * 0.2, cloth[2] * 0.2], 0.62) : With([lining[0] * 0.52, lining[1] * 0.52, lining[2] * 0.52], 0.86));
        FillVertical(context, x, y, width, Math.Min(S(6), height), S(3), new Color(0, 0, 0, 0.4), new Color(0, 0, 0, 0));
        Border(context, x, y, width, height, S(3), S(1), new Color(0, 0, 0, 0.5));
        FillBox(context, x + S(2), y + height - S(1), width - S(4), S(1), 0, new Color(1, 0.95, 0.9, 0.14));
    }

    public override void DrawButton(Context context, double width, double height, UiButtonKind kind, bool isHovered, bool isDown, bool isSelected)
    {
        double light = (isDown ? 0.78 : 1) * (isHovered && !isSelected ? 1.25 : 1);
        if (kind == UiButtonKind.TopTab)
        {
            if (!isSelected && !isHovered) return;
            FillVertical(context, 0, 0, width, height, S(4), With([button[0] * 1.2, button[1] * 1.2, button[2] * 1.2], isSelected ? 0.95 : 0.45), With(button, isSelected ? 0.85 : 0.3));
            if (isSelected) FillBox(context, 0, height - S(3), width, S(3), 0, Mix(Amber, 1));
            return;
        }
        if (kind == UiButtonKind.Tab)
        {
            if (!isSelected && !isHovered) return;
            FillVertical(context, 0, 0, width, height, S(3), With([button[0] * 1.2, button[1] * 1.2, button[2] * 1.2], isSelected ? 0.95 : 0.5), With(button, isSelected ? 0.85 : 0.4));
            if (isSelected) FillBox(context, 0, S(3), S(3), height - S(6), S(1), Mix(Amber, 1));
            return;
        }
        var color = kind == UiButtonKind.Primary ? primary : button;
        FillVertical(context, 0, 0, width, height, S(4), Mix(color, 1.18 * light), Mix(color, 0.72 * light));
        Border(context, 0, 0, width, height, S(4), S(1), new Color(0.03, 0.01, 0, 0.85));
        FillBox(context, S(3), S(1), width - S(6), S(1), 0, new Color(1, 0.88, 0.65, 0.3));
        if (width > S(44) && height > S(22))
        {
            context.Save();
            context.LineCap = LineCap.Round;
            context.SetDash([S(4), S(3.6)], 0);
            Box(context, S(4), S(4), width - S(8), height - S(8), S(2));
            context.LineWidth = S(1);
            context.SetSourceRGBA(thread[0], thread[1], thread[2], isHovered ? 0.85 : 0.5);
            context.Stroke();
            context.Restore();
        }
        if (isSelected) Border(context, S(1), S(1), width - S(2), height - S(2), S(4), S(2), Mix(Amber, 1));
    }

    public override void DrawSwitch(Context context, double width, double height, bool isOn, bool isHovered)
    {
        DrawInset(context, 0, 0, width, height);
        if (isOn) FillVertical(context, S(2), S(2), width - S(4), height - S(4), S(3), Mix(Amber, 0.9), Mix(Amber, 0.55));
        double knob = height - S(4), x = isOn ? width - knob - S(2) : S(2);
        DrawStud(context, x + knob / 2, height / 2, knob / 2 - S(isHovered ? 0 : 1));
    }

    /// <summary>The small box of the game when it is switched on.</summary>
    public void DrawChecked(Context context, double size, double alpha)
    {
        FillVertical(context, 0, 0, size, size, S(2), With(Amber, 0.95 * alpha), With([Amber[0] * 0.6, Amber[1] * 0.55, Amber[2] * 0.5], 0.95 * alpha));
        Border(context, 0, 0, size, size, S(2), S(1), new Color(0, 0, 0, 0.6));
    }

    public override void DrawHandle(Context context, double width, double height)
    {
        FillVertical(context, 0, 0, width, height, S(4), Mix(button, 1.5), Mix(button, 1.05));
        Border(context, 0, 0, width, height, S(4), S(1), new Color(0.03, 0.01, 0, 0.8));
        if (width < S(8)) return;
        FillBox(context, width / 2 - S(0.5), S(5), S(1), Math.Max(0, height - S(10)), 0, With(thread, 0.5));
    }
}
