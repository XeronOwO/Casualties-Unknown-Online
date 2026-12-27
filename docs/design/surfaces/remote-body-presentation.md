# Remote body presentation: what another player's body shows

The face, the posture and the pose of a teammate's body on your screen — and the sounds their body makes.

## What the player does

Looks at a teammate and reads their state from the body: a squint when they are desperately sleepy, a slouched posture
when they cannot stand straight, a mouth that opens when they are hurt, the pose they are in while carried or sitting, and
the sounds the body makes — eating, drinking, a heartbeat.

## What it is

A projection: every client animates the other players' bodies from the state it holds. The face-driving and posture-driving
values ride the character data (the 1 Hz stream), and one-shot sounds ride their own relay.

## Rules and states

- **One projection seam feeds three surfaces, and the code says so.**
  `src/CasualtiesUnknownOnline.GameAdapter/Character/RemoteCharacterDisplayProjection.cs` is "the single remote-display
  projection seam for player presentation", used by "the remote render clone (face/body pose), the remote WoundView
  display-only body (medical readouts), and the 1 Hz/limb-event capture that fills the wire" — which is why a face or a
  posture fixed in one place appears in all three.
- **A display body is marked as display-only, and that marking keeps a codec honest.** `RemoteMedicalDisplayBody.cs` marks
  the body the medical view builds: "a body CUO renders and never simulates", because the limb-component display half
  promises "state, never native behaviour" and that promise "holds only for a body CUO parked itself" — the same call handed
  a live body instantiates the game's own components where the game's own `Start` and `Update` do run.
- **A player picks a colour, and the head tag is only the colour.** Names above heads are colour-only tags by design ("Player-selectable colors and color-only head name tags"), so a tag is not a text label with a colour attached; the colour is the player's choice and the tag shows it.
- **A ragdoll is a body state, not a local animation.** A body that has gone limp shows as limp to the others ("Remote ragdoll state not visible" and "Ragdoll limb pose not synced" are its two records), so the ragdoll state and its limb pose travel as body state rather than being played only where the body fell.
- **The reliable ragdoll event wins only until the stream confirms it.** `Runtime/Session/EntitySync/RagdollPoseGate.cs`: the reliable `CharacterRagdoll` event "is allowed to win over a stale/out-of-order `Standing=true` snapshot for a short window, but only until a `Standing=false` snapshot confirms the collapse (or the window expires)" — the race that would otherwise make a collapsed clone stand up again on the 20 Hz entity stream.
- **The face has a carrier, and the game keeps the authority over it.** `CharacterData/FacePresentationVitals.cs`: a render clone's `Body.Update` is skipped, "so these body values would otherwise stay at the template defaults; the 1 Hz character snapshot is the self-healing carrier and the game's own `FacialExpression.Update` remains the visual authority". `HeadMouthRule.cs` mirrors that `Update`'s head-sprite branch exactly: `defaultHeadMouth` when `eatTime > 0.15`, the player holds the mouth-slot item, or the head limb is dislocated; `defaultHeadMouthHalf` when only a short `eatTime` remains; `defaultHead` otherwise — with a disfigured body reporting CLOSED so the clone's synced disfigurement path keeps the visual authority.
- **A body's state reaches every client's view, not only its owner's.** The family's own records name each case as it was
  found: "High sleepiness squint not visible remotely", "Host severe sleepiness posture not synced to guest" (a body that
  "cannot stand straight (posture is visibly slouched/bent)"), and "Host fall injury mouth-expression desync" where "on the
  guest's view the host's mouth opens, but on the host's own view" it did not.
- **The values that drive the face and the posture are character data**, delivered at the character-data rate rather than
  per frame; a presentation that needs a finer cadence names it.
- **The face is a ladder of the game's own thresholds, so the fields that matter are known.**
  `FacialExpression.Update` picks the eye sprite in one ordered chain (`FacialExpression.cs:36-60`): panic when
  `averagePain > 95f` or `eyePanicTime > 0f` or the body is falling fast; then `averagePain >= 70f` or `totalHappiness < -75f`
  or crying; then `averagePain >= 80f` or `energy < 10f` or `eyeCloseTime > 0f`; then `shock > 21f` or `adrenaline > 20f` or
  `!breathing` or `averagePain > 50[f]`; then `consciousness < 70f` or `energy < 20f` or `averagePain > 35f`; and only then
  `totalHappiness > 50f` for the happy face. A remote face therefore needs pain, energy, shock, adrenaline, breathing,
  consciousness and happiness — which is exactly the set the 1 Hz snapshot carries.
- **A heavy drill follows the operator's attack starts, including misses.** Only a real use drives the motor.
  Player state carries the current drive bit, independent of the arm animation and inventory updates.
  On the listener, the source follows the body across inventory redraws and winds down with the game's
  pitch and volume curves. A frame that crosses the end of a stroke gives held input that frame
  to renew it. A stall advances the fade by at most 100 ms per frame on either side, including a drop.
  The host and listeners clear stale drive after half a second without an
  update. The laser drill, plasma cutter and ordinary swings play individual attack clips.
