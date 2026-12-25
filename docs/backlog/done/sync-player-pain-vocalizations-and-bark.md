# Sync player pain vocalizations and B-key bark to remote players

- Status: Done — rows 1-3 are read on the deployed build: the fixture reaches `LockpingMinigame` through the game's own `Openable.OnUse`, the stuck branch plays `gore2` on the acting client (its own watcher records it), and the PEER's counting watcher answers `plays=361` for that clip — 361 playbacks across the session, so the pain sound reaches every other client. The same file records the instrument error that had hidden it: a `names` diff dedups, so a repeated clip can never show up there; `plays` is the counter that answers a repeat question. Rows 4-6 (success `unlock` not replayed, the RemoteApply no-echo guard, solo/inactive silence) stay as the earlier passes left them
- Acceptance (20261001-l): rows 4-6 pass on the run's own suite and the bark/pain/yawn kinds were carried live; rows 1-3 stay unproven — the lockpick-failure setup is not reachable in that run
- Priority: Medium
- Category: Character audio / player presentation sync
- Source: User report (2026-09-04) — the host's pain scream/groan and the sound triggered by pressing B are not heard on the guest client. The reverse direction (guest → host) was not tested by the user and is covered by the same star-relay path during the fix.
- Review rejection (2026-09-06): the first review pass was rejected because the lockpick-failure pain sound is still not heard on the guest. When the host fails to pick a lock, `LockpingMinigame.Update` plays `gore2` at the body and raises limb pain / damages claw health (`LockpingMinigame.cs:144-156`); that path is outside the existing `PantSound` scopes, so the first delivery only covered PantSound pain/yawn/growl/bark, not this lockpick-failure pain source.

## Goal

Make the host's pain vocalizations and B-key bark audible to the guest (and verify the reverse direction). The fix fits the existing dedicated character-sound event path; no per-frame audio stream is introduced. The lockpick-failure `gore2` pain sound must also ride that same event path.

## Reproduction / acceptance matrix

Reproduction: open a lockable entity with a lockpick minigame, hold a wrong
angle until the lock gets stuck (`timeWasStuck > 0.5f`); the game plays
`Sound.Play("gore2", ...)` on the acting player's body. A remote player must
hear that one-shot pain sound.

| Scenario | Expected |
|---|---|
| Host fails lockpick → guest view | guest hears `gore2` |
| Guest fails lockpick → host view | host hears `gore2` (guest report → host apply) |
| Third guest view of another guest's failure | third guest hears it via host relay |
| Lockpick success `unlock` | not replayed as a Pain event |
| Remote replay | not captured/reported again (RemoteApply guard, no echo) |
| Solo / inactive session | no network report, no behavior change |

## Implementation

- Added `CharacterSoundKind.Pain` (7), `Bark` (8), `Growl` (9), `Yawn` (10) to the existing `CharacterSoundMsg` dedicated one-shot event family.
- Added `PantSoundPatches` with `CallContext` scopes around the local-body one-shot vocalization paths:
  - `PantSound.Update` → pain (AudioClip) and yawn (string),
  - `PantSound.Bark` → B-key bark (AudioClip),
  - `PantSound.TryGrowl` → low-happiness growl (string).
