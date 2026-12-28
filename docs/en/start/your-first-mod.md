# Your first mod

[Documentation](../README.md) > [Start](README.md) > Your first mod

---

**After this page** you can follow a CUO [mod](../reference/glossary.md) from discovery to its first console command.

**Beginner.** Open `src/CasualtiesUnknownOnline.ModExample/` in your [development checkout](set-up-dev-environment.md).

## Try a mod without starting the game

From the repository root, choose a new directory. The starter targets .NET Standard 2.1 and references
only a local copy of the public CUO API. The tool runs on .NET 10. Use trusted DLLs for `check`, `custody`
and `pack`. Each runs the mod's own code, including its first update.

```powershell
$tool = 'tools/CasualtiesUnknownOnline.ModTool'
$dir = Join-Path $env:TEMP 'MyFirstMod'
dotnet run --project $tool -- new $dir org.example.custody
dotnet build $dir
$dll = Join-Path $dir 'bin/Debug/netstandard2.1/org.example.custody.dll'
dotnet run --project $tool --no-build -- check $dll
dotnet run --project $tool --no-build -- custody $dll org.example.custody
dotnet run --project $tool --no-build -- api (Join-Path $dir 'api.md')
```

`check` reports assembly hashes, loaded manifests, registered content, its fingerprint and diagnostics
as JSON. Append the DLLs of required CUO mods as arguments. A rejected declaration or dependency
produces a nonzero exit code.

`custody` tests the `holder` host command in the generated `StarterMod.cs`. Look for `"ok": true`,
`"custody": "org.example.custody"` and an empty `diagnostics` array. The tool checks the replies
internally. It expects the command to refuse an out-of-session request. In a session it checks the
item inside a bag as the host carries it (`1001`), transfers it to a teammate (`2001`) and the
teammate drops it (`0`). An unknown item must return `unknown`.

`api` writes the public types, members and stability levels to a new `api.md`. Choose an unused
filename when running it again. Native bindings and peer traffic still need a game session.

Set `$game` to a BepInEx game install to include the plugin shell. Choose a new ZIP path.

```powershell
dotnet build $dir "-p:GameDir=$game"
$plugin = Join-Path $dir 'bin/Plugin/Debug/netstandard2.1/org.example.custody.dll'
dotnet run --project $tool --no-build -- pack $plugin (Join-Path $dir 'mod.zip') --plugins (Join-Path $game 'BepInEx/plugins')
```

The optional plugin scan reads metadata only. It checks filenames, assembly names, plugin GUIDs,
CUO IDs and content namespaces. The ZIP contains just the supplied plugin under `BepInEx/plugins`.
The tool leaves the installation alone. Supply any required mods separately.

## Two roles in one assembly

The rest of this guide uses the repository's
[ModExample](../../../src/CasualtiesUnknownOnline.ModExample/ExampleMod.cs). It provides the
`/exampledress` and `/examplehost` commands. The generated starter demonstrates `holder`.

**The shell** in `Plugin.cs` lets BepInEx load the assembly. It derives from `BaseUnityPlugin`, carries
`[BepInPlugin(...)]`, and stays **empty**:

```csharp
[BepInPlugin("CasualtiesUnknownOnline.ModExample", "CUO Mod Example", "0.1.0")]
public sealed class Plugin : BaseUnityPlugin
{
}
```

BepInEx creates the shell. CUO creates a separate instance of each selected mod class in its first update, after every plugin's `Awake`. Combining both roles in one class would give you two instances with independent state.

**The mod class** implements `ICuoMod` and carries `[CuoMod(...)]`. The same assembly also contains a second, independently registered mod in `ExampleMachineMod.cs`.

## The declaration

```csharp
[CuoMod("cuo.example", "CUO Example", "0.1.0", NetworkMode = NetworkMode.Synchronized,
	Icon = "cuo.example.png", Url = "https://github.com/XeronOwO/Casualties-Unknown-Online/tree/master/src/CasualtiesUnknownOnline.ModExample",
	Description = "Try custom items, status effects and multiplayer commands.",
	Permissions = ModPermission.SendNetworkMessage | ModPermission.RegisterCommand | ModPermission.ExecuteHostAction
		| ModPermission.RegisterContent | ModPermission.AuthorEffects | ModPermission.RegisterLocalCommand)]
public sealed class ExampleMod : ICuoMod
```

