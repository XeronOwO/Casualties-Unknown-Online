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

The ZIPs use the plugin-folder form. The base and complete packages list their bundled mods
in `CUO-install.txt` (English) and `CUO-install.zh-CN.txt` (Simplified Chinese).

## Install

1. Close the game and back up existing mods and settings. On a clean Windows x64 install,
   extract **Base-Full** or **Complete** beside `CasualtiesUnknown.exe`. Check that `BepInEx`, `winhttp.dll`,
   `doorstop_config.ini` and `steam_appid.txt` are next to the executable.
   Use **Base-Plugins** instead if you already have BepInEx 5.4.23.4 x64 and
   `steam_appid.txt` containing `4576490`.
2. **Complete** includes both add-ons. With a base package, extract any matching add-ons
   you want into the same directory. **Addon-Pinyin** provides local
   [pinyin search](../reference/glossary.md) for Chinese names. **Addon-CasualtiesCraft**
   adds gameplay content and must be installed and enabled at the same version by everyone
   in a world that uses it.
3. Start Steam and the game. Newly installed mods start enabled. To change which ones load,
   open **Settings → Mods**, then restart the game. Open CUO at the main menu.

To update, close the game and extract each package you use over its previous files.
Keep your settings and other add-ons. Everyone needs the same CUO build and matching synchronized mods.

## Host a session

Before starting a run, the host can adjust **Extra challenges** in the game's custom settings.
Check a box to make the run harder or leave it unchecked to use the current game's rule. Hover
over a name to see what changes. **Desolate** checks all seven; every other preset, including
Unchipped and Endless, leaves them off. Pick a preset before making individual changes, since
selecting a preset resets the boxes. Continuing a run or joining it later uses that world's choices.

The host starts the game and plays as usual — the world already open becomes the shared world. Open
the CUO online panel, create a Steam lobby and start the session. Friends see and join you through
that lobby, so keep it open while you play.

In **Rules → Player interactions**, the host can turn on **Player vs. player damage**. It starts off.
Use your usual attacks. Melee strikes, tool pulses and gunshots land according to what
the attacker sees at that instant. A swing takes longer to recover from on a hit than on
a miss. Changing hands or a slow connection cannot shorten that recovery. You may feel
a hit after moving clear on your own screen. The **CasualtiesCraft** electric machete
works the same way. Arrows take time to fly, so you can still dodge them on your screen.
Arrow self-injury has its own switch, also off by default. Explosions remain dangerous.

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
