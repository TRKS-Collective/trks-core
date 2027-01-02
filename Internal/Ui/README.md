# Windows for the TRKS mods

Every window of our mods is built from the parts in this folder, so all of them look and work the same. This is for our own mods only and can change, other mods use `TrksCore.Api`.

## A window

```csharp
public class SampleWindow(ICoreClientAPI capi) : UiWindow(capi)
{
    private bool isOn;

    protected override string WindowId => "trksmymod-sample"; // the game remembers the place of the window under it
    protected override string Title => Texts.Local("sample-title");
    protected override (double Width, double Height) ContentSize => (400, 200);

    protected override void Build(UiPage page)
    {
        double y = page.Heading(0, 0, page.Width, Texts.Local("sample-heading"));
        y += page.Text(0, y, page.Width, Texts.Local("sample-text")) + 10; // Text returns its height
        page.Switch(0, y, isOn, value => isOn = value);
        page.Button(page.Width - 140, page.Height - 32, 140, Texts.Local("sample-done"), () => TryClose(), UiButtonKind.Primary);
    }
}
```

- Open it with `TryOpen()`. Call `Rebuild()` when it needs other parts, and `Rebuild(toTop: true)` when it shows something else.
- If only a value changed, give the part a key and change it with `Page.Get<UiSwitch>(key)`. That does not interrupt a player who is typing.
- `Scroll` makes a part that scrolls. Everything inside is built the same way.
- Long lists with thousands of lines are a `RowList`, added with `page.Add(new RowList(capi, page.At(x, y, w, h), OnSelected), "list", isInteractive: true)` and a `page.Scrollbar` beside it. Set its heights in `OnBuilt`.
- `OnBuilt` runs when all parts are ready. `Focus(key)` puts the cursor into a field there.
- `ScrollText` is a field for a longer text, `ShowMessage` shows a short answer in green or red.
- `PlaceOf` decides where the window appears, if it should not be in the middle.
- One `Primary` button per window is enough, so players see at once what to do.

## The shared window

Our mods do not need a key for each window. A button in the shared TRKS window is enough, added in `StartClientSide`:

```csharp
TrksWindow.AddButton(api, Mod.Info.ModID, () => Texts.Local("notes-title"), () => Texts.Local("notes-about"), () => notes.TryOpen());
```

A function as last argument hides the button while it returns false, for example if the server has switched that part off.

`TrksWindow.AddSwitch` works the same way for something that every player sets for themselves, such as the sound of pings. The mod saves it in the settings of the game.

Settings appear there by themselves after `ModCommands.UseSettings`. The heading of a section is its name in the file, or the text `section-{name}` if the mod has one.

## A page that explains itself

- `Row` shows a short name with its value, and the explanation in the field at the bottom while the mouse is over it. `Divider` is the thin line between two rows.
- `Keys` draws the key of a hotkey as the cap of a key, so players see what to press.
- `UiSwatch` is a colour to look at or to choose.
- Structure of all our windows: tabs by topic, short names, one sentence of explanation below.

## A display at the edge of the screen

`UiHud` is a small display with names and bars, such as the health of somebody. It brings moving with the mouse, size, background and a compact form, and the game saves what the player chose. `UiHudDialog` is the window for these settings.

```csharp
public class SampleHud(ICoreClientAPI capi) : UiHud(capi, "trksmymod-hud")
{
    protected override int DefaultTop => 90;
    protected override string Hint => Texts.Local("hud-drag"); // under the mouse pointer: how to move it, where the settings are
    protected override List<UiHudLine> Lines => animals.Select(animal => new UiHudLine(animal.Name, animal.Health + " %", animal.Health / 100.0)).ToList();
    protected override List<UiHudLine> SampleLines => [new("Alva", "80 %", 0.8)]; // while adjusting, if there is nothing to show
}

hud.Refresh(); // after something changed
new UiHudDialog(capi, hud, "trksmymod-hudlook", () => Texts.Local("hud-title")).TryOpen();
```

A line without a share is only text, for example a title.

## A wheel for quick orders

`UiWheel` is a round menu in the middle of the screen. Each part has an icon from `UiIcon`, a short name and one sentence that stands in the middle while the mouse is on it. The middle says for whom it is, and a click there or the mouse wheel calls `OnNext`.

```csharp
public class SampleWheel(ICoreClientAPI capi) : UiWheel(capi)
{
    protected override string WheelId => "trksmymod-wheel";
    protected override UiWheelMiddle MiddleText => new(animal.Name, state, animal.Health / 100.0, animal.Health + " %", Texts.Local("wheel-change"));
    protected override IReadOnlyList<UiWheelPart> Parts =>
    [
        new(UiIconKind.Paws, Texts.Local("follow"), Texts.Local("follow-about"), () => Send(Order.Follow)),
        new(UiIconKind.Pick, Texts.Local("work"), Texts.Local("work-about"), ShowWork, ClosesWheel: false)
    ];
}
```

`ShowWork` changes what `Parts` returns and calls `Rebuild()`. Six to eleven parts fit well.

## The look

All colours, fonts and paintings are in `UiLook`. Never use a colour of your own for something that exists there, then one change reaches all mods.
