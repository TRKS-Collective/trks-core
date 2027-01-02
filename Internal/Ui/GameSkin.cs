using System;
using System.Collections.Generic;
using System.Reflection;
using Cairo;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>
/// Gives the windows of the game, and of other mods that are built with the parts of the game, the leather of the TRKS windows. It only
/// changes how they are painted, on this player's screen, and puts everything back when it is switched off or the player leaves.
/// </summary>
public static class GameSkin
{
    private const string PatchId = "trkscore.gameskin";

    private static readonly Dictionary<FieldInfo, double[]> originalColors = new();
    private static readonly AssetLocation Amber = new("trkscore", "gui/amber.png"); // fills sliders
    private static AssetLocation? originalWater;
    private static Harmony? harmony;
    private static LeatherLook look = new(LeatherLook.Brown);

    public static bool IsOn => harmony != null;

    public static void SwitchOn(LeatherLook leather)
    {
        SwitchOff();
        look = leather;
        SetColors();
        originalWater = GuiElement.waterTextureName;
        GuiElement.waterTextureName = Amber;
        harmony = new Harmony(PatchId);
        Patch(typeof(GuiElementDialogBackground), nameof(GuiElement.ComposeElements), nameof(DrawBackground));
        Patch(typeof(GuiElementDialogTitleBar), nameof(GuiElementTextBase.ComposeTextElements), nameof(DrawTitle));
        Patch(typeof(GuiElementGameOverlay), nameof(GuiElement.ComposeElements), nameof(DrawOverlay));
        Patch(typeof(GuiElementInset), nameof(GuiElement.ComposeElements), nameof(DrawInset));
        Patch(typeof(GuiElementTextButton), "ComposeButton", nameof(DrawButton));
        Patch(typeof(GuiElementScrollbar), nameof(GuiElementScrollbar.RecomposeHandle), nameof(DrawHandle));
        Patch(typeof(GuiElementSwitch), "genOnTexture", nameof(DrawSwitchOn));
        Patch(typeof(GuiElementItemSlotGridBase), nameof(GuiElementItemSlotGridBase.DrawSlotBackground), nameof(DrawSpecialSlot));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GuiElementItemSlotGridBase), "ComposeInteractiveElements"), postfix: new HarmonyMethod(typeof(GameSkin), nameof(DrawSlots)));
    }

    public static void SwitchOff()
    {
        harmony?.UnpatchAll(PatchId);
        harmony = null;
        if (originalWater != null) GuiElement.waterTextureName = originalWater;
        originalWater = null;
        foreach (var (field, color) in originalColors) Array.Copy(color, (double[])field.GetValue(null)!, 4);
        originalColors.Clear();
    }

    private static void Patch(Type type, string method, string prefix)
        => harmony!.Patch(AccessTools.DeclaredMethod(type, method), prefix: new HarmonyMethod(typeof(GameSkin), prefix));

    // Many parts of the game take their colours from there when they are painted. The arrays stay the same, because some parts keep them.
    private static void SetColors()
    {
        double[] leather = look.LeatherColor, belt = look.BeltColor;
        Set(nameof(GuiStyle.DialogLightBgColor), leather, 0.85);
        Set(nameof(GuiStyle.DialogDefaultBgColor), leather, 0.9);
        Set(nameof(GuiStyle.DialogStrongBgColor), leather, 1);
        Set(nameof(GuiStyle.DialogBorderColor), [0.04, 0.02, 0.01], 0.6);
        Set(nameof(GuiStyle.DialogHighlightColor), Towards(leather, 0.45), 0.9);
        Set(nameof(GuiStyle.DialogDefaultTextColor), look.TextColor, 1);
        Set(nameof(GuiStyle.DialogSlotBackColor), look.SlotColor, 1);
        Set(nameof(GuiStyle.DialogSlotFrontColor), belt, 1);
        Set(nameof(GuiStyle.ButtonBackColor), belt, 1);
        Set(nameof(GuiStyle.ActiveButtonTextColor), look.AccentColor, 1);
        Set(nameof(GuiStyle.HotbarNumberTextColor), look.TextColor, 0.6);
        Set(nameof(GuiStyle.ActiveSlotColor), look.AccentColor, 1);
    }

    /// <summary>The colour on its way to pale, untreated leather.</summary>
    private static double[] Towards(double[] color, double share)
    {
        double[] pale = [0.82, 0.69, 0.52];
        return [color[0] + (pale[0] - color[0]) * share, color[1] + (pale[1] - color[1]) * share, color[2] + (pale[2] - color[2]) * share];
    }

    private static void Set(string name, double[] color, double alpha)
    {
        if (typeof(GuiStyle).GetField(name) is not { } field || field.GetValue(null) is not double[] { Length: 4 } current) return;
        originalColors[field] = (double[])current.Clone();
        for (int i = 0; i < 3; i++) current[i] = color[i];
        current[3] = alpha;
    }

    // ---- The parts. Each returns false, so the game does not paint its own. ----

    private static bool DrawBackground(GuiElementDialogBackground __instance, Context ctx, ICoreClientAPI ___api, bool ___withTitlebar)
    {
        var bounds = __instance.Bounds;
        bounds.CalcWorldBounds();
        // The bag begins behind the belt with the title. Some windows leave little space at the border, their edge is narrower.
        double top = ___withTitlebar ? GuiElement.scaled(GuiStyle.TitleBarHeight) / 2 : 0;
        double edge = ___withTitlebar && bounds.fixedPaddingX > LeatherLook.EdgeWidth + 3 ? LeatherLook.EdgeWidth : 5;
        look.DrawBag(ctx, ___api, bounds.bgDrawX, bounds.bgDrawY + top, bounds.OuterWidth, bounds.OuterHeight - top - 1, GuiElement.scaled(edge), ___withTitlebar);
        return false;
    }

    private static bool DrawTitle(GuiElementDialogTitleBar __instance, Context ctx, ImageSurface surface, ICoreClientAPI ___api)
    {
        if (__instance is UiTitleBar || isInside) return true;
        // The game also finds the places of the icons in there, so it paints on a surface that nobody sees.
        isInside = true;
        try
        {
            using var unseen = new ImageSurface(Format.Argb32, surface.Width, surface.Height);
            using var context = GuiElement.GenContext(unseen);
            __instance.ComposeTextElements(context, unseen);
        }
        finally
        {
            isInside = false;
        }

        var bounds = __instance.Bounds;
        look.DrawBelt(ctx, ___api, bounds.bgDrawX, bounds.bgDrawY, bounds.OuterWidth, bounds.OuterHeight);
        double middle = bounds.bgDrawY + bounds.OuterHeight / 2;
        look.DrawMedallion(ctx, bounds.bgDrawX + GuiElement.scaled(20), middle, GuiElement.scaled(9.5));
        var font = look.Title.WithFontSize(17);
        font.SetupContext(ctx);
        var extents = ctx.FontExtents;
        double x = bounds.drawX + GuiElement.scaled(36), y = middle + (extents.Ascent - extents.Descent) / 2 - GuiElement.scaled(0.5);
        ctx.SetSourceRGBA(0, 0, 0, 0.7);
        ctx.MoveTo(x + GuiElement.scaled(1), y + GuiElement.scaled(1.2));
        ctx.ShowText(__instance.Text());
        ctx.SetSourceRGBA(look.TextColor);
        ctx.MoveTo(x, y);
        ctx.ShowText(__instance.Text());
        UiTitleBar.DrawIcons(ctx, ___api, bounds, __instance.DisplayMoveModesInImmersiveMode);
        return false;
    }

    [ThreadStatic] private static bool isInside;

    private static readonly FieldInfo TitleText = AccessTools.Field(typeof(GuiElementTextBase), "text");

    private static string Text(this GuiElementDialogTitleBar bar) => TitleText.GetValue(bar) as string ?? "";

    private static bool DrawOverlay(GuiElementGameOverlay __instance, Context ctx, ICoreClientAPI ___api, double[] ___bgcolor)
    {
        // Some are only there to darken the world, and some are see-through on purpose.
        if (!ReferenceEquals(___bgcolor, GuiStyle.DialogDefaultBgColor) && !ReferenceEquals(___bgcolor, GuiStyle.DialogLightBgColor) && !ReferenceEquals(___bgcolor, GuiStyle.DialogStrongBgColor)) return true;
        var bounds = __instance.Bounds;
        bounds.CalcWorldBounds();
        look.DrawPanel(ctx, ___api, bounds.bgDrawX, bounds.bgDrawY, bounds.OuterWidth, bounds.OuterHeight,  ___bgcolor[3]);
        return false;
    }

    private static bool DrawInset(GuiElementInset __instance, Context ctx, float ___brightness)
    {
        var bounds = __instance.Bounds;
        bounds.CalcWorldBounds();
        if (___brightness < 1) look.DrawInset(ctx, bounds.drawX, bounds.drawY, bounds.InnerWidth, bounds.InnerHeight);
        return ___brightness >= 1;
    }

    private static bool DrawButton(GuiElementTextButton __instance, Context ctx, ImageSurface surface, EnumButtonStyle ___buttonStyle, GuiElementStaticText ___normalText, ref double ___textOffsetY)
    {
        if (___buttonStyle is not (EnumButtonStyle.Normal or EnumButtonStyle.Small or EnumButtonStyle.MainMenu)) return true;
        look.DrawButton(ctx, __instance.Bounds.OuterWidth, __instance.Bounds.OuterHeight, UiButtonKind.Normal, false, false, false);
        var extents = ___normalText.Font.GetFontExtents();
        var size = ___normalText.Font.GetTextExtents(___normalText.GetText());
        ___textOffsetY = (-extents.Ascent - size.YBearing + (___normalText.Bounds.InnerHeight + size.YBearing) / 2) / RuntimeEnv.GUIScale;
        ___normalText.Bounds.fixedY += ___textOffsetY;
        ___normalText.ComposeElements(ctx, surface);
        ___normalText.Bounds.fixedY -= ___textOffsetY;
        __instance.Bounds.CalcWorldBounds();
        return false;
    }

    private static void DrawSlots(GuiElementItemSlotGridBase __instance, ICoreClientAPI ___api)
    {
        int size = (int)GuiElement.scaled(GuiElementPassiveItemSlot.unscaledSlotSize);
        using var image = new ImageSurface(Format.Argb32, size, size);
        using var context = GuiElement.GenContext(image);
        look.DrawSlot(context, size, size);
        ___api.Gui.LoadOrUpdateCairoTexture(image, true, ref __instance.slotTexture);
    }

    /// <summary>Slots with a picture or a colour, such as the ones for armour and bags.</summary>
    private static bool DrawSpecialSlot(ICoreClientAPI api, double absSlotWidth, double absSlotHeight, double[] bgcolor, Action<Context>? extraDrawing, ref int __result)
    {
        using var image = new ImageSurface(Format.Argb32, (int)absSlotWidth, (int)absSlotHeight);
        using var context = GuiElement.GenContext(image);
        look.DrawSlot(context, image.Width, image.Height, ReferenceEquals(bgcolor, GuiStyle.DialogSlotBackColor) ? null : bgcolor);
        if (extraDrawing != null)
        {
            // The game paints the picture in black, which nobody would see here. So only its shape is used.
            using var picture = new ImageSurface(Format.Argb32, image.Width, image.Height);
            using (var pictureContext = GuiElement.GenContext(picture)) extraDrawing(pictureContext);
            context.SetSourceRGB(0.78, 0.72, 0.68);
            for (int i = 0; i < 2; i++) context.MaskSurface(picture, 0, 0);
        }
        __result = api.Gui.LoadCairoTexture(image, true);
        return false;
    }

    private static bool DrawHandle(GuiElementScrollbar __instance, ICoreClientAPI ___api, float ___currentHandleHeight, ref LoadedTexture ___handleTexture)
    {
        if (__instance.GetType() != typeof(GuiElementScrollbar)) return true;
        __instance.Bounds.CalcWorldBounds();
        using var image = new ImageSurface(Format.Argb32, Math.Max(1, (int)__instance.Bounds.InnerWidth), Math.Max(1, (int)___currentHandleHeight));
        using var context = GuiElement.GenContext(image);
        look.DrawHandle(context, image.Width, image.Height);
        ___api.Gui.LoadOrUpdateCairoTexture(image, true, ref ___handleTexture);
        return false;
    }

    private static bool DrawSwitchOn(GuiElementSwitch __instance, ICoreClientAPI ___api, double ___unscaledSize, double ___unscaledPadding, ref LoadedTexture ___onTexture)
    {
        int size = Math.Max(1, (int)GuiElement.scaled(___unscaledSize - 2 * ___unscaledPadding));
        using var image = new ImageSurface(Format.Argb32, size, size);
        using var context = GuiElement.GenContext(image);
        look.DrawChecked(context, size, __instance.Enabled ? 1 : 0.5);
        ___api.Gui.LoadOrUpdateCairoTexture(image, true, ref ___onTexture);
        return false;
    }
}
