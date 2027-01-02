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
    private const double NavigationWidth = 168, Gap = 14, PageWidth = 640, PageHeight = 530, FooterHeight = 42;

    /// <summary>The field at the bottom that explains what the pointer is on, and the space around text in the dark fields.</summary>
    private const double ExplanationHeight = 52, Space = 16, RowSpace = 12;

    // The pages of a mod. All others have the name of a group of settings.
    private const string Start = "", OwnTab = "+", CommandsTab = "/", ItemsTab = "#", RightsTab = "!", GeneralTab = "*";

    private readonly Action<WindowChange> send;
    private WindowContent content = new();
    private string page = Overview;
    private string tab = Start;
    private string answer = "";
    private bool isError;

    /// <summary>A button that a mod added.</summary>
    private sealed record WindowButton(string ModId, System.Func<string> Name, System.Func<string> Text, Action Open, System.Func<bool>? IsAvailable);

    /// <summary>A switch or a choice that a mod added. It is only for this player.</summary>
    private sealed record WindowSwitch(string ModId, System.Func<string> Text, System.Func<bool>? IsOn, Action<bool>? Set, System.Func<bool>? IsAvailable, OwnChoice? Choice = null);

    private sealed record OwnChoice(System.Func<string> About, IReadOnlyList<string> Values, System.Func<string, string> NameOf, System.Func<string> Value, Action<string> Set);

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

    /// <summary>The same for one of a few words.</summary>
    /// <param name="nameOf">What the player reads for a value.</param>
    internal static void AddChoice(ICoreClientAPI api, string modId, System.Func<string> text, System.Func<string> about, IReadOnlyList<string> values, System.Func<string, string> nameOf, System.Func<string> value, Action<string> set)
        => Switches(api).Add(new(modId, text, null, null, null, new(about, values, nameOf, value, set)));

    protected override string WindowId => "trks-window";

    protected override string Title => Text("window-title");

    protected override (double Width, double Height) ContentSize => (NavigationWidth + Gap + PageWidth, PageHeight + FooterHeight);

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
        => content.Mods.SelectMany(mod => mod.Settings.Select(setting => (object)(mod.Id, setting.Path, setting.Restart)).Prepend((mod.Id, mod.Name, mod.Version, mod.Update, mod.Commands.Count, string.Join('\n', mod.Rights.Select(line => line.Name + line.Who)))));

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

        const double x = NavigationWidth + Gap, top = PageHeight - ExplanationHeight;
        area.Inset(x, top, PageWidth, ExplanationHeight);
        area.ChangingText(x + Space + 6, top + 8, PageWidth - 2 * Space - 12, ExplanationHeight - 10, "", UiLook.Current.Muted, "explanation");
        ShowAnswer();

        const double footer = PageHeight + 10;
        double keys = area.Keys(x, footer + 4, WindowClient.HotkeyCode);
        if (keys > 0) area.Muted(x + keys + 10, footer + 7, 260, Text("window-key-about"));
        area.Button(area.Width - 120, footer, 120, Text("window-website"), () => OpenLink("https://trks-collective.dev"));
        area.Button(area.Width - 250, footer, 120, "Discord", () => OpenLink("https://discord.gg/jAdVBVCfq"));
    }

    /// <summary>The dark field that everything to read lies in. Its rows are as wide as the field, with Space in front of the text.</summary>
    private void Field(UiPage area, double top, Action<UiPage> build)
    {
        const double x = NavigationWidth + Gap, border = 6;
        double height = PageHeight - ExplanationHeight - 8 - top;
        area.Inset(x, top, PageWidth, height);
        Scroll(area, x + border, top + border, PageWidth - 2 * border, height - 2 * border, build);
    }

    private void Explain(string text) => ShowText(text, UiLook.Current.MutedColor);

    private void BuildOverview(UiPage area)
    {
        double top = area.Text(NavigationWidth + Gap, 2, PageWidth, Text("window-welcome"), UiLook.Current.Heading) + 12;
        Field(area, top, list =>
        {
            double y = 4 + list.Text(Space, 4, list.Width - 2 * Space, Text("window-about")) + RowSpace;
            foreach (var mod in content.Mods)
            {
                list.Divider(Space, y, list.Width - 2 * Space);
                y += BuildCard(list, y, mod);
            }
        });
    }

    /// <summary>A mod on the first page, with a button that leads to its own page.</summary>
    private double BuildCard(UiPage list, double y, WindowMod mod)
    {
        const double button = 110;
        double textWidth = list.Width - button - 3 * Space, aboutHeight = mod.About == "" ? 0 : list.HeightOf(mod.About, UiLook.Current.Muted, textWidth);
        double height = Math.Max(56, 22 + aboutHeight + 2 * RowSpace);
        list.Text(Space, y + RowSpace, textWidth, mod.Name, UiLook.Current.Name);
        string version = mod.Update == "" ? "v" + mod.Version : Text("window-update", mod.Version, mod.Update);
        list.Text(Space, y + RowSpace + 1, textWidth, version, mod.Update == "" ? UiLook.Current.Muted : UiLook.Current.Muted.WithColor(UiLook.Current.AccentColor), EnumTextOrientation.Right);
        if (mod.About != "") list.Muted(Space, y + RowSpace + 22, textWidth, mod.About);
        list.Button(list.Width - Space - button, y + height / 2 - 16, button, Text("window-open"), () => Show(mod.Id));
        return height;
    }

    private void BuildMod(UiPage area, WindowMod mod)
    {
        const double x = NavigationWidth + Gap;
        double top = area.Text(x, 2, PageWidth, mod.Name, UiLook.Current.Heading) + 8;
        area.Text(x, 6, PageWidth, "v" + mod.Version, UiLook.Current.Muted, EnumTextOrientation.Right);

        var tabs = new List<(string, string)> { (Start, Text("window-tab-start")) };
        if (OwnSwitches(mod).Count > 0) tabs.Add((OwnTab, Text("window-own")));
        if (mod.Commands.Count > 0) tabs.Add((CommandsTab, Text("window-tab-commands")));
        if (ItemsOf(mod).Count > 0) tabs.Add((ItemsTab, Text("window-tab-items")));
        if (mod.Rights.Count > 0) tabs.Add((RightsTab, Text("window-tab-rights")));
        tabs.AddRange(mod.Settings.Select(setting => setting.Group).Distinct().Select(group => group == "" ? (GeneralTab, Text("window-settings")) : (group, group)));
        // Everything from here on is for admins, other players do not get it from the server.
        string? firstGroup = mod.Rights.Count > 0 ? RightsTab : mod.Settings.Count == 0 ? null : mod.Settings[0].Group == "" ? GeneralTab : mod.Settings[0].Group;
        if (!tabs.Exists(entry => entry.Item1 == tab)) tab = Start;
        top += area.Tabs(x, top, PageWidth, tabs, tab, ShowTab, firstGroup, Text("window-for-admins"));

        Field(area, top, list =>
        {
            if (tab == Start) BuildStart(list, mod);
            else if (tab == OwnTab) BuildOwn(list, mod);
            else if (tab == CommandsTab) BuildCommands(list, mod);
            else if (tab == ItemsTab) BuildItems(list, mod);
            else if (tab == RightsTab) BuildRights(list, mod);
            else BuildSettings(list, mod, mod.Settings.Where(setting => setting.Group == (tab == GeneralTab ? "" : tab)));
        });
    }

    /// <summary>What the mod is for, its windows, and how it works.</summary>
    private void BuildStart(UiPage list, WindowMod mod)
    {
        double y = 4, inner = list.Width - 2 * Space;
        if (mod.About != "") y += list.Text(Space, y, inner, mod.About) + RowSpace;
        foreach (var button in AvailableButtons.Where(button => button.ModId == mod.Id))
        {
            const double width = 180;
            double textWidth = inner - width - Space, textHeight = list.HeightOf(button.Text(), UiLook.Current.Muted, textWidth), height = Math.Max(32, textHeight) + 2 * RowSpace;
            list.Divider(Space, y, inner);
            list.Muted(Space, y + (height - textHeight) / 2, textWidth, button.Text());
            list.Button(list.Width - Space - width, y + height / 2 - 16, width, button.Name(), () => Open(button), UiButtonKind.Primary);
            y += height;
        }

        if (mod.Tips.Count > 0)
        {
            list.Divider(Space, y, inner);
            y += RowSpace;
            y += list.Text(Space, y, inner, Text("window-tips"), UiLook.Current.Heading) + RowSpace;
        }
        foreach (var tip in mod.Tips)
        {
            list.Text(Space, y, inner, tip.Name, UiLook.Current.Name);
            double keys = tip.Hotkey == "" ? 0 : list.Keys(Space, y + 24, tip.Hotkey);
            double left = keys > 0 ? Space + keys + 12 : Space;
            y += 22 + Math.Max(keys > 0 ? 28 : 0, list.Muted(left, y + 22, list.Width - Space - left, tip.Text)) + RowSpace;
        }
        if (mod.About == "" && mod.Tips.Count == 0) list.Text(Space, y, inner, Text("window-nothing"));
    }

    private List<WindowSwitch> OwnSwitches(WindowMod mod) => Switches(capi).Where(own => own.ModId == mod.Id && own.IsAvailable?.Invoke() != false).ToList();

    /// <summary>What a player sets for themselves.</summary>
    private void BuildOwn(UiPage list, WindowMod mod)
    {
        double y = 4 + list.Muted(Space, 4, list.Width - 2 * Space, Text("window-own-about")) + RowSpace;
        foreach (var own in OwnSwitches(mod))
        {
            list.Divider(Space, y, list.Width - 2 * Space);
            y += BuildSwitch(list, y, own);
        }
    }

    private static void BuildCommands(UiPage list, WindowMod mod)
    {
        double inner = list.Width - 2 * Space, y = 4 + list.Muted(Space, 4, inner, Text("window-commands-about")) + RowSpace;
        bool isAdminPart = false;
        foreach (var command in mod.Commands)
        {
            list.Divider(Space, y, inner);
            y += RowSpace;
            if (command.IsForAdmins && !isAdminPart)
            {
                isAdminPart = true;
                y += list.Text(Space, y, inner, Text("window-admin-commands"), UiLook.Current.Heading) + RowSpace;
            }
            list.Text(Space, y, inner, command.Name, UiLook.Current.Name);
            y += 22;
            y += list.Text(Space, y, inner, command.Text, UiLook.Current.Muted.WithColor(UiLook.Current.TextColor)) + 2;
            if (command.Syntax != "") y += list.Muted(Space, y, inner, command.Syntax);
            y += RowSpace;
        }
    }

    /// <summary>What decides who may use something, to change right here, and below all commands with the players who may use them.</summary>
    private void BuildRights(UiPage list, WindowMod mod)
    {
        double inner = list.Width - 2 * Space, y = 4;
        var settings = mod.Settings.Where(setting => setting.IsPrivilege).ToList();
        y += list.Muted(Space, y, inner, Text(settings.Count > 0 ? "window-rights-about" : "window-rights-about-fixed")) + RowSpace;
        foreach (var setting in settings)
        {
            list.Divider(Space, y, inner);
            y += BuildSetting(list, y, mod, setting, setting.Section);
        }

        bool? isAdminPart = null;
        foreach (var command in mod.Rights)
        {
            list.Divider(Space, y, inner);
            y += RowSpace;
            if (command.IsForAdmins != isAdminPart)
            {
                isAdminPart = command.IsForAdmins;
                y += list.Text(Space, y, inner, Text(command.IsForAdmins ? "window-admin-commands" : "window-all-commands"), UiLook.Current.Heading) + RowSpace;
            }
            const double whoWidth = 150;
            list.Text(list.Width - Space - whoWidth, y + 1, whoWidth, command.Who, UiLook.Current.Muted.WithColor(UiLook.Current.AccentColor), EnumTextOrientation.Right);
            y += list.Text(Space, y, inner - whoWidth - Space, command.Name, UiLook.Current.Name) + 2;
            if (command.Text != "") y += list.Text(Space, y, inner - whoWidth - Space, command.Text, UiLook.Current.Muted.WithColor(UiLook.Current.TextColor)) + 2;
            if (command.Syntax != "") y += list.Muted(Space, y, inner, Text("window-long-form", command.Syntax));
            y += RowSpace;
        }
    }

    /// <summary>A block or an item with the code that commands such as /giveitem and the files of the game need.</summary>
    private sealed record ModItem(ItemStack Stack, string Name, string Code);

    private readonly Dictionary<string, List<ModItem>> items = new();

    /// <summary>Everything of the mod that is in the creative inventory. It is the same as long as the game runs.</summary>
    private List<ModItem> ItemsOf(WindowMod mod)
    {
        if (items.TryGetValue(mod.Id, out var found)) return found;
        found = capi.World.Collectibles
            .Where(thing => thing.Code?.Domain == mod.Id && !thing.IsMissing && (thing.CreativeInventoryTabs?.Length > 0 || thing.CreativeInventoryStacks?.Length > 0))
            .Select(thing =>
            {
                var stack = thing.CreativeInventoryStacks?.FirstOrDefault()?.Stacks?.FirstOrDefault()?.ResolvedItemstack ?? new ItemStack(thing);
                return new ModItem(stack, stack.GetName(), thing.Code.ToString());
            })
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(item => item.Code, StringComparer.Ordinal)
            .ToList();
        return items[mod.Id] = found;
    }

    private void BuildItems(UiPage list, WindowMod mod)
    {
        const double icon = 40, copy = 110, height = 54;
        double inner = list.Width - 2 * Space, left = Space + icon + 12, y = 4 + list.Muted(Space, 4, inner, Text("window-items-about")) + RowSpace;
        foreach (var item in ItemsOf(mod))
        {
            list.Divider(Space, y, inner);
            list.Add(new UiItem(capi, list.At(Space, y + (height - icon) / 2, icon, icon), item.Stack), isInteractive: true);
            double width = list.Width - left - copy - 2 * Space;
            list.Text(left, y + 8, width, item.Name, UiLook.Current.Name);
            list.Muted(left, y + 29, width, item.Code);
            list.Button(list.Width - Space - copy, y + height / 2 - 16, copy, Text("window-copy"), () =>
            {
                Copy(item.Code);
                Explain(Text("window-copied", item.Code));
            });
            y += height;
        }
    }

    private void BuildSettings(UiPage list, WindowMod mod, IEnumerable<WindowSetting> settings)
    {
        double inner = list.Width - 2 * Space, y = 4 + list.Muted(Space, 4, inner, Text("window-admins")) + RowSpace;
        string section = "";
        foreach (var setting in settings)
        {
            list.Divider(Space, y, inner);
            if (setting.Section != section)
            {
                section = setting.Section;
                y += RowSpace;
                y += list.Text(Space, y, inner, section, UiLook.Current.Heading) + 4;
            }
            y += BuildSetting(list, y, mod, setting);
        }
    }

    /// <returns>The height of the row.</returns>
    private static double BuildSwitch(UiPage list, double y, WindowSwitch own)
    {
        double control = own.Choice == null ? UiSwitch.Width : 180, textWidth = list.Width - control - 3 * Space, right = list.Width - Space - control;
        string about = own.Choice?.About() ?? "";
        double nameHeight = list.HeightOf(own.Text(), UiLook.Current.Name, textWidth), textHeight = nameHeight + (about == "" ? 0 : 2 + list.HeightOf(about, UiLook.Current.Muted, textWidth));
        double height = Math.Max(30, textHeight) + 2 * RowSpace - 4, middle = y + height / 2;
        list.Row(4, y + 2, list.Width - 8, height - 3, () => { });
        list.Text(Space, middle - textHeight / 2, textWidth, own.Text(), UiLook.Current.Name);
        if (about != "") list.Muted(Space, middle - textHeight / 2 + nameHeight + 2, textWidth, about);
        if (own.Choice is { } choice) list.Choice(right, middle - 15, control, choice.Values, choice.Value(), choice.Set, names: [.. choice.Values.Select(choice.NameOf)]);
        else list.Switch(right, middle - UiSwitch.Height / 2, own.IsOn!(), own.Set!);
        return height;
    }

    /// <summary>A short name with the explanation below, and on the right what the admin changes. More about it is in the field at the bottom.</summary>
    /// <param name="section">The part of the mod it belongs to, if the names alone do not say it.</param>
    /// <returns>The height of the row.</returns>
    private double BuildSetting(UiPage list, double y, WindowMod mod, WindowSetting setting, string section = "")
    {
        double control = setting.Kind switch { WindowSettingKind.Switch => UiSwitch.Width, WindowSettingKind.Number => 175, _ => 180 };
        double textWidth = list.Width - control - 3 * Space;
        var look = UiLook.Current;
        string name = setting.Name == "" ? setting.Text : setting.Name, explanation = setting.Name == "" ? "" : setting.Text;
        if (section != "" && setting.Name != "") name = $"{section}: {name}";
        var nameFont = setting.Name == "" ? look.Text : look.Name;
        double nameHeight = list.HeightOf(name, nameFont, textWidth) + (explanation == "" ? 0 : 2), textHeight = nameHeight + (explanation == "" ? 0 : list.HeightOf(explanation, look.Muted, textWidth));
        if (setting.IsWaiting) textHeight += 2 + list.HeightOf(setting.Restart, look.Muted, textWidth);
        double height = Math.Max(30, textHeight) + 2 * RowSpace - 4, middle = y + height / 2, right = list.Width - Space - control, top = middle - textHeight / 2;

        list.Row(4, y + 2, list.Width - 8, height - 3, () => Explain($"{name}: {setting.Hint}\n{setting.Restart}"));
        list.Text(Space, top, textWidth, name, nameFont);
        if (explanation != "") list.Muted(Space, top + nameHeight, textWidth, explanation);
        if (setting.IsWaiting) list.Text(Space, top + textHeight - list.HeightOf(setting.Restart, look.Muted, textWidth), textWidth, setting.Restart, look.Muted.WithColor(look.AccentColor));

        void Change(string value) => send(new WindowChange { ModId = mod.Id, Path = setting.Path, Value = value });
        switch (setting.Kind)
        {
            case WindowSettingKind.Switch:
                list.Switch(list.Width - Space - UiSwitch.Width, middle - UiSwitch.Height / 2, setting.Value == "true", isOn => Change(isOn ? "true" : "false"), setting.Path);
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

    /// <summary>The answer of the server if there is one, otherwise what the field at the bottom is for.</summary>
    private void ShowAnswer()
    {
        if (answer != "") ShowMessage(answer, isError, "explanation");
        else Explain(Text(Selected == null ? "window-point-overview" : tab is Start or OwnTab or CommandsTab or ItemsTab ? "window-point" : "window-point-setting"));
    }

    private void ShowText(string text, double[] color)
    {
        if (Page?.Get<GuiElementDynamicText>("explanation") is not { } line) return;
        line.Font.Color = color;
        line.SetNewText(text, forceRedraw: true);
    }

    private void Open(WindowButton button)
    {
        TryClose();
        button.Open();
    }

    // The newer ways do not exist in all versions of the game that Core supports.
#pragma warning disable CS0618
    private void OpenLink(string address) => capi.Gui.OpenLink(address);

    private void Copy(string text) => capi.Forms.SetClipboardText(text);
#pragma warning restore CS0618

    // All names start the same, and the list is narrow.
    private static string ShortName(string name) => name.StartsWith("TRKS ", StringComparison.Ordinal) ? name[5..] : name;
}
