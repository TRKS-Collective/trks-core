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
- Long lists with thousands of lines are a `RowList`, added with `page.Add(new RowList(capi, page.At(x, y, w, h), OnSelected), isInteractive: true)`.
- One `Primary` button per window is enough, so players see at once what to do.

## The shared window

Our mods do not need a key for each window. A button in the shared TRKS window is enough, added in `StartClientSide`:

```csharp
TrksWindow.AddButton(api, Mod.Info.ModID, () => Texts.Local("notes-title"), () => Texts.Local("notes-about"), () => notes.TryOpen());
```

Settings appear there by themselves after `ModCommands.UseSettings`. The heading of a section is its name in the file, or the text `section-{name}` if the mod has one.

## The look

All colours, fonts and paintings are in `UiLook`. Never use a colour of your own for something that exists there, then one change reaches all mods.
