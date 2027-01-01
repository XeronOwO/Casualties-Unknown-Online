# Add a panel to the interface

[Documentation](../README.md) > [How-to](README.md) > Add a panel to the interface

---

**After this page** your mod has its own window inside the CUO interface, and you know what that
window may and may not touch. Read [Your first mod](../start/your-first-mod.md) first.

## What a mod window is

Use `context.Configuration` for saved preferences and host rules.
Use `context.Ui.RegisterLayout` for temporary controls on **Online → Mods**,
or `context.Ui.Register` for a floating window. Register these in `Bind`.
CUO supplies a fresh layout while the control is visible.

- **No permission is needed.** A window cannot touch the network, the session or authoritative state
  by itself, so every network mode may use it.
- **The window is presentation only.** Shared state still travels through the mod network or a host
  command; the window projects what the mod already knows.
- **Floating windows** use `Label`, `Button` (true on the click frame),
  `TextField` (returns the edited text) and `Separator`.

## Add persistent settings

This example uses a synchronized mod with `CasualtiesUnknownOnline.Abstractions`
in scope. Place the registrations in `Bind` and keep the handles your mod uses.
If the mod is local only, omit the final rule.

```csharp
var settings = context.Configuration;
var visible = settings.Toggle("Show", true, () => "Show markers");
var style = settings.Dropdown("Style", "compact", new[] { "compact", "full" },
    key => key == "compact" ? "Compact" : "Detailed", () => "Marker style");
var opacity = settings.Slider("Opacity", 0.8f, 0f, 1f, () => "Opacity");
var label = settings.Text("Caption", "Team", 24, () => "Caption");
var size = settings.Custom("Size", 1, n => n >= 1 && n <= 3,
    (page, entry) => page.Row(row =>
    {
        row.Button("smaller", "-", () => entry.TrySet(entry.Value - 1));
        row.Label(entry.Value.ToString());
        row.Button("larger", "+", () => entry.TrySet(entry.Value + 1));
    }), () => "Marker size");
var shared = settings.Toggle("TeamMarkers", true, () => "Allow team markers",
    () => "Allow everyone in this session to place team markers.",
    scope: ModSettingScope.Rule);
```

Read `shared.Value` when accepting a marker and `visible.Value` when drawing
it locally. The custom editor uses the same validation and persistence as the
built-in controls. At either size limit the next step beyond the limit is
rejected. Keep ids unique within the editor. A `Row` wraps when needed and
cannot contain another row. Never retain the layout after the callback.
See [mod configuration](../reference/mod-api-services.md#mod-configuration)
for storage, language changes and guest behavior.

## Give a task its own Online tab

For a self-contained task such as choosing an outfit, call
`context.Ui.RegisterOnlineTab("outfit", "example.outfit", draw)` during binding.
Register the title key in the mod’s language catalogues first. The tab uses
`IModUiLayout`, including `Preview(rgba, edge)` for a square RGBA32 image from
1 to 256 pixels per side, with the bottom row first. Reuse the array between
draws and replace it when pixels change. Avoid loading files in the draw callback.

For visual choices, put several `PreviewButton(id, text, rgba, edge, selected,
clicked, requestPreview)` controls in a row. The same pixel format and size
limits apply. With a null buffer a visible button calls `requestPreview`.
Queue the load once, even if the button leaves the screen and returns. Supply
the image on a later draw. Only a press calls `clicked`. To preserve position
when returning from a detail view, call `ScrollPage("gallery")` or
`ScrollPage("detail")` once before drawing any rows. Use a stable key per view.
Switching tabs clears those positions.

`ToggleOnlineTab("outfit")` opens the tab or closes it if already active. Bind
a shortcut only if it helps the task. The window, section and tab names share a
namespace within one mod. Check the registration result, and call
`Unregister("outfit")` when the mod stops. A tab needs no duplicate section.

## Register a floating window

```csharp
context.Ui.Register("status", "My Mod Status", window =>
{
	window.Label($"session active: {context.Session.SessionActive}");

	if (window.Button("ping"))
	{
		context.Network.Broadcast(ModValue.Text("ping"));
	}

	_text = window.TextField(_text);
});
```

The callback runs every frame, so it must be cheap and must not allocate more than it needs to. The
mod owns any value it wants to keep between frames — the example stores the text field's value in a
field of its own.

## Rules and failure isolation

- Empty ids or titles, `null` callbacks and duplicate ids within a mod are refused. Both kinds share one registry.
- `context.Ui.Unregister("status")` removes the floating window. Registered settings stay available until the mod unloads.
- A failed draw is logged and displays an inline error. A malformed section publishes no actions. Other mods keep working.

## Check that it worked

Open **Settings → Mods** from the main menu or the pause menu. Search for
your mod by name or ID, then select the right arrow. The arrow appears
when the mod has registered a local setting. Pick a style, type `0.5` for opacity and step the
size to 3. Try another increment. Restart and check all three values. As
host, open **Online → Rules** and turn off team markers. Join from another client and check that it sees
the rule but keeps its own style. Close the panel to try the status window.

## Traps

- Register settings once. Drawing a control should never reset its value.
- **Do not do the work in the window.** A window that sends messages on every frame will hit the
  send rate limit; send on a click or a state change.

## Related reading

- [Send a message to the other players](send-a-network-message.md) — the call the button makes
- [Declare permissions and host commands](declare-permissions-and-commands.md) — the other surface a
  window may drive
- [Your first mod](../start/your-first-mod.md) — where `Bind` and the context come from
- [Permissions and what they protect](../internals/permissions-and-security.md) — why a local window needs no flag

---

[Documentation](../README.md) > [How-to](README.md) > Add a panel to the interface
