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

## Limits

The fixture verifies scheduling and receiving in a local IP-direct pair only.
It does not reproduce a remote LAN, Steam P2P, pathological loss or jitter, a
large fluid/scene burst, or native fluid simulation timing. Report 8 remains
open until burst-size comparison and real-session observations are available.
