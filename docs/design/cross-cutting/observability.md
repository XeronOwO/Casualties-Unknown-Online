# Observability: what a run leaves behind

What every path must leave in the logs, what a player reads on screen, and what a run can be proved from afterwards.

## What it is for

A defect in co-op is invisible until someone can see the two clients' own accounts of the same moment. Observability is
therefore a property of the design: a key path that leaves no trace is unfinished, and one pass of logging must be
enough to reconstruct what happened.

## Rules

- Every key path and logical branch is observable: the branch, the state, the identities involved, the input and the
  result. Frequency decides the level — a per-frame path is verbose, a rare or exceptional one is a warning or an error.
- A refusal is never silent: the client that refused logs why and the player reads a line.
- Logs are a diagnostic channel: always one language, never a player-facing surface, and never the place a player's
  answer lives.
- Volume is bounded: a repeated warning is rate-limited, and a channel that would flood a frame is summarised.
- **A refused send is one aggregate line per window, never one per attempt.** `Runtime/Networking/PeerSendRefusalPolicy.cs`
  gates a congested peer (`k_EResultLimitExceeded`) behind a doubling delay from `250 ms` to `2 s`, allows one attempt after
  it, and clears the episode on success; what it asks the caller to log is "the first refusal of an episode, one aggregate per
  report window while it lasts, its recovery, and the stall escalation (every attempt refused for 30 s)" — because "a refused
  send can never produce one log line per attempt, which is the defect this policy removes".
- A player-facing status line and the log line for the same event answer different readers, and both exist.
- **A per-player run statistic is a fact of the character, and its owner counts it.** The death count is the
  game's own `Body.alive` edge on the client that owns the body (`Body.alive` is `brainHealth > 0f`,
  `reversing/release-1.0.2/Assembly-CSharp/Body.cs:207-216`), it rides the character snapshot
  (`CharacterDataMsg.Deaths`) so the cut, a continue and a reconnect carry it, and `/deaths` reads it back —
  the member's own count from its capture, the host's view of a member from the stored report. Nothing is
  inferred from damage, and a spawn, a restore and a world entry are never deaths. A new character starts at zero whether its supplies come from the game, from CUO, or are disabled. A restored character and a surviving body on descent keep their own count.
- **A diagnostic instrument may shape the link, and the profile never leaves the client.** `Runtime/Networking/NetConditionsProfile`,
  `INetConditionsControl` and `NetConditionsShim` sit in the IP-direct transport's send path: every outbound payload
  waits `LatencyMs` (± `JitterMs`), and `LossPercent` of the UNRELIABLE payloads are dropped. Reliable payloads are never
  dropped and per-peer order is kept; the profile is off by default, is never on the wire and is never persisted, so the
  reader of a row has to be told what it ran under — "the item landed at 150 ms and 20% loss" is a different claim from
  "the item landed".

## Who judges

The client that took the action logs it and shows it to its player; the host logs its own decisions. A log line is never a verdict about another client.

## What travels

A status line's key and values, and the log's own structured values; nothing a player reads is sent as a sentence.

## What a run leaves

| Trace | What it answers |
|---|---|
| the host's log | what the host decided, in order, with identities |
| each member's log | what that client saw, sent and applied |
| status lines on screen | what the player was told at the moment it happened |
| the acceptance record | which rows a run judged, with the frames and captures it read |

## What is never recorded

Machine paths, credentials, another player's personal identifiers beyond what the session itself needs, and any value
that would let a log leak a player's environment.

## Records

`../../en/reference/logs.md` (the human reference for the log channels), the log-volume and documentation gates in
`../../evidence/normative-gates.md`.

`milestone-net-death-02` on game `26666273`, Release `f633fdfd7`, reproduced a new living member reporting the previous character's one death before network shaping. The game had already supplied the new body; `StartingSupplyCoordinator` had reset the counter only when CUO granted supplies. The fix resets it in each confirmed new-character branch, not on restore.

`milestone-death-fixed-03` on Release `0.1.0+02f117c46309733599befed34516a347dff39989` (ZIP SHA-256 `084C763EA72DF2C7D2734DBCF154A2ADE0F922B4997742163A994354CF6FA779`) passed `late-layer-switches`, `player-deaths` and `net-conditions`. The count stayed at one through Continue; a separate, living new character read zero. With both IP clients set to 150 ms one-way and 20% unreliable loss, the host read that character's first death about 0.9 s after the staged native death. Both clients stayed in the run and both profiles were cleared. The batch took 101.0 s, or 112.7 s through cleanup, with zero client errors (19 host, 92 member warnings). This measures IP shaping, not Steam packet loss.

## Gaps

- The per-subsystem list of stable log prefixes, and which of them a run's acceptance may rely on, is not recorded here
  yet; it belongs on this page once collected.
