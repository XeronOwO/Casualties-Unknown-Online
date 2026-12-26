# Character selection and the solo unlock store (1.1.0)

This page records the game's own character-picker rules and the boundary CUO puts around them in a multiplayer session.
It is the design page for the picker; the run-start gate and the character wire are separate mechanisms.

## What the player does

In solo play the player opens the pre-run screen and sees three character portraits. The two later characters are
dimmed and cannot be clicked until the player has won a run as the character before them. In a multiplayer session the
player expects the same picker to offer all three characters, because the session is not the single-player progression;
a friend who has not finished the game must still be able to pick the character they want. After the session, the solo
locks must be exactly where they were.

## What the game runs

The native references below use Steam build `27388784`.

- `PreRunScript.Awake` resets the choice to 0. The first portrait needs no key. The next two read
  `wonchar0` and `wonchar1` from `PlayerPrefs` and disable the button when the key is zero (`PreRunScript.cs:56-61`).
- The same keys determine the unlock tooltip at startup and gray tint each frame. The selected portrait gets
  the white highlight (`PreRunScript.cs:218-226,298-319`).
- `SelectCharacter` relies on the button for unlocks. It ignores a portrait click once `startedLoading` is set,
  including in the frame that starts Continue (`PreRunScript.cs:324-333`).
- `PlayerCamera.Awake` stores `characterSelected` as `lastchar` and passes it to `SpawnCharacter`
  (`PlayerCamera.cs:851-852`). `CharacterIndex` maps 0 to Experiment, 1 to Milky and 2 to Dune.
- `WorldGeneration.SetGameWon` writes `wonchar<charType>` and unlocks the character achievement
  (`WorldGeneration.cs:1365-1369`).

## CUO's rule

- **A session views every character as selectable.** While the client is in a session, the pre-run screen treats all
  three portraits as unlocked: no store write, no store-derived gate, but the same native picker and the same native
  selection path. Outside a session the store's own rule is untouched.
- **A session win must not write the character unlock.** The character-unlock write and its achievement are skipped
  while a session is active; the session's ending is not the single-player progression.
- **The boundary is the character unlock, not every preference.** `lastchar` is a selection preference, and the ending
  flags (`didbiopod`, `didescape`, `didmerc`) are run/ending progression; this rule does not claim them. The store keys
  this page protects are `wonchar0` and `wonchar1`.
- **Restore the character before spawn.** `RunSaveCoordinator` uses the host's own record on Continue and
  the guest's queued record when following `WorldJoin`. `CharacterDataMsg.Character` stores the index plus one.
  A missing or unknown value preserves the current pick. The later body restore applies stats and equipment
  after the prefab has already been chosen. A peer's display snapshot never changes the local choice.

## What the player sees

- In a session, all three portraits are bright and clickable, including the ones that are locked in solo play.
- The chosen character spawns as itself, and the other client renders that character.
- After the session, the same portraits are locked again if the player has not won those characters in solo play.
- A session win does not unlock anything in the solo picker.

## New invitations and Continue

For guests, Play and the first invitation for a run open the native
portraits immediately. Prepare them under the closed menu, hide both
settings panels and ignore the opening press on the new page. Back
returns to the title. Repeated invitations for that run leave the menu
closed until the guest presses Play again. A different run can prompt
again. Leaving the session restores the native menu and its controls.
The host still chooses a preset before picking a character.

A guest chooses once for a new run. If an invite arrives while the previous
world is still closing, a retry for that same run keeps the picker available.
After the native menu starts loading, more invites for that run cannot open
another choice. Returning to the menu and selecting Continue restores the
saved character and inventory without asking that player to choose again.
A player with no saved character still uses the native picker.

The client tracks the run named by the host before accepting or declining
an invitation. It clears this history on leaving the room. A room-wide flag
would confuse a repeated invitation during loading with the next new game.
The three-player recovery check must return each player's own marked item,
including the guest who received invitations while the first world loaded.

## Acceptance rows

1. A client with no unlock in a session sees all three portraits interactive and can select any; the spawned body is the
   chosen character.
2. The other client's copy renders the chosen character.
3. The `wonchar0`/`wonchar1` values before and after a session win are identical.
4. Outside a session, a character without the unlock remains unselectable.
5. Change both picks at the menu, click Continue and try a different portrait in the same frame. Each player
   recovers their saved character on both screens. Native save files stay untouched.
6. On a guest, open Play, return to the title, receive an invitation, go back and reopen Play.
   Check the first frames at each entry, then choose and confirm on two successive runs.

## Acceptance evidence (2026-11-15)

- Focused `character-choice` PASS on `0.1.0+4d37f810e`: session picker
  `buttons=true,true,true`, `tooltips=false,false,false`; host body `charType=2`, member body
  `charType=1`; host `remoteCharTypes=1`, member `remoteCharTypes=2`; host `wonchar0=1,
  wonchar1=0` before and after `ending=Merc`; after leaving the session the picker reads
  `buttons=true,true,false`, `tooltips=false,false,true`.
- Final full suite on `0.1.0+4d37f810e`: 34 passed, 0 failed, wall 477.7 s; the `character-choice`
  row took 64.4 s with host 21 warnings/0 errors and member 34 warnings/0 errors.

## Gaps

- The native portrait color targets are noted in the source but not reproduced here; the view must use the game's own
  targets rather than invent a palette.
- The exact ending call sites for Biopod and Merc are not listed here; the one character-unlock write is `SetGameWon`.
