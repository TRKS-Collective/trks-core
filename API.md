# The API of TRKS Core

With this API your mod gets commands with help, settings, texts in the language of each player and more. A complete small mod is in [`examples/HelloCore`](examples/HelloCore), free to copy under the MIT license.

- **What counts as API:** everything public in the namespace `TrksCore.Api`. `TrksCore.Internal` is for the TRKS mods only and changes without notice.
- **What you can rely on:** new versions only add to the API. Nothing is removed or renamed.
- **What is allowed:** see the [license](LICENSE.md). In short: use it, but do not put `TrksCore.dll` into your own zip.
- **Side:** `RowList` runs on the client, everything else on the server. `ModTexts.Local` and `ModTexts.In` work on both.

## Set up your mod

1. Name TRKS Core in your `modinfo.json`, with the lowest version that has what you use. The game only knows minimum versions.

```json
"dependencies": {
  "game": "1.23.0-pre.5",
  "trkscore": "0.1.0"
}
```

2. Unpack the zip of TRKS Core and reference its dll. `Private` keeps it out of your own mod.

```xml
<Reference Include="TrksCore">
  <HintPath>path/to/trkscore/TrksCore.dll</HintPath>
  <Private>false</Private>
</Reference>
```

3. Tell your players to install TRKS Core, and link to [our page](https://github.com/TRKS-Collective/trks-core/releases). Without it the game leaves your mod out.

TRKS Core is ready before other mods start, as long as your `ExecuteOrder` is not below 0.

## Texts: `ModTexts`

Reads your language files in `assets/{modid}/lang`.

```csharp
private static readonly ModTexts Texts = new("mymod");

Texts.Tell(player, "welcome", player.PlayerName); // into the chat, in the language of the player
string text = Texts.For(player, "welcome", player.PlayerName);
string console = Texts.Local("started");          // in the language of the server
string answer = Texts.In(ModTexts.LanguageOf(args.Caller), "done"); // for commands that also work in the console
```

## Settings: `SettingsFile<T>`

Your settings as a file in `ModConfig`. A file with a mistake is never overwritten, the defaults count until it is repaired.

```csharp
public class MyConfig
{
    [SettingRange(1, 48)] // what a command accepts, the end can be missing
    public int Radius { get; set; } = 8;

    [NeedsRestart] // a reload tells the admin that this one needs a restart
    public bool Greet { get; set; } = true;
}

var settings = new SettingsFile<MyConfig>(api, Mod.Logger, "mymod.json");
int radius = settings.Current.Radius;
```

- `Current` stays the same object after a reload, only its values change. You can hand it on.
- `Save()` writes changes that were made in the game. It returns `false` if the file has a mistake.
- `Changed` runs after a reload or a command with the settings whose new values count now.
- `Reloaded` runs after every reload with the changed settings, and can add a line to the answer.
- Add a text `setting-{name}` for each value, with the section in front, as in `setting-Homes.MaxHomes`. It explains the setting to admins.
- The TRKS window shows more if you add it. All of it is optional: `name-{name}` is a short name above the explanation, `about-{name}` another explanation than in the chat, `unit-{name}` is the unit next to a number, `choice-{name}-{value}` is what admins read for one of the words, and `[SettingGroup("rules")]` puts a setting or a whole section on a page of its own with the title `group-rules`.
- The page of your mod starts with the text `about`, followed by the hints `tip-1` and `tip-1-text`, `tip-2` and `tip-2-text` and so on. With `tip-1-key`, the code of a hotkey, the window draws the key that the player has set for it in front of the text.
- After `ModCommands.UseSettings` admins change numbers, words and switches with `/op-trks {name} {setting} {value}`. Lists only change in the file.
- `[SettingRange(min, max)]`, `[SettingChoices("a", "b")]` and `[SettingPrivilege]` say which values that command accepts. Values in the file are not checked, so your code should still handle odd ones.

## Commands: `ModCommands`

One main command for your mod, and short names for its parts. If another mod already has a short name, only that one is missing and the long one still works.

```csharp
var commands = new ModCommands(api, Mod, Texts, main: "mymod", name: "mymod");

commands.Add("spawn", "myspawn")        // "/mymod spawn" and "/myspawn"
    .WithDescription(Texts.Local("help-myspawn"))
    .RequiresPrivilege(Privilege.chat)  // always set one
    .RequiresPlayer()
    .HandleWith(OnSpawn);

commands.UseSettings(settings);         // "/op-trks mymod Radius 12" and "/op-trks reload mymod"
```

- Take your mod id as the main command. Names with `trks-` belong to the TRKS mods.
- `/mymod` and `/help mymod` list all commands the player may use. For that they need these texts: `help-description`, and `help-{short name}` and `syntax-{short name}` for each command. `syntax-` holds the arguments, such as `{name}`, and can be empty.
- `AddAdmin(area, words)` adds `/op-trks {area}`, with the texts `help-op-{area}` and `syntax-op-{area}`. It returns `null` if the command is not available.
- `AddAdminHelp(area, name)` also lists one part of such a command in `/help {mod}`, with the texts `help-op-{area}-{name}` and `syntax-op-{area}-{name}`.
- Players read in the chat when an admin changes a setting this way, see [ChangeMessage](#messages-about-changes-changemessage). `UseSettings(settings, tellPlayers: false)` leaves that out.
- The last argument of `Add` can offer words for the completion with `Tab`, which needs TRKS Essentials.

## Test mode: `DebugCommand`

Lets admins try something on demand with `/op-trks debug {name}`. Only show samples, never change or save anything.

```csharp
DebugCommand.Add(api, Texts, "greeting", "debug-greeting", (player, language) =>
{
    // player is null in the server console, Receivers then returns all admins in the game.
    foreach (var receiver in DebugCommand.Receivers(api, player)) ShowSample(receiver);
    return (true, Texts.In(language, "debug-greeting-done"));
});
```

## Names in the chat: `ChatNames`

Adds a colour or something in brackets to the names of players in the chat, as in `Alva [Wolves]: Hello`. Core puts the line together, so several mods can do it at the same time. Players see it without any mod.

```csharp
ChatNames.AddNameColor(api, (player, group) => IsVip(player) ? "#ffc83d" : null);
ChatNames.AddTag(api, (player, group) => TeamOf(player) is { } team ? new ChatTag(team.Name, "#22c8ff") : null);
```

- `group` is the id of the chat group, so you can leave something out in the chat of a team.
- Both run for every message, so they should be fast.
- The game has colours for its team and supporters, and those stay. If two mods have a colour for the same player, the first one counts.
- `ChatNames.Sample` makes such a line for a test.

## Messages about changes: `ChangeMessage`

Tells the players in the chat what an admin changed. Settings from `UseSettings` do it by themselves, so you only need this for other things that admins change.

```csharp
ChangeMessage.Add(api, Mod.Info, "arena", language => Texts.In(language, "arena-moved"), admin);
```

Changes that follow each other within three seconds become one message. With the same key only the last one counts. The setting `ChangeMessage` of TRKS Core decides who sees it.

## Teleport: `SafeTeleport` and `SafePlaceFinder`

Brings players to a target, but never into lava, water, fire or walls. If the target is not safe, it takes the nearest safe place within the radius.

```csharp
var teleport = new SafeTeleport(api);
teleport.Start(player, target, radius: 8, result =>
{
    if (result == TeleportResult.NoSafePlace) Texts.Tell(player, "no-safe-place");
});
```

Right before a player is moved, the event bus of the game sends `SafeTeleport.TeleportingEvent` with the uid of the player. `SafePlaceFinder` only looks for the place.

## Players: `PlayerGroups` and `ClientMods`

```csharp
foreach (var group in PlayerGroups.Of(api, player)) { }
foreach (var member in PlayerGroups.MembersOf(api, groupId)) { } // also the ones that are offline

if (!ClientMods.Has(api, player, "mymod")) Texts.Tell(player, "needs-client-mod");
```

`ClientMods` knows TRKS Core and all mods that name it as a dependency. The answer is there as soon as the player has finished loading.

## Windows: `RowList`

A scrollable list for your own `GuiDialog` that stays fast with thousands of lines. Fill it with `SetRows`, read `Selected` or `AllSelected`, and set `ScrollOffset` from your scrollbar.

## Questions

The quickest way to reach us is our [Discord](https://discord.gg/jAdVBVCfq). If something is missing in the API, tell us there or open an [issue](https://github.com/TRKS-Collective/trks-core/issues).
