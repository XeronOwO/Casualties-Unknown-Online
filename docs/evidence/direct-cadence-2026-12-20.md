# Direct session cadence capture (2026-12-20)

This capture checks the phase-locked player-state schedule in an isolated,
two-client IP-direct sandbox. It is loopback evidence, not a measurement of a
real LAN or the friend's earlier session.

## Cause and change

`EntitySyncService.Update` previously set each next deadline to the current
late frame plus the adaptive interval. Frame quantization therefore accumulated
drift. `PeriodicSendSchedule` now advances from the prior deadline, skips
missed periods without a catch-up burst, and safely handles `Environment.TickCount`
wrap. Rate-policy queries remain limited to actual sends rather than every game
frame.

## Measurements

The installed sandbox build was `0.1.0+5cb30649005a7fcc44ec8c8cd80fe04c4e35cf51-dirty`.
`tools/acceptance/recipes/stream-cadence.cs` sampled accepted remote player
states and read the effective rate once per second.

| Scenario | Host samples | Guest samples | Mean interval | P95 interval | Effective rate |
|---|---:|---:|---:|---:|---:|
| Stable, no deliberate movement or fluid load (repeat) | 281 / 14.014 s | 280 / 14.007 s | 49.95 / 50.01 ms | 67 / 68 ms | 20 Hz throughout |
| Guest alternated movement while host emitted a small fluid patch repeatedly | 280 / 14.010 s | 280 / 14.013 s | 50.00 / 50.03 ms | 71 / 68 ms | 20 Hz throughout |

The mixed-load guest received 142 fluid-region updates in 14.013 seconds;
inter-arrival mean was 99 ms, P50 108 ms and P95 122 ms. The recipe records
the summed `Cells` array lengths (38,016 bytes), not the complete encoded wire
size. This is a deliberately small fluid patch and does not establish large
burst behavior.

One earlier 14-second idle capture yielded 268 host and 264 guest state events
(about 19.1 and 18.8 Hz; P95 70 and 76 ms), while its per-second effective-rate
samples stayed at 20 Hz. A repeat and the mixed-load run returned to about
20 Hz. This short-run variance is retained rather than presented as a guaranteed
real-network result.

The previous unanchored scheduler measured about 15.6 and 15.8 Hz in the same
sandbox fixture when configured for 20 Hz. The paired captures above show the
corrected scheduler meeting the configured rate in repeated runs. No outbound
queue exists in `PacketSender`: it calls the transport synchronously, so there
is no separate queue-delay metric to report. Receiver inter-arrival times are
the measured end-to-end signal here.

## Per-recipient delivery, 2026-12-25

`direct-cadence` passed in an isolated IP pair on
`0.1.0+1013443c7d5d144d96ceb68b5f44308acadd34c4-dirty`. Deployment verified 54 files.
Both adapters verified 366 patches and had SHA-256
`CCE9254A096BFFDA73D1F117DCA981F047AE86F569AA4588BF004BB058869A4F`.
The case took 95.6 s with zero errors or warnings on either client.

### Method

Each client switched its own in-memory limit through 10, 20, 30 and 60 Hz for each
load, then restored the original value. Each window lasted about 5.2 s. The first
entry probe waited for the pair to regain its base rate, bounded at 25 s. The
effective player rates sampled every half second equalled the selected limit in
all 16 windows. Rates below are observed accepted player-state intervals
`(events - 1) / seconds from first to last`. Windows start on each client's own
frame. Packets in transit across a rate change can raise or lower a short
window's measured rate. In particular the first small-patch window followed 60 Hz.

An initial free walk travelled 16.89 units, then hit terrain. The repeat uses a
controlled horizontal oscillation of ±2.25 units on the guest so all four rates
cross viewport boundaries. This measures recentering cost. It cannot establish
the feel of walking. The host then alternated accessible cells in 5×4 and 44×30
rectangles at least 80 ms apart. Small windows wrote 944–976 cells and large
windows wrote 54,162–55,080, including repeated writes. The world continued
to simulate between windows. The instrumentation also decodes received stream
headers, so frame gaps include its cost.

### Arrivals and frame spacing

