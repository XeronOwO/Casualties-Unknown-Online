# A player's own music, heard by the group

- Status: Done
- Priority: Medium
- Category: Feature / audio / bulk transfer
- Source: the user's 2026-10-07 backlog request — a music player (MP3 and the like) whose playback can be
  shared with the other players, so one player can play local music for the group. The user states the design
  preference themselves: the player who starts playback should first transfer the complete audio file to the
  others, and only then start playing, trading transfer time for a listening experience that survives high
  latency and an unstable network.
- Related: `docs/en/reference/mod-api.md` (the mod-facing surface a player like this could ship as),
  `done/pinyin-search-standalone-mod.md` (the precedent for a CUO-family mod that is not the core plugin),
  `done/global-adaptive-report-rate-flow-control.md` (bandwidth is a governed resource in this project),
  `done/mod-defined-wire-packets.md` (a mod-owned packet family, if the player ships as a mod)

## December 25 correction

The owner rejected the command implementation on December 25. It bypassed the MP3 item.

“音乐那张票直接打回重做，做的跟我预期的完全不符。我要的就是 mp3 播放器能播放自己的音乐，且别人也能收听到，考虑到联机网络波动性，你需要设计合理的音乐同步方式，例如预同步留存还是实时播放实时同步等。我从未提出过 `music` 命令形式的播放”

The October 7 ticket at `376d6302c` lost the item entry point when deriving its checklist.
On October 24 `2e1a68a2a` chose a console path argument and a separate audio source.
The claim that there was no selector overlooked `MP3Menu.UpdateList` and `LoadAllMusic`.
The November 1 closure at `4e468f952` mistook a decision about listener controls for an item integration.
A transport test never demonstrates that a player holding the item can reach the feature.

## Design

Follow `docs/design/surfaces/remote-body-presentation.md` for sound ownership, `docs/design/mechanics/item-use.md`
for the player's action, and `docs/design/mechanics/console.md` for the game's own native utility.
Game 27388784 creates `Special/MP3SongSelect` from the working player's use action and drains its battery.
`MP3Menu.Play` plays the selected clip through `MusicManager.main.PlaySong`. Preserve the game's settings,
attention, battery, local play and cancel behavior. Remove the mod command and its separate player.

A host or guest uses the item while in the world. The native selector shows the local catalogue.
Keep local playback and label a separate room action in the same menu for the selected personal track.
This makes sharing deliberate without asking for a path or opening a second panel. Never send the library,
a path or bundled recordings. Loading, empty selection, a failed read or a disconnected session cannot send a track.
Let players return to gameplay during transfer, see progress on return and recover after failure or a track change.
Closing the menu during selection leaves the room alone. Leaving a session releases its data.

Use bounded pre-transfer to memory. Streaming coupled to game traffic risks dropouts on a poor connection.
Keep only the current share for late joiners. Use the selected original file, check its integrity, prepare playback
before committing the start and measure offsets from that start. Bound retries and release departed listeners.
A joining listener catches up without resetting the others. Reject stale chunks, invalid sizes and conflicting senders.
Keep the prior command experiments below as historical evidence only.

## First paired observation

The December 25 MP3 fixture used the item, drained 0.005 of its charge and loaded a silent MPEG file.
The stock Play and Exit controls are icons with no TMP children. The first implementation looked for
a label on Play and exposed no sharing action. Keep both icons in the same row and use the selector’s
own caption template for the extra actions. The host must also release a departing uploader’s identity
after caching, so that the same player can return as a listener.

The second pair showed both owners starting within 7 ms, but the guest was 939 ms behind after
loading the world again. A single start estimate cannot account for a suspended audio device during
loading. Wait for the actual world and native music source. Once playing, compare playback positions
using low-latency samples and correct sustained drift without restarting the song. Keep the 350 ms
acceptance threshold. Exit and local play retain their original icons.

## Paired result after clock correction

The `clock` pair passed using the native player on both clients. Review of the frames confirmed that
local play and close remain on the left. Share, cancel with percentage and stop listening fit on the right.
The host and guest issued each selection from the item. A returned member caught up to the current track.
An isolated custom folder held a silent, 54.432 s MPEG file. No personal media was read, shared or recorded.
The fixture called the game's loader on that folder, preserving the actual dropdown, battery and button actions.
The `clock` build used game `27388784` and `0.1.0+10326747ec9bc2de8a4551f0a2f0a008611e0132-dirty`.
Both clients verified 369 patch targets, 54 matching files and unchanged installed configurations.
At 04:25:19 UTC the case passed in 48.8 s with 3 host warnings, 1 guest warning and zero errors each.
The sample pairs in seconds were 0.537/0.519, 0.537/0.543 and 33.902/34.120 after the member rejoined.
The first two represent host and guest selections. Both original audio sources advanced with nonzero volume.
The test covers playback state and timing. It provides no listening assessment or remote WAN measurement.
The local archive is `.acceptance/mp3-20261225-0403z/clock`. Logs, positions and menu frames are retained.

