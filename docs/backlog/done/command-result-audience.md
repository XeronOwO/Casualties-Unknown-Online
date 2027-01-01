# Command feedback

- Status: Done
- Priority: High
- Playtest 2027-01-01 · Case 14

## Design

Deliver one result per reader with clear attribution for observers.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Player outcome

A player who heals themselves sees a single completion, with no speaker
prefix and no separate target notice. When someone else performs a
shared action, the people who can see it read the same localized result
with the issuer identified and a quieter visual treatment. A target
who is also a reader gets one copy. Multiple targets need clear outcomes
for each affected player. Neither a network request nor dispatch to a
body establishes success.

Use the same presentation for immediate and delayed results across
command families. Preserve chat, private messages, confidential replies,
local help and failures within their intended audiences. Keep permissions,
room membership and language changes in the test matrix. Verify both
role directions and include a non-target observer.

## Run sheet

- [x] A self-heal previously produced a target notification and a dispatch echo. Check immediate, remote and deferred results across the framework. The executor sees the result without a name prefix. Other eligible readers see the same message with the actor and a distinct, quieter treatment.

- [x] Exercise host and guest execution, self, other and multiple targets, observers, refusals and local languages. Do not duplicate success via target-side handlers or substitute dispatch for a confirmed result.

## Decision and coverage

The host knows who issued a shared command. It distributes the outcome
once, excluding an issuer who already has a direct response. Each reader
formats the same keys and target arguments locally. The native mirror
uses the rendered text. Local utilities, personal views, rule reads,
private item state, chat and administrative replies keep their audience.
Only successful shared actions reach observers. This supersedes the
earlier convention of adding a speaker to the issuer's own replies.

For remote healing, the host waits for a matching validated body report.
The owner sends revival and recovery details with that report. The
console includes them in the same line. A kill or refusal can acknowledge
the instruction without replacing the snapshot. Travel and native body
commands use per-owner confirmations tied to the current run and layer.
Only the issuer sees errors or an uncertain outcome after a timeout.

## Verification

The failing guest tests reproduced both the duplicate and the incorrect
speaker. Release built cleanly. The solution passed 9,002 functional
tests, 1,010 normative checks and format verification. The focused
tests cover a third reader, language changes, private refusals, replay,
supersession, wrong owners, stale layers, timeout and unbind. The final
fixture adjustments also built and passed their format check.

Two Direct IP sandboxes ran Acceptance build
`0.1.0+efa46c10fbc789b3789652c06dcfa4ab4827b85a-dirty`
with 61 verified files per client and 388 verified patch targets.
SHA-256 prefixes for plugin, adapter and runtime respectively were
30E6C11DF43C, 246852B2553D and EF50D4ADDF2C. Steam was unavailable
in these boxes. No Steam relay or network impairment was exercised.

| Repeatable case | Decisive observation |
| --- | --- |
| console-heal | The host healed a wounded member and revived a dead member. Bleeding stopped. The revival was part of the same result on both sides. |
| world-commands | A guest self-heal raised the number of confirmed heal lines by one per side. The host's group heal raised it by two more on each side. The Chinese guest and English host exchanged issuer and observer roles. The guest's native XP rose from 540 to 541.25 with both editors closed. Slash coagulation confirmed the owner action. |
| console-completion | Slash and native help showed no speaker. A native local log printed once. |
| chip-command | Host and member commands returned the confirmed chip state to the issuer without a speaker. |

A guest overlay capture showed the host's line in muted text and
the guest's own result in green. The three-reader check used the
simulated session. Over Direct IP, two clients exercised both roles.

The first world run reached the restored items with one scrap still
rolling at 0.205 units per second. Both clients later showed zero
speed for all four IDs at the same positions. The fixture now allows
up to 40 seconds for restored bodies only, retaining the original
identity, gravity, height and speed checks. A subsequent run inherited
the editor left open for visual inspection. The fixture now closes it
and checks the precondition before native input. The final run passed
through reconnect, Continue, the wall throw and both drill controls.
