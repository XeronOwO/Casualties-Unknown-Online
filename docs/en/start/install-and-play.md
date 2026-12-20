# Install and play

[Documentation](../README.md) > [Start](README.md) > Install and play

---

**After this page** CUO is installed, you have hosted or joined a session, and you know what the
three most common failures mean. A mod author needs the same steps to run a build of their own.

## What gets installed, and where

CUO is a BepInEx plugin. It does not replace the game's executable or its data files:

| What | Where |
|---|---|
| the mod itself | `BepInEx/plugins/CasualtiesUnknownOnline/` |
| its settings | `BepInEx/config/` |
| its worlds | CUO's own save folder |
| the game's own save file | never written by CUO |

CUO comes in two forms and they are installed the same way:

- **The plugin folder** contains the plugin, its dependencies and bundled extensions. Keep each CUO DLL
  with its matching PDB so [exception logs](../reference/logs.md) can show source lines.
- **The [single-file package](../reference/glossary.md)** embeds managed dependencies and debug symbols
  inside `CasualtiesUnknownOnline.dll`. Keep the native `steam_api64.dll` beside it for Steam to load from disk.

The ZIP uses the plugin-folder form. It includes `CUO-install.txt` in English and
`CUO-install.zh-CN.txt` in Simplified Chinese; both list that ZIP's optional extensions and the
files to move out of `BepInEx/plugins/` to disable each one.

## Install

1. On a clean Windows x64 game install, pick **Full-Standard** or **Full-Pinyin**. Pinyin adds
   [pinyin search](../reference/glossary.md) for Chinese names on your client only.
2. Close the game. Extract the contents of one ZIP next to `CasualtiesUnknown.exe`. You should see
   `BepInEx`, `winhttp.dll`, `doorstop_config.ini` and `steam_appid.txt` there, not another ZIP folder.
3. Start Steam and the game. Open CUO at the main menu.

Already using mods? Back them up first. **Plugins** omits the loader and app ID. Use it only with
BepInEx 5.4.23.4 x64 and `steam_appid.txt` containing `4576490` already in place. When updating,
move the old `CasualtiesUnknownOnline` folder out of `BepInEx/plugins/` before extracting.
Do not stack packages. Everyone needs the same CUO build and matching synchronized mods.

## Host a session

Before starting a run, the host can adjust **Extra challenges** in the game's custom settings.
Check a box to make the run harder or leave it unchecked to use the current game's rule. Hover
over a name to see what changes. **Desolate** checks all seven; every other preset, including
Unchipped and Endless, leaves them off. Pick a preset before making individual changes, since
selecting a preset resets the boxes. Continuing a run or joining it later uses that world's choices.

The host starts the game and plays as usual — the world already open becomes the shared world. Open
the CUO online panel, create a Steam lobby and start the session. Friends see and join you through
that lobby, so keep it open while you play.

## Join a session

A guest opens CUO from the main menu, enters the host's Steam lobby ID and joins.

For direct IP, both players select IP in CUO. The host listens on a port; the guest enters the host's address and that port.

## When it does not work

- **A join is refused, or a guest drops back to the menu right after connecting.** The two sides
  disagree about the [protocol version](../reference/glossary.md), which happens when the builds
  differ. Everyone should run the same build.
- **The lobby shows nothing.** Check that Steam is running and that the game was started through
  Steam.
- **Something misbehaves after a game update.** The [adapter](../reference/glossary.md) could not
  find what it depends on and disables that part instead of crashing; the logs name what it skipped.
- **Where the logs are:** `BepInEx/LogOutput.log` for load-time problems, and
  `BepInEx/logs/latest.log` for what the session did ([Logs](../reference/logs.md)).

## Related reading

- [What CUO is](what-is-cuo.md) — what a session is and who decides what
- [Set up a development checkout](set-up-dev-environment.md) — build CUO yourself
- [Glossary](../reference/glossary.md) — host, guest, lobby, protocol version

---

[Documentation](../README.md) > [Start](README.md) > Install and play