The full offline suite discovered the loaded game mod when the network tests referenced it directly.
The test process attempted to initialize native detours and stopped in Harmony's runtime self-test.
The transfer and timing logic now live in Music.Core. The previously crashing test and the music
and contract selections passed together (72 tests). The Debug solution build produced no warnings
or errors. All 8,246 main tests and 924 normative checks passed.

## Final deployment and scope check, December 25

Both roles used a charged MP3 item and selected a personal track. The menu retained local play and exit.
The separate room action shares only the selection. It needs no console or file path argument.
A listener can stop locally. The sender can end the share. The original game’s local `music` utility remains.
The CUO `/music` route and independent audio player have been removed.

The host caches the verified track for this session. Transfers have a 48 MiB cap, limited in-flight chunks,
retry and a 20 s stall limit. Receivers prepare the track before the host schedules playback with 1.5 s of lead.
The host’s playback position guides late arrivals and drift correction. The deterministic suite exercises loss,
delay, departures and replacement. The live pair used the silent MP3 above. Ogg and WAV lack a live pair.
No external network, personal library or listening test was involved.

The final Acceptance deployment included Music.Core. Game `27388784` loaded build
`0.1.0+10326747ec9bc2de8a4551f0a2f0a008611e0132-dirty` on both clients.
Each matched 56 of 56 deployed files and verified 369 patch targets. Installed configuration digests were unchanged.
SHA-256 values from `.acceptance/mp3-20261225-0403z/packaged-verified-files.csv` identify the binaries.

| Assembly | SHA-256 |
|---|---|
| CasualtiesUnknownOnline | `A914BC57AF5957C8ABADAB282AB830EE863CCC030646B9335DF49BB1C88C0454` |
| Music | `C221FC00667D39E67BE98A08110E0D3036632CEE4B67B3044670B6DF9EADAAB4` |
| Music.Core | `FE8E3A2357BB9D5C1600C09745D42D755C7475438DBF70AF72B7F02A71394294` |

At 04:34:50 UTC `mp3-player` passed in 50.9 s with 3 host warnings, 1 guest warning and zero errors.
Each use consumed 0.005 charge. Both game audio sources advanced at nonzero volume.
The following samples in seconds stayed within the 350 ms limit. Both stopped at the end of sharing.

| Action | Host | Guest | Absolute difference |
|---|---:|---:|---:|
| Host shared | 0.644 | 0.634 | 10 ms |
| Guest shared | 0.553 | 0.556 | 3 ms |
| Guest rejoined | 36.079 | 36.198 | 119 ms |

`console-completion` passed in 13.1 s with zero warnings and errors on both clients.
See `.acceptance/mp3-20261225-0403z/packaged` for the report, client samples, launch logs and retained frames.
`mp3-final.png` in the parent folder shows the room action, progress, listener stop and sender stop.
The full solution format check changed zero of 3,997 files.

## Run sheet

- [x] Follow item use through native selection and playback with no mod command or second audio source.
- [x] Support custom MP3, Ogg and WAV, explicit sharing, progress, interruption and recovery.
- [x] Exercise transfer loss, delay, replacement, departures, late entry and cleanup.
- [x] Verify host and guest using the game item, compare their playback clocks and review the menu.
- [x] Reconcile the results with the player's request before closure.

## Historical scope and experiments before the rejection

The following October notes describe the superseded implementation. They record the transport
experiments, their limitations and the mistaken assumptions that led to the rejected design.
For current behavior and acceptance see the December sections above.

### Original checklist

- Play local audio files, and share a track with the session so every member hears it.
- The user's own constraint on the mechanism: **transfer first, then play**. No streaming-with-buffering
  scheme where a slow peer hears gaps; the file arrives whole (or the playback waits), so the group's
  experience is not hostage to the slowest link's jitter.
- The transfer must behave under bad networks: high latency, packet loss, a member joining mid-song, a member
  whose transfer stalls, and a member who leaves. It must also be bounded — this project treats bandwidth as a
  governed resource (`done/global-adaptive-report-rate-flow-control.md`), so an unbounded push is not an
  option.

## What is not known yet

- **There is no bulk-transfer mechanism in the tree today** (a search for a file/asset/bulk transfer type
  under `src/` finds none), so this ticket owns inventing one: chunking, resume, integrity, and a rate that
  yields to gameplay traffic.
