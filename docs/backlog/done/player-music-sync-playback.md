# Hear the MP3 player nearby

- Status: Done
- Priority: Medium
- Category: Feature / audio / item use
- Scope: October 7 request, revised December 25.

## Playback and synchronization

A player chooses a local track on the in-game MP3 player and presses Play once.
Everyone within earshot hears the music automatically. No command, sharing toggle,
invitation or listener action is required. Playback belongs to the device.

The initial design allowed several ways to transfer audio. The agreed approach streams
ahead into a rolling buffer. On a healthy connection nearby players hear the opening together
and stay on the host's timeline. A slow connection can run out of audio. Once enough data
arrives, that listener resumes at the group's current position. Review established streaming
techniques and reuse suitable libraries for this work.

## What players experience

- Use a charged MP3 player, choose a personal song and press ordinary Play once.
  The picker closes. Keep moving or doing other things. Canceling the picker leaves the current song alone.
- After a short preparation everyone already nearby on a healthy connection hears the opening together,
  including whoever pressed Play. Nobody must open another screen, accept an invitation, or wait for the whole file.
- The music comes from the device. Carry it, set it down, pick it up again or walk away. It fades with distance.
  A listener who walks back, joins late or reconnects hears the current passage. Other devices play independently.
- A brief network hiccup is inaudible while buffered audio lasts. A longer outage quiets only a starved listener.
  Once recovered they hear the passage the group is hearing, skipping the outage. No restart or repeated old music.
- Replacing the song on one device, finishing a song or removing a device leaves no stray sound.
  The original solo picker and unrelated background music remain independent.

## Approved approach

The October ticket preferred transferring an entire file before playback to survive an unstable
connection. On December 25 the owner chose streaming with a growing buffer and live recovery.

Stream only the chosen track. Prepare roughly two to three seconds of audio and schedule a common
start on the host timeline, even for a guest selection. Continue filling ahead with spare bandwidth
while protecting gameplay traffic. Recover near the moving playhead, adjust the recovery buffer to
network conditions and correct small timing errors gradually. Tune against measurements.
The rejected local-first draft would skip the opening on every receiving client.

## Technical decisions

Use Unity's decoded selection as input, so only the chosen audio goes on the wire. Leave file
paths, tags and the rest of the library local. Send a resource name alone for an installed song.
Use Concentus 2.2.3 for Opus and Speex resampling. Preserve codec state across one-second pages
of 20 ms frames. Each page has its own integrity check. A guest supplies the host once, which
can forward a page as soon as it arrives. Keep compressed pages for this play and a short window
of decoded samples near the playhead. No media is written to the listener's disk.

Use the game's mod channel for delivery and the host's elapsed time for scheduling. Each device
follows its holder or ground position. A listener's own music volume and distance control gain.
Independent streams avoid replacing the game's soundtrack. Use Unity's audio clock for scheduled
starts, a short initial buffer, and separate startup and recovery thresholds. A late listener
requests data near the moving position. Limit background traffic and outstanding work per peer.

Design references consulted on December 25 were the GStreamer application manual on stream and
download buffering, Android Media3's live playback and speed control guide, Unity's
`AudioSource.PlayScheduled` reference, the Xiph Opus encoder API and the NuGet Concentus 2.2.3
manifest. CUO already supplies a transport and Unity supplies a mixer. The codec is the reusable
piece here. Adding a second media server or requiring a separate player would duplicate both.

## Implementation and checks

The operator reads only the selected, already loaded clip. The encoder resamples to 48 kHz on a worker.
One second of Opus fits a single mod packet, 12,000 bytes mono or 20,000 stereo before framing.
Compressed pages stay in memory for this selection. Bounds are eight devices and 2,399 seconds per
track. Each listener uses a 12-second Unity ring with up to eight seconds decoded ahead. The encoder
and resampler delay is trimmed before the first write. The sender prioritizes the least buffered
device, with four outstanding pages per stream and at most 15 mod messages/s plus a small burst per
peer. Each page needs a fresh request window to keep moving. Gameplay uses the existing transport.

The host waits for a two-second playable prefix or the whole track if shorter. An unresponsive
listener can hold a ready host for up to 3.5 seconds, then follows the running clock when ready.
Schedule on the DSP clock with lead adjusted for measured round trips. A skipped interval is never
replayed. Repeated underruns grow the recovery threshold from two to five seconds. Below 20 ms leave
the clock alone, adjust pitch by at most one percent up to 180 ms, then seek for larger drift.

The first live attempt exposed an incompatible Mono span type at the resampler. The loose-build
Mono probe now exercises the same conversion, encode and decode with silence. It reproduced the
missing method and passed with the plugin's System.Memory binding. The second attempt showed
a progressing source clock without an observed PCM callback in the muted client. The current
implementation explicitly writes decoded samples into a bounded clip before scheduling.
Only the active selection's compressed data can grow beyond this short decoded window.

