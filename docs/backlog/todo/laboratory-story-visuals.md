# Story presentation

- Status: Todo
- Priority: Medium
- Playtest 2027-01-01 · Cases 48, 50, 52

## Design

Restore body tint, alert lighting and appropriate nameplate visibility.

See [`docs/design/surfaces/world-overlays.md`](../../design/surfaces/world-overlays.md).

## Run sheet

- [ ] **48** — Trace a host turning solid grey during scientist dialogue and recovering after the scientist dies. Check both viewpoints and distinguish native tint or lighting from stale character rendering.

- [ ] **50** — Compare the native laboratory alert background with the red ceiling lights after attacking the scientist. Match intended danger lighting through escape, including reset.

- [ ] **52** — Inspect visible player names during the final escape and audit other story sequences. Hide inappropriate overlays during story playback and restore them reliably on completion or interruption.