- Where the audio is played from. The game has its own audio pipeline; a mod-supplied clip can either be
  loaded from disk by each client (the file the transfer delivers) or pushed into Unity's audio system
  directly. The choice decides whether the transfer is a file or a decoded buffer, and it is the first thing
  to settle.
- What a listener may do about it (mute, volume, "only during rest"), which is a player-facing decision the
  cycle has to bring to the user before it ships.

## Required work

1. Read the project's own constraints first (bandwidth governance, the mod surface, the wire-change policy)
   and write the design down before code: file or buffer, chunk size, resume, integrity, the queue when more
   than one member plays, and the start rule ("everyone has it, now play" — or "play now, the rest catch up
   to the same offset" for a member who joins late, stated explicitly).
2. Build the transfer as its own capability, not inside the music feature: a second consumer is what proves it
   is a transport rather than one feature's private path.
3. Make the experience measurable: a slow peer must not delay the others' playback beyond the agreed rule, a
   stalled transfer must be observable and must not wedge the session, and the transfer's rate must be visible
   next to the existing traffic accounting.
4. Verify with three clients under a degraded link (throttled or high-latency peer): every listener hears the
   same track at the same offset, and the session's own traffic stays inside its budget.

## Non-goals

- Not a streaming service and not a media library: local files on one player's machine, shared for a session.
- Not a copyright or content policy surface — but the cycle must state where the files come from and what is
  shipped with the mod (nothing).
- Not part of the core plugin unless the design says so: the precedent for this family is a separate mod
  (`done/pinyin-search-standalone-mod.md`).

## The design (written before code, 2026-10-24)

**The transfer is its own capability, and it landed first.** `src/CasualtiesUnknownOnline.BulkTransfer.Core/`
is game-free (it references nothing): `BulkSender` slices a byte array into bounded chunks and tracks which are
outstanding, `BulkReceiver` reassembles by index and verifies the whole file, and `BulkTransferPolicy` holds the
rails. Nine tests pin the rules: a round trip byte for byte, the short last chunk, a lost acknowledgement
keeping its chunk missing and the window full (a retry re-offers it — that IS the resume story, no separate
resume handshake), duplicates not applied twice, an out-of-shape chunk refused, an incomplete file not
assembled, and a file whose hash does not match never handed over.

**File over the wire, loaded per client.** The wire carries the FILE's bytes, not a decoded buffer: every
listener writes the same bytes to disk and decodes locally, so the transfer has one integrity value and the
player's own decode path is the only variable. Chunk size: 16 KB by default, capped at 24 KB — the mod packet's
binary leaf carries at most 32 KB (`ModValueCodec.MaxBinaryBytes`), and a chunk stops short of it to leave room
for the envelope a mod adds around the payload.

**Resume and loss.** The sender keeps a window (8 chunks) of unacknowledged chunks; a lost chunk simply stays
outstanding and is offered again, and a receiver that restarted asks for `Missing()`. Nothing is re-negotiated,
and a stalled peer costs its own window, never the session.

**Integrity.** One SHA-256 of the whole file, announced with the identity. The receiver only hands the bytes
over when the assembled hash matches; a corrupted song never plays.

**The start rule (stated explicitly, as the ticket demands).** Playback starts only after EVERY in-world member
has acknowledged the whole file — "everyone has it, now play" — because the user's constraint is transfer first,
then play. A member joining mid-song receives the file as a normal transfer and starts at the CURRENT offset,
computed from the shared start instant and the track's position, rather than at zero.

**Rate.** The sender's window is the in-flight bound; the mod additionally spaces its sends (one chunk per
configurable interval) so gameplay traffic keeps priority, and the transfer's own byte count is reported next to
the existing traffic accounting.

**Audio format, staged.** Stage A plays WAV (PCM) through `AudioClip.Create` + `SetData`, needing no decoder.
Its decode half landed in the same capability (`BulkTransfer.Core/Audio/WavFile`): RIFF/WAVE PCM (8- or 16-bit)
and IEEE float 32, mono or stereo, with the pad byte between chunks respected, and everything else refused with
its reason — a compressed payload behind a WAV header, a truncated chunk, an unsupported channel count — so a
corrupted transfer is never turned into noise; seven tests pin it.
MP3/OGG need a decoder dependency or the game's own runtime audio loader, and that choice is Stage B; the
ticket's "MP3 and the like" is therefore partly a later stage rather than a silent omission.