## Run sheet

- [x] Use the stock item and picker on both sides. Check battery use, native controls and canceling a selection.
- [x] Check both scheduled offsets, the first receiver buffer write and progress before the whole song arrives.
- [x] Verify buffer growth, jitter, short gaps, starvation, recovery, late arrival and rejoin with a simulated clock.
- [x] Exercise distance, movement, independent sources, replacement, cleanup and hands-off listening.
- [x] Review playback against the full requirements, update both guides and record the actual build and results.

## Reopened December 25

The previous command path at `2e1a68a2a` bypassed the item. The revision at `b16baf47c`
kept Play local, required an invented sharing decision, and replaced the whole room's
music. The previous case pressed that extra button. Its 10, 3 and 119 ms timing
differences measured the rejected interaction. Neither closure demonstrates ordinary
Play reaching someone nearby. The earlier designs, original checklists and measurements remain in this ticket's history at `b16baf47c`.

## December 25 acceptance of ordinary Play

The third run exposed a lost source on rejoining. An offer arrived in the menu and the next
scene destroyed its source. Wait for the player to enter the world, refresh the offer on a
missing acknowledgement and keep each live source until that device or session releases it.

The next local IP pair passed `mp3-player` at 05:41 UTC on game `27388784`, Acceptance build
`0.1.0+b16baf47c9e1de26184f41b70367777ae21cea1c-dirty`. Both clients matched all 58 files
and confirmed 369 adapter patch targets. Music.Core SHA-256 started with `730110858F6D`,
Music with `F5C21C856410`. The case took 46.4 seconds. Neither client logged an error in the
case. Three host warnings concerned reconnect and item ownership. One guest warning concerned
the example mod. The owned clients exited and the checked configuration hashes stayed unchanged.

Both players used the charged item and its two stock controls. Each use took charge from 1 to
0.995. Cancel on the host left zero songs. The picker closed after Play, and the other person
took no action. A 54.432-second silent MP3 supplied 55 pages. Each ordinary start scheduled
both sources at zero and wrote the first decoded receiver samples at offset zero.

| Action | Receiver pages at scheduling | Host position (s) | Guest position (s) | Difference (ms) |
|---|---:|---:|---:|---:|
| Host plays | 6 | 0.637 | 0.66590 | 28.9 |
| Guest plays a second device | 3 | 0.802 | 0.791 | 11 |
| Host replaces its own selection | 5 | 0.662 | 0.682 | 20 |
| Guest returns to the run | 8 | 35.56394 | 35.582 | 18.1 |

The guest's gain fell to zero out of range and returned to one as time advanced. Dropping and
picking up the player preserved progress. Changing one song left the other source playing.
On rejoin the guest scheduled at 35.376 seconds. No listener stalled in this run.
These readings cover the in-game audio sources. A silent fixture and muted clients cannot
establish perceived sound quality, speaker latency or public network performance.

`MusicShareTests` separately exercised clock offsets, jitter, lost messages, a short interruption,
a longer outage affecting only one listener, recovery at the moving position, late join, refusal
of foreign controls and cleanup. Diagnostic noise at 32 kHz mono and 44.1 and 48 kHz stereo
survived resampling, encoding, transfer validation, decoding and writing to a test ring. The opening,
both sides of page boundaries and the final four milliseconds all carried signal. The middle of each
page stayed quiet, and alternating channels retained their separation.

The final file split and reduced per-packet log level left playback
unchanged. The installed build again matched all 58 files and passed the game's Mono codec probe.
The paired run and the subsequent deployment have separate file manifests.

## Parallel test reliability

At `242feec99` the stream test queued both decoding and its `Task.Yield()`
polls on the shared thread pool. In a 32 kHz timeout the first page finished
at 211 ms and the test resumed at 7,659 ms. Awaiting the decoder alone still
timed out at 44.1 kHz. Two pages waited 6,383 and 8,168 ms to start. The
first took 94 ms to decode. Of 200 queued jobs sampled during that failure,
197 came from the dependency injection engine compiling service factories.
These readings describe contention in the parallel test host only.

The test now advances real decode tasks one page at a time on one dedicated
worker per case. It checks that an extra frame during decoding leaves the
buffer position unchanged, each completion advances it, and the last write
covers the full track with no pending work. The ten-second deadline and
signal checks remain in place. The game still uses `Task.Run` and writes on
the game thread. This check exercises the codec and buffer independently
of the game thread pool's scheduling latency.

After a Release build, run `dotnet test CasualtiesUnknownOnline.slnx -c Release --no-build`
with the usual parallel settings. All 8,573 functional cases and 950 repository
checks passed together. The music tests no longer need a separate invocation.