- **One-shot character sounds are relayed with their clip identity.** A consumption plays the game's own clips — the
  accepted reading names them: "the guest and a third client each replayed the exact `Consume` clips (`eatCrunch`,
  `drink`)".
- **The sound chain is captured at the source and replayed inside a guarded scope.**
  `src/CasualtiesUnknownOnline.GameAdapter/Character/CharacterSoundSync.cs`: the source side's `Sound.Play` call is captured by
  the patches ("call-identity scope for the swings/exert/footstep/landing/vocalizations, the `GunScript.Fire` postfix for gun
  fire"), "the exact clip + position + volume/follow + recoil facts travel as one dedicated reliable `CharacterSoundMsg`", and
  "the receiver's replay runs inside a RemoteApply scope, so the capture patches can never echo the replay". Its own limit is
  stated too: "a lost message is a lost one-shot presentation (acceptable degradation — there is no persistent fact to heal)".
- **A remote limb shows the owner's wounds, but the BLEEDING is the host's model.**
  `CloneLimbRenderer.cs`: each clone limb shows the owner's synced state (broken-bone sprite, dismembered = gone, blood
  overlay and drip, skin/muscle shading, infection tint), the clone's own `Limb.Update` is skipped by the engine, and "on the
  HOST the fixed-step vitals pass calls it explicitly, because the host's clone is the bleeding model … on the host's
  simulated clone the limb BLEED is the host's model, so the apply preserves it; everything else is the owner's".
- **A carried body's pose is a pose rule, not a seating** (see `../mechanics/carry.md`): the ride presentation replaces the
  native idle-sit family on both the rider's and the carrier's side.
- **Press Play to hear the MP3 player nearby.** The item opens its usual picker and spends a small
  amount of battery (`Item.cs:6386–6397`). `MusicMenu` binds just that picker's Play action.
  Each device has its own source. Gain is full within two world units and fades to zero at 18.
  The sound follows the holder or the dropped item. Closing the picker without playing changes nothing.
  Changing songs replaces only that device's stream.
- `MusicShareService` starts the group at sample zero after a short buffer. A brief interruption uses
  buffered audio. A listener who runs out waits locally and rejoins at the current passage. Someone
  who approaches partway through or reconnects also hears the current passage. The ordinary background
  track and the console's utility selector remain independent. Local music volume applies.
- A presentation never decides anything: it shows the state the owner produces.

## Refusals

The MP3 picker reports an unavailable device or unreadable track to the person using it only
(`cuo.music.unavailable`, `cuo.music.unreadable`). A body whose state has not arrived shows the last state it had, and the
ticket that finds a stale presentation names the value that never arrived.

## Who judges

The body's owner produces the state; every other client draws it. A presentation claim of the owner's (a sound, an
expression) travels like any other one-shot fact. For music, the host checks the selecting member's
custody and sets the shared clock. Each listener judges distance and buffering locally.

## What travels

The face-driving and posture-driving values in the character data; one-shot sounds with their clip identity and their
position. The MP3 mod sends a device id, a selection id, clock and buffer reports, and verified
Opus pages for a personal song or a resource name for an installed song. The listener keeps no file.

## What the player sees and hears

A teammate's face, posture and pose matching their state, and the sounds their body makes at the moment it makes them.

## Records

[MP3 playback](../../backlog/done/player-music-sync-playback.md) uses the in-game device.
Playing a local track makes it audible automatically to everyone nearby.

Accepted: `../../backlog/done/high-sleepiness-squint-not-visible-remotely.md`,
`done/host-severe-sleepiness-posture-desync.md`, `done/host-fall-injury-mouth-expression-desync.md`,
`done/host-eating-sound-not-heard-on-guest.md`, `done/carried-player-idle-sit-suppression.md`. Open:
`../../backlog/done/sync-player-pain-vocalizations-and-bark.md` (the one-shot relay the eating sound extended).

## Gaps

- The heartbeat's own case is recorded as CLOSED BY INSTRUCTION rather than fixed: its ticket says it was "closed at the
  user's instruction ('just consider it done'), not by a fix", with the finding that more than one source plays the same
  per-beat clip (`heartthump-heavy` / `-monitor` at `time 0 / 0.769 s`). That is a known, accepted limitation.
- Which presentation values are per-frame and which are character-data rate is not tabulated here yet.
- The panel's alarm follows the DISPLAYED body, and so does its flatline. The native clip is the viewer's own body's
  (`PlayerCamera.cs:1859-1864`, gated on `inCardiacArrest`, which is `heartRate < 20` — `Body.cs:183-188`); while a remote
  focus is open the cue helper plays it on the viewed body's beating-to-arrest edge instead, with the native call shape
  (2D, volume 0.8, no reverb, mixer bypassed) and the native `unchipped` gate. Verified on the deployed build by stopping
  the patient's heart from its own client: the viewer's recorder caught `flatline` once, nothing while the heart stayed
  stopped, and a second `flatline` after the patient beat once more.
