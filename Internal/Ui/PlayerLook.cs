using System;
using System.Collections.Generic;
using System.Linq;
using TrksCore.Internal.Window;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TrksCore.Internal.Ui;

/// <summary>
/// The colour of the leather and whether the windows of the game have it too. Every player chooses that in the TRKS window, and it is
/// saved in the settings of their own game.
/// </summary>
internal sealed class PlayerLook : IDisposable
{
    private const string ColorKey = "trksWindowColor", PlainGameKey = "trksPlainGameWindows";

    private static readonly Dictionary<string, LeatherColors> Colors = new() { ["brown"] = LeatherLook.Brown, ["dark"] = LeatherLook.Black, ["night"] = LeatherLook.Night };

    private readonly ICoreClientAPI api;
    private readonly ILogger logger;

    public PlayerLook(ICoreClientAPI api, ILogger logger)
    {
        this.api = api;
        this.logger = logger;
        Apply();
        TrksWindow.AddChoice(api, TrksCoreModSystem.ModId, () => CoreText.Texts.Local("look-color"), () => CoreText.Texts.Local("look-color-about"), [.. Colors.Keys], word => CoreText.Texts.Local("look-color-" + word), () => Color, word => Change(() => Color = word));
        TrksWindow.AddSwitch(api, TrksCoreModSystem.ModId, () => CoreText.Texts.Local("look-game"), () => HasGameLeather, isOn => Change(() => HasGameLeather = isOn));
    }

    private string Color
    {
        get => api.Settings.String.Get(ColorKey) is { } word && Colors.ContainsKey(word) ? word : Colors.Keys.First();
        set => api.Settings.String[ColorKey] = value;
    }

    private bool HasGameLeather
    {
        get => !api.Settings.Bool.Get(PlainGameKey);
        set => api.Settings.Bool[PlainGameKey] = !value;
    }

    /// <summary>The game gets its own look back, also in its main menu.</summary>
    public void Dispose() => GameSkin.SwitchOff();

    private void Change(Action change)
    {
        change();
        // Not while the window still works on the click.
        api.Event.EnqueueMainThreadTask(() =>
        {
            Apply();
            foreach (var dialog in api.Gui.LoadedGuis.ToList())
            {
                // The game does the same after a change of the size of the interface.
                if (dialog is UiWindow window) window.Refresh();
                else if (dialog is UiHud hud) hud.Compose();
                else if (dialog is UiWheel wheel && wheel.IsOpened()) wheel.Rebuild();
                else foreach (var composer in dialog.Composers.Values) composer.recomposeOnRender = true;
            }
        }, "trks-look");
    }

    private void Apply()
    {
        var look = new LeatherLook(Colors[Color]);
        UiLook.Current = look;
        GameSkin.SwitchOff();
        if (!HasGameLeather) return;
        try
        {
            GameSkin.SwitchOn(look);
        }
        catch (Exception e)
        {
            // Another version of the game can have other parts. Then its windows stay as they are, and nothing else breaks.
            GameSkin.SwitchOff();
            logger.Warning("The windows of the game keep their own look: {0}", e);
        }
    }
}
