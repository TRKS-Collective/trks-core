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
    private const double NavigationWidth = 168, Gap = 20, PageWidth = 620, PageHeight = 470;

    // The pages of a mod. All others have the name of a group of settings.
    private const string Start = "", OwnTab = "+", CommandsTab = "/", GeneralTab = "*";

    private readonly Action<WindowChange> send;
    private WindowContent content = new();
    private string page = Overview;
    private string tab = Start;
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
        tab = Start;
        answer = "";
        if (IsOpened()) Rebuild(toTop: true);
        else TryOpen();
    }

    private void ShowTab(string name)
    {
        FinishTyping();
        tab = name;
        answer = "";
        Rebuild(toTop: true);
    }

    private static string Text(string key, params object[] args) => CoreText.Texts.Local(key, args);

    private static List<WindowButton> Buttons(ICoreAPI api) => ObjectCacheUtil.GetOrCreate(api, SharedKey, () => new List<WindowButton>());

    private static List<WindowSwitch> Switches(ICoreAPI api) => ObjectCacheUtil.GetOrCreate(api, SwitchesKey, () => new List<WindowSwitch>());

    private IEnumerable<WindowButton> AvailableButtons => Buttons(capi).Where(button => button.IsAvailable?.Invoke() != false);

    private WindowMod? Selected => content.Mods.Find(mod => mod.Id == page);

    /// <summary>Everything that decides which parts the window has. Without the values.</summary>
    private static IEnumerable<object> Layout(WindowContent content)
        => content.Mods.SelectMany(mod => mod.Settings.Select(setting => (object)(mod.Id, setting.Path, setting.Restart, setting.Default)).Prepend((mod.Id, mod.Name, mod.Version, mod.Update, mod.Commands.Count)));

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
        const double x = NavigationWidth + Gap, bottom = PageHeight - 46;
        Scroll(area, x, 0, PageWidth, bottom, list =>
        {
            double y = list.Heading(0, 0, list.Width, Text("window-welcome"));
            y += list.Text(0, y, list.Width, Text("window-about")) + 16;
            foreach (var mod in content.Mods) y += BuildCard(list, y, mod) + 8;
        });
        area.Button(x, PageHeight - 32, 150, "Discord", () => OpenLink("https://discord.gg/jAdVBVCfq"));
        area.Button(x + 160, PageHeight - 32, 150, Text("window-website"), () => OpenLink("https://trks-collective.dev"));
    }

    /// <summary>A mod on the first page, with a button that leads to its own page.</summary>
    private double BuildCard(UiPage list, double y, WindowMod mod)
    {
        const double space = 14, button = 110;
        double textWidth = list.Width - button - 3 * space, aboutHeight = mod.About == "" ? 0 : list.HeightOf(mod.About, UiLook.Current.Muted, textWidth);
        double height = Math.Max(52, 22 + aboutHeight + 24);
        list.Inset(0, y, list.Width, height);
        list.Text(space, y + 10, textWidth, mod.Name, UiLook.Current.ButtonFont);
        string version = mod.Update == "" ? "v" + mod.Version : Text("window-update", mod.Version, mod.Update);
        list.Text(space, y + 10, textWidth, version, mod.Update == "" ? UiLook.Current.Muted : UiLook.Current.Muted.WithColor(UiLook.Current.AccentColor), EnumTextOrientation.Right);
        if (mod.About != "") list.Muted(space, y + 34, textWidth, mod.About);
        list.Button(list.Width - space - button, y + height / 2 - 16, button, Text("window-open"), () => Show(mod.Id));
        return height;
    }

    private void BuildMod(UiPage area, WindowMod mod)
    {
        const double x = NavigationWidth + Gap;
        double top = area.Heading(x, 0, PageWidth, mod.Name);
        area.Text(x, 4, PageWidth, "v" + mod.Version, UiLook.Current.Muted, EnumTextOrientation.Right);

        var tabs = new List<(string, string)> { (Start, Text("window-tab-start")) };
        if (OwnSwitches(mod).Count > 0) tabs.Add((OwnTab, Text("window-own")));
        if (mod.Commands.Count > 0) tabs.Add((CommandsTab, Text("window-tab-commands")));
        tabs.AddRange(mod.Settings.Select(setting => setting.Group).Distinct().Select(group => group == "" ? (GeneralTab, Text("window-settings")) : (group, group)));
        // Everything from here on is for admins, other players do not get it from the server.
        string? firstGroup = mod.Settings.Count == 0 ? null : mod.Settings[0].Group == "" ? GeneralTab : mod.Settings[0].Group;
        if (!tabs.Exists(entry => entry.Item1 == tab)) tab = Start;
        top += area.Tabs(x, top - 4, PageWidth, tabs, tab, ShowTab, firstGroup, Text("window-for-admins")) - 4;

        Scroll(area, x, top, PageWidth, PageHeight - top, list =>
        {
            if (tab == Start) BuildStart(list, mod);
            else if (tab == OwnTab) BuildOwn(list, mod);
            else if (tab == CommandsTab) BuildCommands(list, mod);
            else BuildSettings(list, mod, mod.Settings.Where(setting => setting.Group == (tab == GeneralTab ? "" : tab)));
        });
    }

    /// <summary>What the mod is for, its windows, and how it works.</summary>
    private void BuildStart(UiPage list, WindowMod mod)
    {
        double y = 0;
        if (mod.About != "") y += list.Text(0, y, list.Width, mod.About) + 14;
        foreach (var button in AvailableButtons.Where(button => button.ModId == mod.Id))
        {
            const double width = 180, space = 14;
            double textWidth = list.Width - width - 3 * space, textHeight = list.HeightOf(button.Text(), UiLook.Current.Muted, textWidth), height = Math.Max(50, textHeight + 20);
            list.Inset(0, y, list.Width, height);
            list.Muted(space, y + (height - textHeight) / 2, textWidth, button.Text());
            list.Button(list.Width - space - width, y + height / 2 - 16, width, button.Name(), () => Open(button), UiButtonKind.Primary);
            y += height + 8;
        }

        if (mod.Tips.Count > 0) y += list.Heading(0, y + 6, list.Width, Text("window-tips")) + 6;
        foreach (var tip in mod.Tips)
        {
            const double space = 14;
            double width = list.Width - 2 * space, height = list.HeightOf(tip.Text, UiLook.Current.Muted, width) + 42;
            list.Inset(0, y, list.Width, height);
            list.Text(space, y + 10, width, tip.Name, UiLook.Current.ButtonFont);
            list.Muted(space, y + 31, width, tip.Text);
            y += height + 8;
        }
        if (y == 0) list.Text(0, 0, list.Width, Text("window-nothing"));
    }

    private List<WindowSwitch> OwnSwitches(WindowMod mod) => Switches(capi).Where(own => own.ModId == mod.Id && own.IsAvailable?.Invoke() != false).ToList();

    /// <summary>What a player sets for themselves.</summary>
    private void BuildOwn(UiPage list, WindowMod mod)
    {
        double y = list.Muted(0, 0, list.Width, Text("window-own-about")) + 12;
        foreach (var own in OwnSwitches(mod)) y += BuildSwitch(list, y, own) + 8;
    }

    private static void BuildCommands(UiPage list, WindowMod mod)
    {
        double y = list.Muted(0, 0, list.Width, Text("window-commands-about")) + 12;
        bool isAdminPart = false;
        foreach (var command in mod.Commands)
        {
            if (command.IsForAdmins && !isAdminPart)
            {
                isAdminPart = true;
                y += list.Heading(0, y + 6, list.Width, Text("window-admin-commands")) + 6;
            }
            const double space = 14;
            double width = list.Width - 2 * space, top = y;
            double textHeight = list.HeightOf(command.Text, UiLook.Current.Text, width), syntaxHeight = command.Syntax == "" ? 0 : list.HeightOf(command.Syntax, UiLook.Current.Muted, width) + 4;
            double height = 22 + textHeight + syntaxHeight + 20;
            list.Inset(0, y, list.Width, height);
            list.Text(space, top + 9, width, command.Name, UiLook.Current.ButtonFont.WithColor(UiLook.Current.AccentColor));
            list.Text(space, top + 31, width, command.Text);
            if (command.Syntax != "") list.Muted(space, top + 31 + textHeight + 4, width, command.Syntax);
            y += height + 8;
        }
    }

    private void BuildSettings(UiPage list, WindowMod mod, IEnumerable<WindowSetting> settings)
    {
        double y = list.Muted(0, 0, list.Width, Text("window-admins")) + 12;
        string section = "";
        foreach (var setting in settings)
        {
            if (setting.Section != section)
            {
                section = setting.Section;
                y += list.Heading(0, y + 6, list.Width, section) + 6;
            }
            y += BuildSetting(list, y, mod, setting) + 8;
        }
    }

    /// <returns>The height of the row.</returns>
    private static double BuildSwitch(UiPage list, double y, WindowSwitch own)
    {
        const double space = 14;
        double textWidth = list.Width - UiSwitch.Width - 3 * space, textHeight = list.HeightOf(own.Text(), UiLook.Current.Text, textWidth);
        double height = Math.Max(46, textHeight + 18), middle = y + height / 2;

        list.Inset(0, y, list.Width, height);
        list.Text(space, middle - textHeight / 2, textWidth, own.Text());
        list.Switch(list.Width - space - UiSwitch.Width, middle - UiSwitch.Height / 2, own.IsOn(), own.Set);
        return height;
    }

    /// <summary>A short name with the explanation below, and on the right what the admin changes.</summary>
    /// <returns>The height of the row.</returns>
    private double BuildSetting(UiPage list, double y, WindowMod mod, WindowSetting setting)
    {
        const double control = 170, space = 14;
        double textWidth = list.Width - control - 3 * space;
        var look = UiLook.Current;
        string name = setting.Name == "" ? setting.Text : setting.Name, explanation = setting.Name == "" ? "" : setting.Text;
        string note = string.Join("  ·  ", new[] { setting.Default, setting.Restart }.Where(part => part != ""));
        var nameFont = setting.Name == "" ? look.Text : look.ButtonFont;
        double nameHeight = list.HeightOf(name, nameFont, textWidth) + (explanation == "" ? 0 : 3), explanationHeight = explanation == "" ? 0 : list.HeightOf(explanation, look.Muted, textWidth);
        double noteHeight = note == "" ? 0 : list.HeightOf(note, look.Muted, textWidth) + 3, textHeight = nameHeight + explanationHeight + noteHeight;
        double height = Math.Max(48, textHeight + 20), middle = y + height / 2, right = list.Width - space - control, top = middle - textHeight / 2;

        list.Inset(0, y, list.Width, height);
        list.Text(space, top, textWidth, name, nameFont);
        if (explanation != "") list.Muted(space, top + nameHeight, textWidth, explanation);
        if (note != "") list.Text(space, top + nameHeight + explanationHeight + 3, textWidth, note, look.Muted.WithColor(look.AccentColor));
        list.Hint(0, y, right, height, setting.Hint);

        void Change(string value) => send(new WindowChange { ModId = mod.Id, Path = setting.Path, Value = value });
        switch (setting.Kind)
        {
            case WindowSettingKind.Switch:
                list.Switch(list.Width - space - UiSwitch.Width, middle - UiSwitch.Height / 2, setting.Value == "true", isOn => Change(isOn ? "true" : "false"), setting.Path);
                break;
            case WindowSettingKind.Choice:
                list.Choice(right, middle - 15, control, setting.Choices, setting.Value, Change, setting.Path, setting.ChoiceNames.Count == setting.Choices.Count ? setting.ChoiceNames : null);
                break;
            case WindowSettingKind.Number:
                const double field = 84;
                list.Input(right + control - field, middle - 15, field, setting.Value, Change, key: setting.Path);
                list.Text(right, middle - 9, control - field - 8, setting.Unit, look.Muted, EnumTextOrientation.Right);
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
