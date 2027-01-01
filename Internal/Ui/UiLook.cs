using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace TrksCore.Internal.Ui;

/// <summary>What a button is for, which decides how much it stands out.</summary>
public enum UiButtonKind
{
    Normal,

    /// <summary>The one thing that most players want to do in this window.</summary>
    Primary,

    /// <summary>Opens a page of the window. The open page is "selected".</summary>
    Tab,

    /// <summary>One of several pages next to each other. It stands on a line, see UiPage.Tabs.</summary>
    TopTab
}

/// <summary>
/// The look of all TRKS windows: colours, fonts and how each part is painted. Everything about the style is in here, so a change
/// reaches the windows of all TRKS mods at once. Sizes are in real pixels, S() turns a size of the layout into them.
/// </summary>
public abstract class UiLook
{
    /// <summary>The look that counts for every window.</summary>
    public static UiLook Current { get; internal set; } = new LeatherLook(LeatherLook.Brown);

    private static readonly AssetLocation Logo = new("trkscore", "gui/logo.png");
    private const int LogoSize = 128;

    // Colours of the TRKS logo.
    public static readonly double[] Orange = Hex("ff9d1c"), Violet = Hex("8b3ff0"), Cyan = Hex("22c8ff");

    /// <summary>Space between the border of the window and its content.</summary>
    public virtual double Padding => 22;

    public virtual double TitleHeight => 46;

    public abstract double[] TextColor { get; }

    /// <summary>For explanations and other text that should stay in the background.</summary>
    public abstract double[] MutedColor { get; }

    /// <summary>For headings and everything that is switched on.</summary>
    public abstract double[] AccentColor { get; }

    /// <summary>The dark ground that text stands on. For shapes that none of the methods here can paint, such as a wheel.</summary>
    public abstract double[] FieldColor { get; }

    protected virtual string TitleFontName => GuiStyle.StandardFontName;

    public CairoFont Title => Font(22, TextColor, TitleFontName, FontWeight.Bold);

    public CairoFont Heading => Font(18, AccentColor, TitleFontName, FontWeight.Bold);

    public CairoFont Text => Font(16, TextColor);

    public CairoFont Muted => Font(13.5, MutedColor);

    public CairoFont KeyFont => Font(13, [0.16, 0.1, 0.06, 1], weight: FontWeight.Bold);

    /// <summary>A short name with an explanation below it.</summary>
    public CairoFont Name => Font(15.5, TextColor, weight: FontWeight.Bold);

    public CairoFont ButtonFont => Font(15, TextColor, weight: FontWeight.Bold);

    /// <summary>Behind the explanations that appear under the mouse pointer. Nothing shines through, they lie on other text.</summary>
    public TextBackground HintBackground => new() { FillColor = [0.075, 0.05, 0.035, 0.97], BorderColor = [AccentColor[0], AccentColor[1], AccentColor[2], 0.6], BorderWidth = 1, Padding = 8 };

    /// <summary>The window itself, with the part for the title on top.</summary>
    public abstract void DrawWindow(Context context, ICoreClientAPI api, double width, double height, double titleHeight);

    /// <summary>A lowered area, for lists, groups and input fields.</summary>
    public abstract void DrawInset(Context context, double x, double y, double width, double height);

    /// <summary>Something to type or choose in. It has to be seen on a lowered area as well.</summary>
    public virtual void DrawInput(Context context, double x, double y, double width, double height) => DrawInset(context, x, y, width, height);

    public abstract void DrawButton(Context context, double width, double height, UiButtonKind kind, bool isHovered, bool isDown, bool isSelected);

    public abstract void DrawSwitch(Context context, double width, double height, bool isOn, bool isHovered);

    /// <summary>The cap of a key on the keyboard. The letter comes on top, in KeyFont.</summary>
    public abstract void DrawKey(Context context, double x, double y, double width, double height);

    /// <summary>The part of the scrollbar that moves.</summary>
    public abstract void DrawHandle(Context context, double width, double height);

    /// <summary>A bar that is filled up to a share from 0 to 1.</summary>
    public virtual void DrawBar(Context context, double x, double y, double width, double height, double share, double[] color)
    {
        DrawInset(context, x, y, width, height);
        double filled = (width - S(4)) * Math.Clamp(share, 0, 1);
        if (filled < 1) return;
        using var light = new LinearGradient(0, y, 0, y + height);
        light.AddColorStop(0, Mix(color, 1.25));
        light.AddColorStop(1, Mix(color, 0.7));
        Box(context, x + S(2), y + S(2), filled, height - S(4), S(1));
        context.SetSource(light);
        context.Fill();
    }

    /// <summary>Behind a display at the edge of the screen. The player chooses how much of the world shines through.</summary>
    public abstract void DrawHud(Context context, ICoreClientAPI api, double x, double y, double width, double height, double opacity);

    /// <summary>Around a display that the player can move now.</summary>
    public void DrawHudFrame(Context context, double x, double y, double width, double height) => Border(context, x, y, width, height, S(3), S(2), With(AccentColor, 0.9));

