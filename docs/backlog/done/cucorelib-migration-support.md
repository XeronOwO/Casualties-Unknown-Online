# CUCoreLib migration support

- Status: Done — accepted 2026-10-12 in batch `20261012-c`: every row passes, all twenty-four matrix rows grounded in the
  seam each names.
- Priority: Medium
- Category: Mod ecosystem / migration
- Source: external project — `https://github.com/jimmyking9999999/CUCoreLib` (based on KrokMP)

## What it is

The CUO-side seams a KrokMP-derived library needs in order to migrate: content, status, moodle, item, building, tile,
structure, runtime, world-gen, visual and a migration base. Each seam is one matrix row, and the row names the seam it is
grounded in rather than a promised surface.

This is code-complete on the CUO side. The matrix's remaining items are future or non-goal, not open implementation work
inside this ticket.

## Evidence

`docs/evidence/selfchecks/mod-api/*` (one self-check per seam) and
[recorded checks](#verification-by-build). The row-by-row matrix detail this ticket used to
carry is in its git history (`git log --follow -p`).

## Verification by build

- **2026-10-12, offline check on `3bacc6fc`**. Checks included `ModDiscoveryTests`, `ModHandshakeTests`, `ModLifecycleTests`, `ModCommandTests`, `ModMessageTests`. Cases — 24 passed.
