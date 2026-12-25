# Make verification results useful in a fresh checkout

- Status: In progress
- Priority: High
- Opened 2026-12-25

A maintainer should be able to understand a decision, identify what was checked
and repeat the relevant test without access to the original machine. Keep
ordinary results on the ticket and preserve independently useful investigations.
Separate live dependencies and unresolved evidence from disposable output.

## Run sheet

- [x] Align the documentation rules, acceptance workflow, review and cleanup tools.
- [x] Consolidate historical records, preserve readings and limitations, and repair references.
- [x] Check missing and machine-local citations, including closed tickets and isolated filenames.
- [ ] Review old and current outputs across the project and recycle confirmed disposable items.
- [ ] Check the documentation, tools and remaining footprint before closing.

## Results

The source snapshot at `7b01a0f6f` contained 452 acceptance pages. Of those, 396 result
records now belong to 254 tickets. The 50 planning and batch pages and three separate
delivery checklists have been retired. Six comparisons retain their own methods and
observations across builds or scenarios. Older technical reviews remain available for
their mechanism analysis. The migration did not repeat historical game sessions.
A missing observation remains unverified.

To repeat the checks, build the solution and run `dotnet test CasualtiesUnknownOnline.slnx`.
`EvidenceReferenceGateTests` checks both closed and active records without relying on
ignored files. Documentation checks resolve links, registrations and translated pages.
The December 25 solution build completed with no warnings or errors. All 8,259 behaviour
tests and 948 normative cases passed. The format check returned zero with a workspace
load warning.