    /// <summary>From green over yellow to red.</summary>
    public static double[] HealthColor(double share) => [share > 0.5 ? 1.6 * (1 - share) : 0.8, share > 0.5 ? 0.62 : 1.25 * Math.Max(0, share), 0.2, 1];

    /// <summary>The ground of a UiWheel, around the given middle.</summary>
    /// <param name="count">How many parts it has.</param>
    public abstract void DrawWheel(Context context, ICoreClientAPI api, double x, double y, int count);

    /// <summary>Painted over the ground: the part under the mouse.</summary>
    public abstract void DrawWheelPart(Context context, double x, double y, int count, int part);

    /// <summary>The middle of a UiWheel, with a ring that is filled up to a share from 0 to 1.</summary>
    public abstract void DrawWheelMiddle(Context context, double x, double y, double? share, bool isLit);

    /// <summary>What lies over the field that the player types in.</summary>
    public ImageSurface PaintFocus(double width, double height)
    {
        var image = new ImageSurface(Format.Argb32, Math.Max(1, (int)width), Math.Max(1, (int)height));
        using var context = new Context(image);
        context.SetSourceRGBA(AccentColor[0], AccentColor[1], AccentColor[2], 0.13);
        context.Paint();
        return image;
    }

    /// <summary>A thin line between two parts of a page.</summary>
    public virtual void DrawLine(Context context, double x, double y, double width)
    {
        using var fade = new LinearGradient(x, 0, x + width, 0);
        fade.AddColorStop(0, With(AccentColor, 0.55));
        fade.AddColorStop(1, With(AccentColor, 0));
        context.Rectangle(x, y, width, Math.Max(1, S(1)));
        context.SetSource(fade);
        context.Fill();
    }

    /// <summary>Between two rows of a list. It should hardly be seen.</summary>
    public virtual void DrawDivider(Context context, double x, double y, double width)
    {
        context.Rectangle(x, y, width, Math.Max(1, S(1)));
        context.SetSourceRGBA(MutedColor[0], MutedColor[1], MutedColor[2], 0.16);
        context.Fill();
    }

    /// <summary>The wolf and the raccoon, as a square.</summary>
    public static void DrawLogo(Context context, ICoreClientAPI api, double x, double y, double size)
    {
        var picture = GuiElement.getPattern(api, Logo);
        picture.Extend = Extend.None;
        picture.Filter = Filter.Good;
        double scale = size / (LogoSize * RuntimeEnv.GUIScale); // The pattern already has the size of the interface in it.
        context.Save();
        context.Translate(x, y);
        context.Scale(scale, scale);
        context.SetSource(picture);
        context.Paint();
        context.Restore();
    }

    // ---- Help for painting ----

    internal static void Oval(Context context, double x, double y, double radiusX, double radiusY, double angle)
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

    protected static double S(double size) => GuiElement.scaled(size);

    protected static double[] Hex(string color, double alpha = 1)
    {
        int value = Convert.ToInt32(color, 16);
        return [(value >> 16 & 255) / 255.0, (value >> 8 & 255) / 255.0, (value & 255) / 255.0, alpha];
    }

    protected static Color With(double[] color, double alpha) => new(color[0], color[1], color[2], alpha);

    /// <summary>Lighter above 1, darker below.</summary>
    protected static Color Mix(double[] color, double factor) => new(Math.Min(1, color[0] * factor), Math.Min(1, color[1] * factor), Math.Min(1, color[2] * factor), 1);

    protected static void Box(Context context, double x, double y, double width, double height, double radius) => GuiElement.RoundRectangle(context, x, y, width, height, radius);

    protected static void FillBox(Context context, double x, double y, double width, double height, double radius, Color color)
    {
        Box(context, x, y, width, height, radius);
        context.SetSourceRGBA(color.R, color.G, color.B, color.A);
        context.Fill();
    }

    /// <summary>A border that stays inside of the box.</summary>
    protected static void Border(Context context, double x, double y, double width, double height, double radius, double thickness, Color color)
    {
        Box(context, x + thickness / 2, y + thickness / 2, width - thickness, height - thickness, radius);
        context.SetSourceRGBA(color.R, color.G, color.B, color.A);
        context.LineWidth = thickness;
        context.Stroke();
    }

    protected static void FillVertical(Context context, double x, double y, double width, double height, double radius, Color top, Color bottom)
    {
        using var gradient = new LinearGradient(0, y, 0, y + height);
        gradient.AddColorStop(0, top);
        gradient.AddColorStop(1, bottom);
        Box(context, x, y, width, height, radius);
        context.SetSource(gradient);
        context.Fill();
    }

    private static CairoFont Font(double size, double[] color, string? name = null, FontWeight weight = FontWeight.Normal)
        => new(size, name ?? GuiStyle.StandardFontName, (double[])color.Clone()) { FontWeight = weight };
}
