# Review and delivery

[Documentation](../README.md) > [Contributing](README.md) > Review and delivery

---

## Review a change

Start with the player-visible result or the maintainer's task. Inspect the
entry points that share the changed behavior, then review the diff for
scope, ownership, compatibility and machine-specific data.

Run the checks that cover the changed behavior. Use
[Build, test and deploy](build-and-test.md) for the solution commands. When
verification needs the actual game, run the relevant
[acceptance scenarios](../../acceptance/workflow.md) and cite the build and
measured results in the ticket. Record missing capabilities or evidence so
a later maintainer can resume from the same point.

## Record the change

Keep shared decisions with their design or architecture. Keep investigation
and acceptance evidence with the ticket or the evidence it links to. Follow
[Conventional Commits](https://www.conventionalcommits.org/) for a revision
that is ready to record. Review staged files and the message for credentials,
local paths, account or host names and raw machine readings.

## Related reading

- [Build, test and deploy](build-and-test.md)
- [Gates and rules](gates-and-rules.md)
- [Writing documentation](documentation-standard.md)

---

[Documentation](../README.md) > [Contributing](README.md) > Review and delivery
