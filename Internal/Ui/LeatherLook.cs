using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>The colours of a leather. Everything else is the same for all of them.</summary>
public sealed record LeatherColors(string Leather, string Strap, string Button, string Primary, string Thread, string Metal, double Light = 1);

/// <summary>Grained leather with a stitched seam along the border and studs in the corners.</summary>
public class LeatherLook(LeatherColors colors) : UiLook
{
    public static readonly LeatherColors Saddle = new("5f3a20", "45280f", "74492a", "b06a24", "d8b27a", "b98a3e");
    public static readonly LeatherColors Dark = new("35241a", "241711", "4b3324", "9a5a1e", "b78a52", "8a8078");
    public static readonly LeatherColors Cognac = new("84471f", "5c2f14", "94562a", "c27a28", "ecca92", "c79a48");

    private static readonly AssetLocation Grain = new("trkscore", "gui/leather.png");
    private static readonly double[] Ivory = Hex("f4e6c9"), Sand = Hex("cdb594"), Amber = Hex("f5ad45");

    private readonly double[] leather = Hex(colors.Leather), strap = Hex(colors.Strap), button = Hex(colors.Button), primary = Hex(colors.Primary), thread = Hex(colors.Thread), metal = Hex(colors.Metal);

    public override double[] TextColor => Ivory;

    public override double[] MutedColor => Sand;

    public override double[] AccentColor => Amber;

    protected override string TitleFontName => GuiStyle.DecorativeFontName;

    public double[] LeatherColor => leather;

    public double[] StrapColor => strap;

    public override void DrawWindow(Context context, ICoreClientAPI api, double width, double height, double titleHeight)
    {
        DrawLeather(context, api, 0, 0, width, height, S(6), leather);
        // The title is on a strap of its own that is sewn on.
        context.Save();
        Box(context, 0, 0, width, height, S(6));
        context.Clip();
        DrawLeather(context, api, 0, 0, width, titleHeight, 0, strap, isFlat: true);
        FillVertical(context, 0, titleHeight, width, S(7), 0, new Color(0, 0, 0, 0.5), new Color(0, 0, 0, 0));
        context.Restore();
        DrawSeam(context, S(6), titleHeight - S(5), width - S(6), titleHeight - S(5));
        DrawEdge(context, 0, 0, width, height, S(6));
        foreach (double x in new[] { S(17), width - S(17) })
        {
            DrawStud(context, x, height - S(17), S(4));
        }
    }

    /// <summary>A piece of leather without a title, with a seam all around if there is space for one.</summary>
    public void DrawPanel(Context context, ICoreClientAPI api, double x, double y, double width, double height, bool hasSeam = true, double alpha = 1)
    {
        if (alpha < 1) context.PushGroup();
        DrawLeather(context, api, x, y, width, height, S(5), leather);
        DrawEdge(context, x, y, width, height, S(5), hasSeam);
        if (alpha >= 1) return;
        context.PopGroupToSource();
        context.PaintWithAlpha(alpha);
    }

    public void DrawStrap(Context context, ICoreClientAPI api, double x, double y, double width, double height)
    {
        DrawLeather(context, api, x, y, width, height, S(4), strap, isFlat: true);
        DrawSeam(context, x + S(6), y + height - S(4), x + width - S(6), y + height - S(4));
        FillVertical(context, x, y + height, width, S(5), 0, new Color(0, 0, 0, 0.45), new Color(0, 0, 0, 0));
        FillBox(context, x + S(3), y + S(1), width - S(6), S(1), 0, new Color(1, 0.9, 0.7, 0.18));
    }

    private void DrawLeather(Context context, ICoreClientAPI api, double x, double y, double width, double height, double radius, double[] color, bool isFlat = false)
    {
        context.Save();
        Box(context, x, y, width, height, radius);
        context.Clip();
        context.Rectangle(x, y, width, height);
        GuiElement.fillWithPattern(api, context, Grain, scale: 1.6f).Filter = Filter.Bilinear;
        // The picture is grey with 0.5 in the middle. Multiply makes it darker, so the colour is twice as light.
        context.Operator = Operator.Multiply;
        context.Rectangle(x, y, width, height);
        var tint = Mix(color, 1.75 * colors.Light);
        context.SetSourceRGB(tint.R, tint.G, tint.B);
        context.Fill();
        context.Operator = Operator.Over;

        if (!isFlat)
        {
            // Worn and light in the middle, dark where hands touch it.
            double reach = Math.Sqrt(width * width + height * height) / 2;
            using var worn = new RadialGradient(x + width * 0.5, y + height * 0.42, 0, x + width * 0.5, y + height * 0.5, reach);
            worn.AddColorStop(0, new Color(1, 0.72, 0.4, 0.1));
            worn.AddColorStop(0.55, new Color(0.3, 0.12, 0, 0.04));
            worn.AddColorStop(1, new Color(0.03, 0.01, 0, 0.5));
            context.Rectangle(x, y, width, height);
            context.SetSource(worn);
            context.Fill();
        }
        context.Restore();
    }

    private void DrawEdge(Context context, double x, double y, double width, double height, double radius, bool hasSeam = true)
    {
        // The cut edge is burnished, which makes it darker and round.
        for (int i = 0; i < 4; i++) Border(context, x + S(i), y + S(i), width - S(2 * i), height - S(2 * i), Math.Max(S(1), radius - S(i)), S(1), new Color(0.05, 0.02, 0.01, 0.85 - 0.22 * i));
        Border(context, x + S(1), y + S(1), width - S(2), height - S(2), radius, S(1), new Color(1, 0.8, 0.5, 0.1));
        if (!hasSeam || width < S(60) || height < S(40)) return;
        double inset = S(7);
        DrawSeam(context, () => Box(context, x + inset, y + inset, width - 2 * inset, height - 2 * inset, S(3)));
    }

    private void DrawSeam(Context context, double fromX, double fromY, double toX, double toY) => DrawSeam(context, () =>
    {
        context.MoveTo(fromX, fromY);
        context.LineTo(toX, toY);
    });

    // A groove, then the thread in it, with a shadow below.
    private void DrawSeam(Context context, Action path)
    {
        context.Save();
        context.NewPath();
        path();
        context.LineWidth = S(2.6);
        context.SetSourceRGBA(0, 0, 0, 0.3);
        context.Stroke();
        context.LineCap = LineCap.Round;
        context.SetDash([S(6), S(4.6)], 0);
        context.Translate(0, S(0.9));
        path();
        context.LineWidth = S(1.7);
        context.SetSourceRGBA(0, 0, 0, 0.5);
        context.Stroke();
        context.Translate(0, -S(0.9));
        path();
        context.SetSourceRGBA(thread[0], thread[1], thread[2], 0.85);
        context.LineWidth = S(1.5);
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
        // Pressed into the leather, so the shadow is at the top.
        FillBox(context, x, y, width, height, S(3), new Color(0.05, 0.025, 0.012, 0.58));
        FillVertical(context, x, y, width, Math.Min(S(6), height), S(3), new Color(0, 0, 0, 0.4), new Color(0, 0, 0, 0));
        Border(context, x, y, width, height, S(3), S(1), new Color(0, 0, 0, 0.5));
        FillBox(context, x + S(2), y + height - S(1), width - S(4), S(1), 0, new Color(1, 0.8, 0.55, 0.2));
    }

    public override void DrawButton(Context context, double width, double height, UiButtonKind kind, bool isHovered, bool isDown, bool isSelected)
    {
        double light = (isDown ? 0.78 : 1) * (isHovered && !isSelected ? 1.25 : 1);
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