The game lists each installed CUO mod under **Settings → Mods**, even when the
mod has no local settings. Supply a short `Description`. Point `Icon` at the
manifest resource name of a PNG embedded in this assembly. In an SDK-style
project, use `<EmbeddedResource Include="Icons\cuo.example.png" LogicalName="cuo.example.png" />`.
A missing or invalid image uses the generic icon. Keep each dimension at
or below 512 pixels and the file at or below 1 MiB. The list uses nearest
neighbour sampling. The included icons use a 24 × 24 grid.

Use a declaration such as `[CuoModText("zh", "星图", "查看附近的星体。")]`
on the mod class to give the listing a translated name and description.
Use one attribute per language. This works when a player has disabled the mod.
Without a matching attribute CUO checks the running mod's `<id>.catalog.name`
and `<id>.catalog.description` keys and falls back to the manifest. Players can
search by id, original name or the name in the current language.

On first installation CUO enables the entry. Players can change the switch
and restart the game to apply it. Keep the id stable across releases so a
player's choice survives an update. Disabled entries have no live editor.

An optional absolute HTTP or HTTPS `Url` adds a link beside the entry.
Players can open that page in their default browser. Except for HTTPS links
to GitHub and Nexus Mods on their standard ports (including the www hosts),
CUO shows the full address first. The player can cancel, copy the address,
open it once or trust that host and port and open it. No page is fetched to
build the list. These fields stay on the local machine.

- the **id** (`cuo.example`) is what other mods depend on and what the host sees;
- **`NetworkMode.Synchronized`** means both sides must run the same version: a member that does not
  have the mod is refused at the join [handshake](../reference/glossary.md) instead of failing later;
- **`Permissions`** declares what the mod may do. `RegisterLocalCommand` allows slash commands. `RegisterCommand` allows code to register host commands. Neither grants the other.

## What the framework hands you

CUO calls `Bind(IModContext context)` once. These lines from `ExampleMod.Bind` register a programmatic command, load translations and register the slash commands:

```csharp
context.Commands.Register(new ModCommand("echo", c => $"echo:{string.Join(" ", c.Arguments)}"));
SampleCatalogues.Register(context);
ExampleConsoleCommands.Register(context);
```

| Piece | What it is for |
|---|---|
| `context.Logger` | your lines land in the same logs as CUO's |
| `context.Content` | register content the framework then treats as part of the world |
| `context.Network` and `context.Packets` | send and receive mod messages and declared packets |
| `context.Commands` | host commands called from code with `TryExecute`, such as `echo` and `whoami` |
| `context.ConsoleCommands` | slash commands such as `/exampledress` (local) and `/examplehost` (host-relayed) |
| `context.Localisation` | register catalogues and format text in the player's language |
| `context.Ui` | the sample shows the current room under **Online → Mods** |
| `context.Session` | read inside each callback to capture the current room |
| events | `PlayerJoined`, `PlayerLeft`, `SessionEnded` |

## The lifecycle

```
discovery frame:  Bind → Initialize → Start → Update
every frame:      Update
leaving:          Stop → Dispose
```

`Bind` runs in CUO's first update, so it also sees plugins loaded after CUO. `Update` runs once per frame. See [The life of a mod](../internals/mod-loading-lifecycle.md).

## Watch it work

1. Use the [development deployment](set-up-dev-environment.md) to install ModExample on both clients. The release package omits this example.
2. Start the game: the log carries `[Example] bound (session active: …, host: …)`.
3. In the CUO console, enter `/exampledress red` followed by a space. Choose `small` or `large` with Tab and submit. The reply should contain the colour and size.
4. With the sample on both sides, run `/examplehost hello` as a guest. Check that the host logs the request and the guest sees their own ID and `hello` in the reply.

## Traps

- **Never touch CUO or the game from the shell.** Its `Awake` may run before or after CUO's, and the
  mod class is the only object that holds state.
- **Keep CUO logic on the public API.** The starter copies `CasualtiesUnknownOnline.Abstractions.dll`
  into `lib`. Setting `GameDir` also compiles the shell against the installed `BepInEx.dll`,
  `UnityEngine.dll` and `UnityEngine.CoreModule.dll`. Leave these dependencies out of the ZIP.
- **Declare before you use.** A permission missing from the attribute is refused when you use it.

## Related reading

- [Set up a development checkout](set-up-dev-environment.md) — build and deploy what you just read
- [Install and play](install-and-play.md) — run it as a player
- [Glossary](../reference/glossary.md) — mod, patch, adapter, handshake
- [Write a console command](../how-to/write-console-commands.md)
- [Declare permissions and host commands](../how-to/declare-permissions-and-commands.md)

---

[Documentation](../README.md) > [Start](README.md) > Your first mod
