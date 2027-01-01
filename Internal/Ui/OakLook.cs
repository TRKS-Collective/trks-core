using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>Dark oak in an iron frame with a warm light from the upper right, like the covers of the TRKS mods.</summary>
public class OakLook : UiLook
{
    private static readonly AssetLocation Planks = new("gui/backgrounds/wood.png");
    private static readonly double[] Ivory = Hex("f0dfbd"), Sand = Hex("bfa888"), Amber = Hex("f2a63c"), Bronze = Hex("9a6a34"), Iron = Hex("4a4541"), DarkWood = Hex("3a2212");

    public override double[] TextColor => Ivory;

    public override double[] MutedColor => Sand;

    public override double[] AccentColor => Amber;

    protected override string TitleFontName => GuiStyle.DecorativeFontName;

    public override void DrawWindow(Context context, ICoreClientAPI api, double width, double height, double titleHeight)
    {
        double frame = S(7);
        context.Rectangle(0, 0, width, height);
        GuiElement.fillWithPattern(api, context, Planks, scale: 0.9f).Filter = Filter.Bilinear;

        // The planks of the game are grey, so this turns them into old, dark oak.
        context.Operator = Operator.Multiply;
        FillBox(context, 0, 0, width, height, 0, new Color(0.42, 0.25, 0.14, 1));
        context.Operator = Operator.Over;
        FillBox(context, 0, 0, width, height, 0, new Color(0.06, 0.03, 0.015, 0.42));

        // The light of the lantern and the dark corners far away from it.
        using (var light = new RadialGradient(width * 0.9, 0, 0, width * 0.9, 0, Math.Max(width, height) * 0.75))
        {
            light.AddColorStop(0, new Color(1, 0.62, 0.22, 0.36));
            light.AddColorStop(0.45, new Color(1, 0.5, 0.15, 0.08));
            light.AddColorStop(1, new Color(0, 0, 0, 0.3));
            context.Rectangle(0, 0, width, height);
            context.SetSource(light);
            context.Fill();
        }

        // The title lies on a board of its own.
        FillVertical(context, frame, frame, width - 2 * frame, titleHeight - frame, 0, new Color(0, 0, 0, 0.12), new Color(0, 0, 0, 0.42));
        FillVertical(context, frame, titleHeight, width - 2 * frame, S(3), 0, Mix(Iron, 1.35), Mix(Iron, 0.45));
        FillBox(context, frame, titleHeight + S(3), width - 2 * frame, S(1), 0, With(Bronze, 0.6));

        DrawFrame(context, width, height, frame);
    }

    private static void DrawFrame(Context context, double width, double height, double frame)
    {
        // Four bars of iron, lit from above, then a thin edge of bronze on the inside.
        FillVertical(context, 0, 0, frame, height, 0, Mix(Iron, 1.1), Mix(Iron, 0.6));
        FillVertical(context, width - frame, 0, frame, height, 0, Mix(Iron, 1.25), Mix(Iron, 0.6));
        FillVertical(context, 0, 0, width, frame, 0, Mix(Iron, 1.5), Mix(Iron, 0.7));
        FillVertical(context, 0, height - frame, width, frame, 0, Mix(Iron, 0.85), Mix(Iron, 0.4));
        Border(context, 0, 0, width, height, 0, S(1), new Color(0, 0, 0, 0.8));
        Border(context, frame - S(1), frame - S(1), width - 2 * frame + S(2), height - 2 * frame + S(2), 0, S(1), With(Bronze, 0.75));
        Border(context, frame, frame, width - 2 * frame, height - 2 * frame, 0, S(2), new Color(0, 0, 0, 0.35));

        double plate = S(20);
        foreach (double x in new[] { 0, width - plate })
        {
            foreach (double y in new[] { 0, height - plate })
            {
                FillVertical(context, x, y, plate, plate, S(2), Mix(Iron, 1.45), Mix(Iron, 0.7));
                Border(context, x, y, plate, plate, S(2), S(1), new Color(0, 0, 0, 0.7));
                DrawRivet(context, x + plate / 2, y + plate / 2, S(4));
            }
        }
    }