**What still needs the user before shipping:** the listener controls (mute, volume, "only during rest") — a
player-facing decision the ticket already names as the user's. A mod-owned panel would draw through `IModUi`;
the position and the interaction are the user's call, so none is built yet.

## Stage A's local half landed (2026-10-24) — the player plays a WAV

`src/CasualtiesUnknownOnline.Music/` is the satellite mod: a BepInEx shell, the `[CuoMod]` entry and a local
console verb. It binds no game assembly at all (the engine's audio API plus `BulkTransfer.Core` and the
abstractions), and `MusicDevice` decodes a WAV through the capability's decoder into
`AudioClip.Create` + `SetData` on a hidden `AudioSource`, so a file on this machine's disk is audible without a
session.

**Read on a real client** (the console driven in-process):

| command | answer |
|---|---|
| `/music status` | `not playing.` |
| `/music play <a 2 s 440 Hz test tone>` | `playing <path> (2.0s).` and the log line `playing test-tone.wav: 2.0s at 44100 Hz, 1 channel(s).` |
| `/music status` (a moment later) | `playing (0.5s of 2.0s).` — the clip really advances |
| `/music stop` | `stopped.` |
| `/music play <missing path>` | `refused: no file at …` |
| `/music play <a text file>` | `refused: not playable: the file is not a RIFF/WAVE container` |

What remains: the late-joiner path (a member joining after the announce needs the host's copy to cache and
re-serve the file — the guest-sharer and late-join cases are the same next stage), and the listener controls,
which stay the user's decision.

## Stage B landed (2026-10-24) — the track is shared and the group starts together

The mod's four declared packets (`music.announce`, `music.chunk`, `music.ack`, `music.play`, all
`EveryOtherMember`) carry the transfer: the sharer slices the file with the capability's `BulkSender`, broadcasts
one chunk per 40 ms (so the rate yields to gameplay), and counts a chunk as acknowledged only when EVERY peer has
acked it; a receiver fills a `BulkReceiver`, acks, verifies the whole-file hash, and plays the verified bytes.
Playback is armed for the agreed instant and, if the instant has already passed, starts at the offset the group
is at — one rule for the sharer and every receiver, so a client that completes late joins the track where the
group is rather than at zero.

**Read on two clients (host + guest, the real mod on both, the sandboxed Steam clients):**

| side | log |
|---|---|
| host | `sharing test-tone.wav: 176444 bytes in 11 chunk(s), 2.0s, starting at 23:50:07Z.` → `test-tone.wav delivered to every member; playback starts at the agreed instant.` → `playing test-tone.wav from 0.21s: 2.0s at 44100 Hz, 1 channel(s).` |
| guest | `receiving test-tone.wav: 11 chunk(s) from <host>.` → `test-tone.wav verified (176444 bytes); waiting for the start instant.` → `playing test-tone.wav at the agreed instant.` → `playing test-tone.wav from 0.22s: …` |

The two offsets differ by 0.01 s and both sides show the same clip shape, so the "same track at the same offset"
row is met for a host-shared track. `/music status` reports the share progress and the playback together.

**Stage B's limits, stated:** a transfer that does not complete inside its 60 s deadline is abandoned with a log
line rather than wedging the session.

## Stage C landed (2026-10-24) — the rate the channel allows, batched acks, and the host's cache

The two-client run measured what the mod channel will actually carry and forced three corrections:

