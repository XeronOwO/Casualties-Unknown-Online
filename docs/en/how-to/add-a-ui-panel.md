# Add a panel to the interface

[Documentation](../README.md) > [How-to](README.md) > Add a panel to the interface

---

**After this page** your mod has its own window inside the CUO interface, and you know what that
window may and may not touch. Read [Your first mod](../start/your-first-mod.md) first.

## What a mod window is

Use `context.Ui.Register` for a floating status window. For settings, use the experimental
`context.Ui.RegisterLayout` to add a section to **Mods** in the Online window.
Register either in `Bind`. CUO calls the draw callback while that surface is visible. Neither API needs Unity types.

- **No permission is needed.** A window cannot touch the network, the session or authoritative state
  by itself, so every network mode may use it.
- **The window is presentation only.** Shared state still travels through the mod network or a host
  command; the window projects what the mod already knows.
- **Floating windows** use `Label`, `Button` (true on the click frame),
  `TextField` (returns the edited text) and `Separator`.

## Add native settings

In `Bind`, declare the state outside the draw callback. This example keeps it until the mod unloads.

```csharp
var enabled = true;
var label = "Team";
var mode = 0;
var opacity = 0.8f;
var modes = new[] { "Compact", "Detailed" };
context.Ui.RegisterLayout("markers", "Map markers", page =>
{
    page.Toggle("show", "Show markers", enabled, value => enabled = value);
    page.Dropdown("style", "Style", modes, mode, index => mode = index);
    page.Slider("opacity", "Opacity", opacity, 0f, 1f, value => opacity = value);
    page.Row(row =>
    {
        row.TextField("label", "Label", label, text => label = text, 24);
        row.Button("reset", "Reset label", () => label = "Team");
    });
});
```

`Row` groups controls on one wrapping line; do not nest rows. Other controls start on their own line.
A standalone slider has a numeric field. Dragging updates the value directly; a typed number is checked
on Enter or focus loss. Use a finite increasing range, an initial value inside it and a decimal point.
Dropdowns need nonblank choices and a valid zero-based index. Text fields take one line and a positive limit.
Use stable, unique control ids within a section. Do not retain `page` or `row` after drawing.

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
- `context.Ui.Unregister("status")` removes the window; `context.Ui.Unregister("markers")` removes the section.
- A failed draw is logged and displays an inline error. A malformed section publishes no actions. Other mods keep working.

## Check that it worked

Open **Online → Mods**. Change the marker style, type `0.5`, then switch tabs and return. Both settings
should survive. The tab disappears after the last section is removed. Close the Online window to see
the floating status window again. Press its button and check the message handler's log.

## Traps

- **Do not initialise state inside the draw callback.** It runs again next frame. A field or a variable
  captured from `Bind` lasts across draws; persistence between launches is up to the mod.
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
