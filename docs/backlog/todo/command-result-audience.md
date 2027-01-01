# Command feedback

- Status: Todo
- Priority: High
- Playtest 2027-01-01 · Case 14

## Design

Deliver one result per reader with clear attribution for observers.

See [`docs/design/mechanics/console.md`](../../design/mechanics/console.md).

## Run sheet

- [ ] A self-heal can produce both a target notification and a dispatch echo. Audit immediate, remote and deferred results across the framework. Report the actual outcome once. The executor sees the result without a name prefix. Other eligible readers see the same message with the actor and a distinct, quieter treatment.

- [ ] Exercise host and guest execution, self, other and multiple targets, observers, refusals and local languages. Do not duplicate success via target-side handlers or substitute dispatch for a confirmed result.