    private static void DrawRivet(Context context, double x, double y, double radius)
    {
        using var metal = new RadialGradient(x - radius * 0.35, y - radius * 0.4, 0, x, y, radius);
        metal.AddColorStop(0, Mix(Bronze, 1.7));
        metal.AddColorStop(1, Mix(Bronze, 0.45));
        context.Arc(x, y, radius, 0, 2 * Math.PI);
        context.SetSource(metal);
        context.FillPreserve();
        context.SetSourceRGBA(0, 0, 0, 0.7);
        context.LineWidth = S(1);
        context.Stroke();
    }

    public override void DrawInset(Context context, double x, double y, double width, double height)
    {
        FillBox(context, x, y, width, height, S(2), new Color(0.03, 0.018, 0.01, 0.55));
        Border(context, x, y, width, height, S(2), S(1), new Color(0, 0, 0, 0.55));
        FillBox(context, x + S(1), y + height - S(1), width - S(2), S(1), 0, With(Bronze, 0.45));
    }

    public override void DrawButton(Context context, double width, double height, UiButtonKind kind, bool isHovered, bool isDown, bool isSelected)
    {
        bool isTab = kind == UiButtonKind.Tab;
        if (isTab && !isSelected && !isHovered) return;

        double light = (isDown ? 0.75 : 1) * (isHovered && !isSelected ? 1.3 : 1);
        if (isTab)
        {
            using var fade = new LinearGradient(0, 0, width, 0);
            fade.AddColorStop(0, With(Amber, isSelected ? 0.34 : 0.16));
            fade.AddColorStop(1, With(Amber, isSelected ? 0.06 : 0.02));
            Box(context, 0, 0, width, height, S(2));
            context.SetSource(fade);
            context.Fill();
            if (isSelected) FillBox(context, 0, 0, S(4), height, S(1), Mix(Amber, 1));
            return;
        }

        var wood = kind == UiButtonKind.Primary ? Hex("a8641c") : Hex("5c3a20");
        FillVertical(context, 0, 0, width, height, S(3), Mix(wood, 1.2 * light), Mix(wood, 0.72 * light));
        Border(context, 0, 0, width, height, S(3), S(1), new Color(0, 0, 0, 0.75));
        Border(context, S(1), S(1), width - S(2), height - S(2), S(2), S(1), With(kind == UiButtonKind.Primary ? Amber : Bronze, isHovered ? 1 : 0.75));
        if (isSelected) Border(context, S(1), S(1), width - S(2), height - S(2), S(2), S(2), Mix(Amber, 1));
    }

    public override void DrawSwitch(Context context, double width, double height, bool isOn, bool isHovered)
    {
        DrawInset(context, 0, 0, width, height);
        if (isOn) FillVertical(context, S(2), S(2), width - S(4), height - S(4), S(1), With(Mix2(Amber, 0.95), 0.95), With(Mix2(Amber, 0.55), 0.95));
        double knob = width * 0.44, x = isOn ? width - knob - S(2) : S(2);
        FillVertical(context, x, S(2), knob, height - S(4), S(2), Mix(Iron, isHovered ? 2.4 : 2), Mix(Iron, 0.95));
        Border(context, x, S(2), knob, height - S(4), S(2), S(1), new Color(0, 0, 0, 0.75));
        DrawRivet(context, x + knob / 2, height / 2, S(3));
    }

    public override void DrawHandle(Context context, double width, double height)
    {
        FillVertical(context, 0, 0, width, height, S(2), Mix(Iron, 1.7), Mix(Iron, 1.1));
        Border(context, 0, 0, width, height, S(2), S(1), With(Bronze, 0.9));
    }

    private static double[] Mix2(double[] color, double factor) => [color[0] * factor, color[1] * factor, color[2] * factor, 1];
}
