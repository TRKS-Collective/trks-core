using System;
using System.Collections.Generic;
using System.Linq;
using TrksCore.Internal.Ui;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Util;

namespace TrksCore.Internal.Window;

/// <summary>
/// The one window of all TRKS mods. Its first page shows what is installed and leads to the windows of the mods, and every mod has a
/// page of its own, where admins also find its settings.
/// </summary>
public sealed class TrksWindow : UiWindow
{
    private const string SharedKey = "trkscore-window-buttons", SwitchesKey = "trkscore-window-switches", Overview = "";
    private const double NavigationWidth = 176, Gap = 20, PageWidth = 560, PageHeight = 440;

    private readonly Action<WindowChange> send;
    private WindowContent content = new();
    private string page = Overview;
    private string answer = "";
    private bool isError;

    /// <summary>A button that a mod added.</summary>
    private sealed record WindowButton(string ModId, System.Func<string> Name, System.Func<string> Text, Action Open, System.Func<bool>? IsAvailable);

    /// <summary>A switch that a mod added. It is only for this player.</summary>
    private sealed record WindowSwitch(string ModId, System.Func<string> Text, System.Func<bool> IsOn, Action<bool> Set, System.Func<bool>? IsAvailable);

    public TrksWindow(ICoreClientAPI capi, Action<WindowChange> send) : base(capi)
    {
        this.send = send;
    }

    /// <summary>Adds a button for a window or something else of a mod. Call it in StartClientSide.</summary>
    /// <param name="name">What is on the button, in the language of the player.</param>
    /// <param name="text">One sentence about it.</param>
    /// <param name="isAvailable">False hides it, for example while a part of the mod is switched off on the server.</param>
    public static void AddButton(ICoreClientAPI api, string modId, System.Func<string> name, System.Func<string> text, Action open, System.Func<bool>? isAvailable = null)
        => Buttons(api).Add(new(modId, name, text, open, isAvailable));

    /// <summary>Adds a switch to the page of a mod that every player sets for themselves. The mod saves it. Call it in StartClientSide.</summary>
    /// <param name="text">What it does, in the language of the player.</param>
    /// <param name="isAvailable">False hides it, for example while a part of the mod is switched off on the server.</param>
    public static void AddSwitch(ICoreClientAPI api, string modId, System.Func<string> text, System.Func<bool> isOn, Action<bool> set, System.Func<bool>? isAvailable = null)
        => Switches(api).Add(new(modId, text, isOn, set, isAvailable));

    protected override string WindowId => "trks-window";

    protected override string Title => Text("window-title");

    protected override (double Width, double Height) ContentSize => (NavigationWidth + Gap + PageWidth, PageHeight + 44);

    /// <summary>Takes what the server sent. Parts that are already there only get new values, so nobody is interrupted while typing.</summary>
    public void Update(WindowContent newContent)
    {
        bool isSame = Layout(content).SequenceEqual(Layout(newContent));
        content = newContent;
        answer = newContent.Answer.Replace('\n', ' ');
        isError = newContent.IsError;
        if (Selected == null) page = Overview;
        if (!IsOpened()) return;
        if (!isSame)
        {
            Rebuild();
            return;
        }
        foreach (var setting in Selected?.Settings ?? [])
        {
            if (Page!.Get<UiSwitch>(setting.Path) is { } toggle) toggle.IsOn = setting.Value == "true";
            if (Page.Get<UiChoice>(setting.Path) is { } choice) choice.Value = setting.Value;
            Page.Get<UiTextInput>(setting.Path)?.Update(setting.Value);
        }
        ShowAnswer();
    }

    /// <param name="modId">The mod whose page opens, or "" for the first page.</param>
    public void Show(string modId)
    {
        FinishTyping();
        page = modId;
        answer = "";
        if (IsOpened()) Rebuild(toTop: true);
        else TryOpen();
    }

    private static string Text(string key, params object[] args) => CoreText.Texts.Local(key, args);

    private static List<WindowButton> Buttons(ICoreAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new List<WindowButton>());

    private static List<WindowSwitch> Switches(ICoreAPI api) => ObjectCacheUtil.GetOrCreate(api, SwitchesKey, () => new List<WindowSwitch>());

    private IEnumerable<WindowButton> AvailableButtons => Buttons(capi).Where(button => button.IsAvailable?.Invoke() != false);

    private WindowMod? Selected => content.Mods.Find(mod => mod.Id == page);

    /// <summary>Everything that decides which parts the window has. Without the values.</summary>
    private static IEnumerable<object> Layout(WindowContent content)
        => content.Mods.SelectMany(mod => mod.Settings.Select(setting => (object)(mod.Id, setting.Path, setting.Restart)).Prepend((mod.Id, mod.Name, mod.Version, mod.Update)));

    protected override void Build(UiPage area)
    {
        area.Inset(0, 0, NavigationWidth, PageHeight);
        double y = 8;
        foreach (var (id, name) in content.Mods.Select(mod => (mod.Id, ShortName(mod.Name))).Prepend((Overview, Text("window-overview"))))
        {
            area.Button(8, y, NavigationWidth - 16, name, () => Show(id), UiButtonKind.Tab).IsSelected = id == page;
            y += 38;
        }

        if (Selected is { } mod) BuildMod(area, mod);
        else BuildOverview(area);

        area.ChangingText(0, PageHeight + 6, area.Width, 42, "", key: "answer");
        ShowAnswer();
    }