Pairs are host / guest. Gap columns are 95th percentiles in ms. Shifts count
successive full-sized rectangles with a changed origin at the guest.

| Load | Limit | Player Hz | Player gap | Frame gap | Fluid arrivals | Fluid gap | Shifts |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Idle | 10 | 10.1 / 10.0 | 115 / 119 | 8 / 11 | 5 | 1006 | 0 |
| Idle | 20 | 19.4 / 19.1 | 68 / 68 | 9 / 11 | 5 | 1002 | 0 |
| Idle | 30 | 29.2 / 29.1 | 54 / 48 | 10 / 12 | 6 | 1008 | 0 |
| Idle | 60 | 55.9 / 56.8 | 33 / 31 | 10 / 12 | 5 | 1009 | 0 |
| Move | 10 | 10.1 / 10.0 | 129 / 120 | 10 / 12 | 41 | 209 | 35 |
| Move | 20 | 19.4 / 19.7 | 66 / 69 | 10 / 12 | 46 | 255 | 41 |
| Move | 30 | 28.3 / 28.5 | 50 / 48 | 11 / 13 | 47 | 240 | 43 |
| Move | 60 | 56.6 / 57.1 | 32 / 29 | 11 / 13 | 51 | 245 | 45 |
| Small | 10 | 11.0 / 10.0 | 199 / 124 | 11 / 12 | 50 | 137 | 0 |
| Small | 20 | 19.0 / 19.6 | 71 / 68 | 10 / 12 | 89 | 107 | 0 |
| Small | 30 | 29.1 / 28.4 | 49 / 50 | 10 / 13 | 122 | 86 | 0 |
| Small | 60 | 55.8 / 56.3 | 33 / 30 | 11 / 14 | 168 | 72 | 0 |
| Large | 10 | 10.0 / 9.8 | 126 / 122 | 11 / 15 | 56 | 121 | 0 |
| Large | 20 | 19.2 / 19.0 | 72 / 70 | 11 / 14 | 89 | 102 | 0 |
| Large | 30 | 27.6 / 28.3 | 53 / 55 | 13 / 16 | 120 | 96 | 0 |
| Large | 60 | 55.9 / 56.3 | 32 / 32 | 13 / 16 | 169 | 73 | 0 |

### Encoded traffic

Each `count/bytes` is the complete CUO transport payload including the message tag.
Player columns name the receiver. Enemy, item motion and periodic item snapshots
are guest receipts. The host counts diffs and full regions at send time because
the optional full-viewport classification is local metadata. The guest counts
every received grid frame. Window boundaries can differ by a frame or more.

| Load | Limit | Host player | Guest player | Enemy | Item motion | Item snapshot | Diff sent | Full sent | Grid bytes received |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Idle | 10 | 53/5077 | 53/4257 | 53/27669 | 53/59999 | 0/0 | 0/0 | 5/580 | 580 |
| Idle | 20 | 101/9797 | 99/8019 | 99/29421 | 99/54207 | 1/30343 | 0/0 | 5/580 | 580 |
| Idle | 30 | 151/14647 | 151/12231 | 151/61009 | 151/58310 | 1/30328 | 0/0 | 6/696 | 696 |
| Idle | 60 | 291/28227 | 295/23895 | 295/60547 | 295/71768 | 1/30328 | 0/0 | 5/580 | 580 |
| Move | 10 | 53/5141 | 52/4212 | 52/31664 | 50/47693 | 1/30328 | 0/0 | 40/4640 | 4756 |
| Move | 20 | 98/9996 | 103/8343 | 103/48609 | 11/53472 | 2/60656 | 0/0 | 46/5336 | 5336 |
| Move | 30 | 148/15076 | 149/12069 | 149/43959 | 5/44310 | 1/30328 | 0/0 | 47/5485 | 5486 |
| Move | 60 | 294/30053 | 292/23652 | 292/66928 | 5/44310 | 1/30328 | 0/0 | 51/5967 | 5874 |
| Small | 10 | 57/5814 | 53/4293 | 53/35353 | 5/44310 | 1/30328 | 44/4077 | 6/1271 | 5341 |
| Small | 20 | 99/10098 | 99/8019 | 99/29775 | 5/44305 | 1/30323 | 85/11002 | 5/1471 | 12456 |
| Small | 30 | 152/15504 | 148/11988 | 148/45760 | 6/53142 | 1/30323 | 117/12656 | 5/1607 | 14263 |
| Small | 60 | 289/29478 | 293/23733 | 293/62189 | 5/44285 | 1/30323 | 162/11770 | 6/1969 | 13739 |
| Large | 10 | 52/5304 | 51/4131 | 51/26007 | 5/44285 | 1/30323 | 51/103179 | 5/12324 | 115503 |
| Large | 20 | 100/10200 | 99/8019 | 99/25433 | 5/44305 | 1/30323 | 84/133260 | 5/11179 | 144439 |
| Large | 30 | 144/14688 | 148/11988 | 148/47346 | 6/53172 | 1/30323 | 115/145652 | 5/10669 | 156321 |
| Large | 60 | 291/29682 | 292/23652 | 292/28187 | 5/44310 | 1/30323 | 164/160860 | 5/10889 | 171749 |

