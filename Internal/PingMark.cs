using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace TrksCore.Internal;

/// <summary>Client part: how a ping looks on the screen, a dot with a ring that spreads and the name of the player. The same in the world and on the map.</summary>
public sealed class PingMark : IDisposable
{
    public const string DefaultColor = "#ffc83d";

    public static readonly AssetLocation Sound = new("game:sounds/effect/receptionbell");
    public const float Volume = 0.4f;

    // TRKS Guilds reads it under this name too, for the pings on the map.
    private const string MutedSetting = "trks-ping-muted";

    private const double DotSize = 18, RingSize = 64, RingSeconds = 1.4, FadeSeconds = 0.7;

    private readonly ICoreClientAPI api;
    private readonly long startMs;
    private readonly double seconds;
    private readonly LoadedTexture dot, ring, label;
    private LoadedTexture note;
    private string noteText = "";

    /// <param name="hex">The colour, such as "#ffc83d".</param>
    public PingMark(ICoreClientAPI api, string name, string hex, double seconds)
    {
        this.api = api;
        this.seconds = seconds;
        startMs = api.InWorldEllapsedMilliseconds;
        double[] color = ColorUtil.Hex2Doubles(hex);
        dot = DrawTexture(DotSize, (context, size) =>
        {
            Circle(context, size, size / 2 - 1, [0, 0, 0, 0.75]);
            Circle(context, size, size / 2 - GuiElement.scaled(3), color);
        });
        ring = DrawTexture(RingSize, (context, size) =>
        {
            context.LineWidth = GuiElement.scaled(4);
            context.SetSourceRGBA(color[0], color[1], color[2], 1);
            context.Arc(size / 2, size / 2, size / 2 - context.LineWidth, 0, 2 * Math.PI);
            context.Stroke();
        });
        label = api.Gui.TextTexture.GenTextTexture(name, Font().WithColor(color));
        note = new LoadedTexture(api);
    }

    /// <summary>What this player chose. The game saves it with its own settings.</summary>
    public static bool HasSound(ICoreClientAPI api) => !api.Settings.Bool[MutedSetting];

    public static void SetSound(ICoreClientAPI api, bool isOn) => api.Settings.Bool[MutedSetting] = !isOn;

    private double Age => (api.InWorldEllapsedMilliseconds - startMs) / 1000.0;

    public bool IsOver => Age >= seconds;

    /// <summary>Draws it around this point of the screen. Only while the game draws its windows.</summary>
    /// <param name="extra">A second line below the name.</param>
    /// <param name="inside">The text stays in this area.</param>
    public void Draw(double x, double y, float z, string extra = "", ElementBounds? inside = null)
    {
        double age = Age;
        float alpha = (float)Math.Clamp((seconds - age) / FadeSeconds, 0, 1);
        if (alpha <= 0) return;

        double spread = age % RingSeconds / RingSeconds;
        DrawCentered(ring, x, y, z, 0.3 + 0.7 * spread, alpha * (float)(1 - spread));
        DrawCentered(dot, x, y, z + 1, 1, alpha);

        if (extra != noteText)
        {
            noteText = extra;
            api.Gui.TextTexture.GenOrUpdateTextTexture(extra, Font(), ref note);
        }
        double height = label.Height + (extra == "" ? 0 : note.Height);
        double top = y + GuiElement.scaled(DotSize / 2 + 2);
        if (inside != null && top + height > inside.renderY + inside.InnerHeight) top = y - GuiElement.scaled(DotSize / 2 + 2) - height;
        DrawText(label, x, top, z + 1, alpha, inside);
        if (extra != "") DrawText(note, x, top + label.Height, z + 1, alpha, inside);
    }

    public void Dispose()
    {
        dot.Dispose();
        ring.Dispose();
        label.Dispose();
        note.Dispose();
    }

    private static CairoFont Font() => CairoFont.WhiteSmallText().WithWeight(FontWeight.Bold).WithStroke([0, 0, 0, 0.8], 2);

    private static void Circle(Context context, int size, double radius, double[] color)
    {
        context.SetSourceRGBA(color);
        context.Arc(size / 2.0, size / 2.0, radius, 0, 2 * Math.PI);
        context.Fill();
    }

    private LoadedTexture DrawTexture(double unscaledSize, Action<Context, int> draw)
    {
        int size = (int)Math.Ceiling(GuiElement.scaled(unscaledSize));
        using var surface = new ImageSurface(Format.Argb32, size, size);
        using var context = new Context(surface);
        draw(context, size);
        return new LoadedTexture(api, api.Gui.LoadCairoTexture(surface, linearMag: true), size, size);
    }

    private void DrawCentered(LoadedTexture texture, double x, double y, float z, double scale, float alpha)
        => Draw(texture, x - texture.Width * scale / 2, y - texture.Height * scale / 2, z, scale, alpha);

    private void DrawText(LoadedTexture texture, double x, double y, float z, float alpha, ElementBounds? inside)
    {
        double left = x - texture.Width / 2.0;
        if (inside != null) left = Math.Max(inside.renderX, Math.Min(left, inside.renderX + inside.InnerWidth - texture.Width));
        Draw(texture, left, y, z, 1, alpha);
    }

    // The colours of a Cairo picture are already multiplied with its transparency, so all four parts fade.
    private void Draw(LoadedTexture texture, double x, double y, float z, double scale, float alpha)
        => api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, x, y, texture.Width * scale, texture.Height * scale, z, new Vec4f(alpha, alpha, alpha, alpha));
}