    private void BuildOverview(UiPage area)
    {
        const double x = NavigationWidth + Gap;
        double y = area.Heading(x, 0, PageWidth, Text("window-welcome"));
        y += area.Text(x, y, PageWidth, Text("window-about")) + 14;
        foreach (var mod in content.Mods)
        {
            area.Inset(x, y, PageWidth, 34);
            area.Text(x + 12, y + 7, 260, mod.Name);
            string state = mod.Update == "" ? $"v{mod.Version}" : Text("window-update", mod.Version, mod.Update);
            area.Text(x + 272, y + 7, PageWidth - 284, state, mod.Update == "" ? UiLook.Current.Muted : UiLook.Current.Text.WithColor(UiLook.Current.AccentColor), EnumTextOrientation.Right);
            y += 40;
        }

        y += 12;
        double left = x;
        foreach (var button in AvailableButtons.Where(button => content.Mods.Exists(mod => mod.Id == button.ModId)))
        {
            if (left + 180 > x + PageWidth) (left, y) = (x, y + 40);
            area.Button(left, y, 180, button.Name(), () => Open(button), UiButtonKind.Primary);
            area.Hint(left, y, 180, 32, button.Text());
            left += 190;
        }
        area.Button(x, PageHeight - 32, 180, "Discord", () => OpenLink("https://discord.gg/jAdVBVCfq"));
        area.Button(x + 190, PageHeight - 32, 180, Text("window-website"), () => OpenLink("https://trks-collective.dev"));
    }

    private void BuildMod(UiPage area, WindowMod mod)
    {
        const double x = NavigationWidth + Gap;
        Scroll(area, x, 0, PageWidth, PageHeight, list =>
        {
            double y = list.Heading(0, 0, list.Width, mod.Name);
            var buttons = AvailableButtons.Where(button => button.ModId == mod.Id).ToList();
            foreach (var button in buttons)
            {
                list.Button(0, y, 190, button.Name(), () => Open(button), UiButtonKind.Primary);
                list.Muted(204, y + 7, list.Width - 204, button.Text());
                y += 42;
            }
            var switches = Switches(capi).Where(own => own.ModId == mod.Id && own.IsAvailable?.Invoke() != false).ToList();
            if (switches.Count > 0) y += list.Heading(0, y + (buttons.Count > 0 ? 8 : 0), list.Width, Text("window-own")) + 8;
            foreach (var own in switches) y += BuildSwitch(list, y, own) + 8;

            bool isFirst = buttons.Count == 0 && switches.Count == 0;
            if (mod.Settings.Count == 0 && isFirst) list.Text(0, y, list.Width, Text("window-nothing"));

            string section = "";
            if (!isFirst && mod.Settings.Count > 0 && mod.Settings[0].Section == "") y += list.Heading(0, y + 8, list.Width, Text("window-settings")) + 8;
            foreach (var setting in mod.Settings)
            {
                if (setting.Section != section)
                {
                    section = setting.Section;
                    y += list.Heading(0, y + 10, list.Width, section) + 10;
                }
                y += BuildSetting(list, y, mod, setting) + 8;
            }
        });
    }

    /// <returns>The height of the row.</returns>
    private static double BuildSwitch(UiPage list, double y, WindowSwitch own)
    {
        const double space = 12;
        double textWidth = list.Width - UiSwitch.Width - 3 * space, textHeight = list.HeightOf(own.Text(), UiLook.Current.Text, textWidth);
        double height = Math.Max(46, textHeight + 16), middle = y + height / 2;

        list.Inset(0, y, list.Width, height);
        list.Text(space, middle - textHeight / 2, textWidth, own.Text());
        list.Switch(list.Width - space - UiSwitch.Width, middle - UiSwitch.Height / 2, own.IsOn(), own.Set);
        return height;
    }

    /// <returns>The height of the row.</returns>
    private double BuildSetting(UiPage list, double y, WindowMod mod, WindowSetting setting)
    {
        const double control = 150, space = 12;
        double textWidth = list.Width - control - 3 * space;
        var look = UiLook.Current;
        double textHeight = list.HeightOf(setting.Text, look.Text, textWidth), noteHeight = setting.Restart == "" ? 0 : 18;
        double height = Math.Max(46, textHeight + noteHeight + 16), middle = y + height / 2, right = list.Width - space - control;

        list.Inset(0, y, list.Width, height);
        list.Text(space, middle - (textHeight + noteHeight) / 2, textWidth, setting.Text);
        if (setting.Restart != "") list.Muted(space, middle + (textHeight - noteHeight) / 2 + 1, textWidth, setting.Restart);
        list.Hint(0, y, right, height, setting.Hint);

        void Change(string value) => send(new WindowChange { ModId = mod.Id, Path = setting.Path, Value = value });
        switch (setting.Kind)
        {
            case WindowSettingKind.Switch:
                list.Switch(list.Width - space - UiSwitch.Width, middle - UiSwitch.Height / 2, setting.Value == "true", isOn => Change(isOn ? "true" : "false"), setting.Path);
                break;
            case WindowSettingKind.Choice:
                list.Choice(right, middle - 15, control, setting.Choices, setting.Value, Change, setting.Path);
                break;
            default:
                list.Input(right, middle - 15, control, setting.Value, Change, key: setting.Path);
                break;
        }
        return height;
    }

    private void ShowAnswer() => ShowMessage(answer, isError, "answer");

    private void Open(WindowButton button)
    {
        TryClose();
        button.Open();
    }

    // The newer way does not exist in all versions of the game that Core supports.
#pragma warning disable CS0618
    private void OpenLink(string address) => capi.Gui.OpenLink(address);
#pragma warning restore CS0618

    // All names start the same, and the list is narrow.
    private static string ShortName(string name) => name.StartsWith("TRKS ", StringComparison.Ordinal) ? name[5..] : name;
}
