# Room voice

- Status: Done
- Priority: Medium
- Category: Player interaction / Audio

## Player experience

After joining a room, hold the same rebindable key to talk while choosing a character,
waiting in the main menu or exploring. Release to stop. Other members hear speech
without opening a panel. In the lobby everyone sounds clear and centred. In the cave,
locate a speaker by ear. A teammate on the other side of a wall sounds muffled,
and the reflections change between narrow passages and open spaces. Muffle speech when either
head goes underwater. Keep ordinary game audio independent.

Use the game's controls menu for changing and resetting the key. Expose the same
binding to mods. Avoid accidental capture during typing, rebinding, focus changes and
room changes. Show when the mic is live and explain device failures. Let each
listener mute or adjust individual voices. Keep microphone samples out of storage
and logs. Limit who can speak for each member and how much data can accumulate.

## Decisions

Use the native Input tab and capture coroutine. Store each added binding in its
owner's BepInEx file. Default to V for voice. A held key crossing into the room,
back from a text field or through a rebind needs a fresh press. Opening the roster
by itself should not interrupt speech. Keep local speaker levels for this room.
Use the default input device only for an intentional hold. End it on lost focus,
disconnect or device failure. A new press retries a failed device.

Use independent mono Opus streams, one 20 ms packet at a time. Guests send only to the
host. Relay to other confirmed peers, never to the speaker. Steam can drop packets.
IP direct keeps its existing TCP connection. Bound jitter, discard backlog and cover
short gaps without retransmission. A new admission invalidates earlier voice packets.
Do not gate speech on a world or a living body. Use centred sound until both head
positions exist. Probe the path and space around both heads locally. Sample the
fluid at each head independently of breathing traits.

## Run sheet

- [x] Inspect the native controls, lobby lifecycle, transports and audio paths.
- [x] Implement hold, release, rebinding, indicators and listener controls.
- [x] Carry short speech frames across both room transports and handle loss, reordering and rejoin.
- [x] Verify clear lobby audio, direction, distance, walls, reflections and the optional liquid effect.
- [x] Exercise both roles in a room and world, check cleanup, document evidence and limitations.

## Delivery and evidence

### Scope

- A deliberate hold works in the main menu, during character selection and in play.
  The local indicator follows capture. On the Players page the hint follows the
  current binding. Each listener has a level per member, with zero for mute.
- The game's Input tab owns the row and capture. The experimental
  [mod key binding API](../../en/reference/mod-api-services.md#mod-configuration)
  uses the same path. Per-mod configuration stays separate from stock settings.
- Voice uses the [room protocol](../../en/reference/protocol-messages.md).
  Concentus and its license ship with the framework so disabling the music mod
  cannot turn off speech. The sender's connection, stream and sequence constrain
  what the host can relay. A new stream cannot refill the speaker's packet budget.
- Unity mixes each live speaker separately. Direction and gain follow the two
  heads. Three rays estimate obstruction and eight rays from each end estimate
  space for reflections. Liquid around either head changes the filter. These
  measurements affect only voice. They do not write world state.

### Local two-client checks, 2026-12-29 UTC

Release acceptance builds reported `0.1.0+763fb9d9152ad111d96b9005d33fd5d983a4d5f2-dirty`.
Both clients verified 381 patch targets. The install check compared 65 files.
SHA-256 prefixes distinguish the builds that shared that base revision.

| Check | Host | Guest |
|---|---|---|
| Input and listener controls, adapter `44897E80AAE9` | V held into the room opened no device. Muting on Players removed the receiver while the guest was speaking. Raising the slider restored it. A failed open showed a retry message. A new press worked. | V sent audio while the host used K. Losing focus stopped capture. Restoring focus during the hold left it off. |
| Scene change, adapter `CAC26E5E48FB` | Held V through the guest's character confirmation. Later heard the guest to the left with left and right peaks of 0.400 and 0.157. | Heard the host centred while choosing a character. In the world, with the host on the right, peaks were 0.158 and 0.351. Both directional windows contained 120 stereo blocks and no silent blocks. |
| Final binding checks, adapter `950EB651BF11` | Rebound V to K through the native capture button. The capture press did not start speech. A new K did. Native reset restored V and the stock settings list never contained a CUO row. | Received centred speech with equal peaks of 0.391 over 120 blocks, none silent. Holding V through chat dismissal kept opens and frames at zero until release and a new press. |

The final build used plugin `132039296F62`, runtime `D4F6B93F9842` and
acceptance assembly `DC644D3BB5B6`. A virtual key's first reader had been able
to consume a deferred press after leaving chat. Reading the key even when
blocked and waiting for release fixed that case. The first reproduction
failed the dedicated regression assertion.

A final host left through Home while still holding K. Both roles became
inactive and all receive streams disappeared. The host reported one open,
one close, no live device and 225 frames sent. Before shutdown the protected
BepInEx files held K on the host and V on the guest. Both clients exited
and both original configurations were restored. Both logs included the
example liquid warning and the offline guest reported Steam initialization
errors. Neither final client logged a voice exception.

The solution built in Debug and Release. All 8,774 functional tests and
951 repository checks passed. The solution format check found no changes.
`tools/test-plugin-files.ps1 -Configuration Release` passed for the player,
development and acceptance layouts. Regressions live in `RoomVoiceTests`,
`VoicePlaybackTests` and `ModConfigurationTests`.

With heads about six units apart, a temporary Ground collider on the guest
reduced the cutoff from 10,065 Hz to 1,550 Hz and raised the reflection
coefficient from 0.138 to 0.207. The right peak fell to 0.183. The same
client sampled real fluid cells with water at the speaker, listener and
both heads. The cutoffs were 740, 740 and 1,100 Hz. The probe restored the
cells immediately. These are filter readings, not a listening test.

### Repeating the checks

1. Deploy and verify a Release acceptance build. Launch two isolated clients
   using [the acceptance workflow](../../acceptance/workflow.md). Use
   `drive-client.ps1` with the launch receipt and the `room-voice` recipe.
   Supply `mode` and `key`. Use `focus` on both and `V` unless testing a rebind.
2. Join a local IP session. Use `open`, `tab`, `capture`, `press` and
   `release` with K, then `reset` and `close`. Check `read` after transitions.
   Try `chat` and `endchat` around a held key, `blur` and `focus`, and
   `fault` followed by `healthy`. Only a fresh press may restart capture.
3. Arm `measure` on the listener before pressing on the other client.
   Let the meter complete 120 blocks without compiling more queries on the
   game thread. On the two-person Players page use `level` with `key=0`
   and then `key=1`. Release and check that the stream drains.
4. Start a fresh run and confirm the guest's character. Use `body-place`
   to separate the players in open ground. Repeat in both directions. On
   the receiving side use `water`, `wall` and `clear`. Compare the mix
   and both channels. Leave from Home during a hold and check both clients.

The acceptance channel supplies a 440 Hz mono signal in place of the default
microphone. It measures the actual Unity audio callback before muted output.
Compiling a query can interrupt the game thread. An earlier lobby window
contained one quiet block out of 120. No continuous quality or latency bound
is inferred. The sandbox guest had no Steam connection. Live checks cover
local TCP. Unreliable delivery, duplicate and reordered packets, loss
concealment, a third guest and reconnect isolation are automated cases.
Physical device permissions, perceptual quality and Steam over the public
network remain unmeasured.