- **The channel's rate is the ceiling.** `ModRateLimitPolicy.ModMessagesPerSecond` is 20 frames per sender per
  second, and the host's RELAY of a member's acks spends its own budget: the first design (one ack per chunk, one
  chunk per 40 ms) pushed the host past 20/s and the transfer fell to ~3 chunks a second through drops and
  retries. Chunks are now **24 KB** (the largest the binary leaf allows before the mod envelope) and spaced
  **60 ms** (≈16.7/s, one sender's budget), and acks are BATCHED: a receiver reports its contiguous
  high-water mark every 8 chunks and once at the end (`BulkReceiver.ContiguousPrefix`). A 1,764,044-byte WAV
  (72 chunks) then completed in about 4 s instead of stalling at 34/72.
- **The role is learned live.** The session snapshot is BIND time (before any session exists), so `IsHost` read
  from it is always false: the mod now treats `SessionActivated` as the guest signal (the host never fires it),
  which is what let the host share at all.
- **The host caches the complete, verified transfer** (`Cache`) and serves a late joiner with a private
  `SendToPeer` catch-up: announce, one chunk per interval, then the original start instant. This also lifts the
  guest-sharer restriction — a guest's share is verified and cached by the host's copy the same way — though the
  guest-sharer and late-joiner paths are implemented and NOT yet read end-to-end; that is the next stage's first
  job.

**Read on two clients (re-measured with log timestamps, not sequential status reads):** with a 5 s tone whose
transfer completed before the agreed instant, both sides logged `armed; it starts in …s at the agreed instant`
and then `playing test-tone-5s.wav` at **07:58:46.403** (host) and **07:58:46.416** (guest) — 13 ms apart. The
earlier apparent 0.6–0.7 s skew was the two sequential status reads, not the playback.

**The host cache and the late joiner, read on three clients (2026-10-24):** with the 20 s tone playing to a
host and a guest, a third client joined the session mid-song. The host logged
`serving test-tone-long.wav to late joiner <id>` → `late joiner <id> received …; the start instant was sent`,
and the alt logged `receiving test-tone-long.wav: 72 chunk(s)` → `verified (1764044 bytes)` → `playing … at the
agreed instant`. Its transfer finished at **22.9 s of a 20.0 s track**, so the playback refused itself with
`the track already ended (the group is at 22.9s of 20.0s)` — the named outcome the design wants instead of a
second, silent start from zero.

**What that measurement exposes, and what is left:** the channel carries this WAV at roughly **7 chunks a
second** (≈170 KB/s) on the sandboxed pair, so a 20 s track takes ~10 s to transfer and a late joiner cannot
catch up inside the track's own window. Both need a longer track or the compressed format the MP3 stage would
bring.

## Stage D landed (2026-10-24) — the mid-transfer joiner must not stall the share, and an in-window late start

The three-client run with a 60 s tone exposed a defect the 20 s track could not: a member who joins WHILE a share
is in flight never received the announce, so it never acked, and the share's quorum (which counted the LIVE peer
set) waited for it — the transfer stalled at 28/216. Two rules fixed it:

- **The quorum is the peers the share STARTED with** (`_sharePeers`), not the live roster; a mid-transfer joiner
  is remembered (`_pendingServe`) and served from the cache once the file is complete.
- **A member who was already present when the share began is never queued**: only a member whose join arrives
  while `_sender` is non-null is remembered, because a second catch-up transfer for an existing peer spends the
  channel on a track it already holds.

**Read on three clients:** the share completed 216/216 and started at the agreed instant; the mid-song joiner was
served the whole file (`receiving test-tone-60s.wav: 216 chunk(s)` → `verified (5292044 bytes)`), and then
`playing test-tone-60s.wav from 57.01s: 60.0s` — an IN-WINDOW late start three seconds before the track's end,
with the host having started at 28.69 s of the same track. The offset arithmetic is therefore proven end to end.

**One defect this run also showed, recorded for the next stage:** the guest that was already present received a
SECOND catch-up transfer (`serving … to late joiner <the guest>`), so the exclusion above is not yet complete —
the join event for an existing peer can still arrive after the share began, and the queue must also exclude any
member of `_sharePeers`. It costs channel time, not correctness (the guest's playback stayed in sync).

## Stage E landed (2026-10-24) — a GUEST can share, and the duplicate serve is excluded

Two changes turned the guest-sharer path from "implemented" to read:

- **A share's packets follow the sender's role.** The host broadcasts; a guest reports to the host, whose copy
  runs the chain and relays to the other members (`EveryOtherMember`). The announce, the chunks and the play
  frame all go through one `Send` helper for that reason.
- **An ack takes the same route.** The host is the RECEIVER in a guest's share, and `SendToHost` on a host runs
  the chain locally — so the guest sharer never heard the host's ack and its window stalled at 8/18. Acks now
  use the same `Send` (the host broadcasts), and the guest's share completes.
- **The duplicate serve is excluded**: a member of `_sharePeers` is never queued for a catch-up.

**Read on two clients with a guest sharing a 5 s tone:**

| side | log |
|---|---|
| guest (sharer) | `sharing test-tone-5s.wav: 441044 bytes in 18 chunk(s), 5.0s, starting at 00:18:17Z.` → `delivered to every member; playback starts at the agreed instant.` → `playing test-tone-5s.wav from 3.03s: 5.0s …` |
| host (receiver) | `receiving test-tone-5s.wav: 18 chunk(s) from <guest>.` → `verified (441044 bytes); waiting for the start instant.` → `playing … from 3.04s: 5.0s …` |

Both sides started within 10 ms and at the same offset, so the sharer's role no longer matters to the group's
sync. The duplicate-serve exclusion is a code change recorded here; it was not re-read on the machine.

The October notes incorrectly said a player had to supply a file path through the mod.
The game’s own selector loads the personal folder. The December correction above supersedes
the original entry point and the November closure. Earlier timing samples retain their historical meaning.