All 822 diffs (582,456 bytes) and 247 full regions (75,243 bytes) totalled
1,069 arrivals and 657,699 bytes. No fluid send failed. The guest sent no grid.
At 20 Hz a moving viewport used 46 full regions against five at rest. The large
patch cost 144,439 received grid bytes against 12,456 for the small patch.
At 60 Hz the large patch used 171,749 bytes and the guest saw 56.3 player
updates per second. These observations support a configurable ceiling with
a 20 Hz default. They do not establish a universal optimal rate or isolate a
cause for a frame hitch.

### Policy and limits

The first run saw a loading round trip of about 1.13 s influence the long
average after fresh probes returned to single-digit ms. Scheduling now uses the
latest two completed round trips and eight resolved probe outcomes. Diagnostics
keep their longer history. Only outgoing byte rates and failed sends are
directional. A round trip can reflect pressure on either leg.

Focused tests cover independent sender limits while connected (10/60 to 30/10),
file persistence, the slow and healthy recipients of one sender, fractional
periods, stalls, wrap and recovery. A slow receiver retains its own enemy and
item history. Periodic reconciliation and reliable actions keep separate timing.

The fixture measures local IP delivery. It cannot isolate native simulation
cost or establish performance over Steam or the original IP route. If a hitch
recurs, compare the affected action and frame timing with both clients'
traffic over the same interval.

## Reading a remote session

The [log export](../en/reference/logs.md#share-network-measurements) reads
the existing CUO log without enabling a new recording mode. The matching
[Chinese instructions](../zh/reference/logs.md#分享网络测量结果) describe the
same fields. In `stride` on build `eb6678331`, the logs yielded seven host windows
and six guest windows. Their first reports and collection boundaries differ.
The difference in counts does not measure lost packets.

### Original IP session

Both clients ran `17facf967` on December 20, before the scheduling change.
Each logged 347 windows of about ten seconds and zero failed sends. For
each receiver, keep windows that list incoming `PlayerStateStream` in the
payload ranking. Sort by total bytes received across all families. Compare
the 83 lowest and 83 highest windows on each side. Counts below are medians
of incoming player messages per window.

| Receiver | Listed windows | All listed | Lowest 83 | Highest 83 |
| --- | ---: | ---: | ---: | ---: |
| Host | 334 | 144 | 122 | 158 |
| Guest | 333 | 143 | 127 | 152 |

The guest received 138 player messages in its busiest window. Of 1,147,658
bytes, limb events accounted for 943,203 and fluid regions for 7,112.
Both receivers saw more player messages at the median in the busier group.
Total bytes include the player messages themselves, the workload varied,
and a ten-second count can hide a brief stall. These data cannot identify
the cause of a hitch or rule out jitter or packet loss.

The receiver logs fluid regions together. The sender can also distinguish
full regions from changes. A payload can appear in both lists. Never add
the rankings together or infer zero volume when a family drops out of a
ranking. The optional timing line measures the CUO update pump. Individual
delivery and rendering intervals require separate measurements.
