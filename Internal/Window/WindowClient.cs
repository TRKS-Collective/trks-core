using Vintagestory.API.Client;

namespace TrksCore.Internal.Window;

/// <summary>Client part of the TRKS window: its key and the messages to and from the server.</summary>
internal sealed class WindowClient
{
    internal const string HotkeyCode = "trkswindow";

    private readonly ICoreClientAPI api;
    private readonly IClientNetworkChannel channel;
    private readonly TrksWindow window;

    public WindowClient(ICoreClientAPI api)
    {
        this.api = api;
        window = new TrksWindow(api, change => channel!.SendPacket(change));
        channel = api.Network.RegisterChannel(WindowServer.ChannelName)
            .RegisterMessageType<WindowRequest>()
            .RegisterMessageType<WindowChange>()
            .RegisterMessageType<WindowContent>()
            .SetMessageHandler<WindowContent>(content =>
            {
                window.Update(content);
                if (content.Open) window.Show("");
            });
        api.Input.RegisterHotKey(HotkeyCode, CoreText.Texts.Local("window-key"), GlKeys.Keypad0, HotkeyType.GUIOrOtherControls);
        api.Input.SetHotKeyHandler(HotkeyCode, _ => Toggle());
    }

    private bool Toggle()
    {
        if (window.IsOpened()) return window.TryClose();
        if (!channel.Connected)
        {
            api.TriggerIngameError(this, "trks-window", CoreText.Texts.Local("window-no-server"));
            return true;
        }
        channel.SendPacket(new WindowRequest());
        window.Show("");
        return true;
    }
}