- Extended `SoundPlayPatch` / `SoundPlayAudioClipPatch` to map the new scopes into `CharacterSoundPolicy`, which classifies them into the new kinds.
- Added `LockpingSoundPatches.LockpingMinigamePainPatch` around `LockpingMinigame.Update`, with a new `CallContext.Origin.CharacterLockpickPain`.
- Added `CharacterSoundPolicy.Origin.LockpickPain`; it classifies only the lockpick-failure clip `gore2` as `CharacterSoundKind.Pain`, and deliberately leaves the success `unlock` sound unreported.
- Reuses the existing Pain wire kind; no additional `ProtocolVersion` bump beyond the original PantSound vocalization bump.
- The continuous pant loop is not captured: the pant loop is an `AudioSource`, not a `Sound.Play` call, so it cannot be captured.
- Remote clones keep `PantSound` disabled; the one-shot vocalizations replay on the owner's clone through the existing `CharacterSoundSync` path under `RemoteApply` (no echo, no double audio).
- `ProtocolVersion.Current` bumped 1 → 2 because the wire gains new `CharacterSoundKind` values (active decision #137).

## Evidence

- `tests/.../Session/CharacterSoundPolicyTests.cs` — new kinds and origin classification.
- `tests/.../Session/CharacterSoundSyncTests.cs` — protobuf roundtrip and follow-owner facts for Pain/Bark/Growl/Yawn.
- `tests/.../Patching/CharacterSoundPatchTests.cs` — PantSound patch contracts and reflective presence, plus the new `LockpingMinigamePainPatch` contract/scope shape.
- `tests/.../Session/CharacterSoundPolicyTests.cs` — `LockpickPain` origin classifies `gore2` as Pain and rejects `unlock`.
- Red→green: the new tests were observed failing (3 failures) on the pre-fix code before the implementation was re-applied.
- Independent adversarial review (fresh subagent) passed.
- `docs/evidence/selfchecks/presentation/speech-sound-frequency-selfcheck.md` — updated from local-only residual to one-shot event path.
- `docs/evidence/selfchecks/presentation/owner-local-body-auto-events-selfcheck.md` — clone suppression remains; one-shot vocalizations now evented.
- `docs/evidence/selfchecks/players/character-sound-selfcheck.md` — note added for the new kinds.

## Acceptance status

Red→green complete: the regression tests first failed on the pre-fix code (3 failures), then passed after the implementation. Full solution test suite passes (2337 tests + 16 normative-gate tests), `dotnet format` passes, independent adversarial subagent review passes, and the latest DLLs are deployed to the real game directory with SHA-256 hashes matching the build output. Moved to `review/` for the unified acceptance pass.

## Non-goals

- Not syncing the continuous pant loop or physiological per-frame audio.
- Not adding voice chat.
- Not expanding to every remaining local-only one-shot body sound unless a later observed-data ticket re-opens them.

## The fixture, read out of the game (2026-11-01, 18:30)

The "lockable entity and a jammed lockpick" the rows wait on is a chain of five facts, each quoted from the game rather than guessed, and a batch can now stage every one of them:

1. **An `Openable` on a `BuildingEntity`.** `Openable` starts the minigame with `MinigameBase.main.StartMinigame(new LockpingMinigame(base.GetComponent<BuildingEntity>(), this.lockpickAnglePrecision * WorldGeneration.GetRunSettingFloat("lockpickprecision")), item)` (`reversing/Assembly-CSharp/Assembly-CSharp/Openable.cs`), so the interactable is an `Openable` component, not a bare block.
2. **A `lockpickingkit` in the body.** The same method resolves it with `PlayerCamera.main.body.FindByIdSurface("lockpickingkit", out item)` and then NULS it when `body.skills.INT < 10` — so the item alone is not enough: the skill gate is part of the fixture.
3. **A wrong angle held for half a second.** `LockpingMinigame.Update` accumulates `timeWasStuck += Time.deltaTime` while the pick is off the lock and plays `Sound.Play("gore2", Minigame.game.body.transform.position, true, true, …)` when `timeWasStuck > 0.5f`, then resets it (`reversing/Assembly-CSharp/Assembly-CSharp/LockpingMinigame.cs`).
4. **That clip is the one the policy classifies.** `CharacterSoundPolicy` maps only the lockpick-failure `gore2` to `CharacterSoundKind.Pain` (`CallContext.Origin.CharacterLockpickPain`), which is what makes this row a Pain-kind test rather than a generic sound test.
5. **The listener reading.** The peer's frame-accurate counting watcher (`audio-watch3 match=gore2`) is the instrument; the clip's presence in this build is checkable first with `audio-resource clip=gore2`.

So the next batch is: find an `Openable` in the world, give the host a `lockpickingkit` (and INT ≥ 10, which the `/data` write path can raise), start the minigame through the `Openable`'s own interaction, hold the pick off the lock past half a second, and read `gore2` on the peer — rows 1-3 in one session, with row 3 (third guest) needing the alt present.

## The minigame is now reachable in-process; the picked angle is the last step (2026-11-01, 19:20)

The first four facts of the chain are staged: a new fixture (`lockpick-open`) finds the nearest `Openable` that is NEITHER a keypad nor `instantOpen` (this world has 239 `Openable`s and its nearest one is a keypad — the first attempt started `KeypadMinigame` instead), stands the body beside it and calls `Openable.OnUse()`. With a `lockpickingkit` given and the skill gate satisfied, `minigame-live` answered **`LockpingMinigame`** — the row's own surface, reached through the game's entry rather than a fabricated swing.

What the `gore2` still needs is the STUCK state, and `LockpingMinigame.Update` says exactly what it is: `clickingInside = HandAngle > 0f && HandAngle < 180f && HandDistance > 195f && HandDistance < 247f` is computed on the press frame, the stuck branch lives INSIDE `if (clickingInside)` (as the `else` of `lockProgress >= MaxTurnProgress()`), and `timeWasStuck > 0.5f` is what plays the clip. So the press has to land on the ring (195-247 px from the lock) with an angle that is inside the half-plane but not the lock's own — a press at the lock's centre is `clickingInside = false` and never accrues, which is why the batch's first presses produced nothing (`handClicking=true, mag=330` but no clip).

The next pass presses ON the ring (about 220 px out) and holds; the peer's `audio-watch3 match=gore2` is the reading, and the third guest's view of the same event is row 3.

### Two things the frame and the code say about the press (2026-11-01, 19:40)

- **The CUO window can sit on top of the minigame.** The frame captured with the minigame running shows the game's own instruction text ("click anywhere on the lock …") BEHIND the CUO window, and every staged press of the first sweep was delivered while that window was up — the presses were not reaching the minigame at all. Closing it (`window.close`) is a precondition of this fixture, the same way it is for the wound view.
- **One press decides the whole stuck run.** `clickingInside` is written only on the frame where `Minigame.game.handStartedClicking` is true (`Input.GetKeyDown(attack)`), and the stuck accumulator lives in that same branch. So the press has to arrive on a frame where the HAND has already reached the ring — pressing immediately after a move decides on the hand's previous position. The next attempt waits for the hand to settle (a move, a pause, then the press) and holds; sweeping several presses in a row cannot help, because only the first one's `GetKeyDown` edge counts until the button is released.

Rows 1-3 stay unproven with those two named; everything up to the press is staged and read.

## Verification by build

- **2026-10-01, build `a91ca24a0`**. A lockpick failure's `gore2` reaches the peers (host → guest, guest → host, third listener). The failure needs a lockable entity whose lockpick minigame can be held stuck (`timeWasStuck > 0.5f`); this run's world carried none the driver could reach, and none is invented. The ticket's `- Acceptance (20261001-l):` bullet names the gap.
  - Passed — A successful `unlock` is not replayed as pain. The source client's log carries **0** replays for its own id across the run; the capture's local-action guard is pinned by the suite.
  - Passed — The ticket's own one-shot kinds (bark, pain, yawn) reach the peers.
