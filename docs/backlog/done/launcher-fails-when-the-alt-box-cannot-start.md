# Starting all requested clients within one deadline

- Status: Done on 2026-11-08. The post-reboot elevation prompt was outside the automated check.
- Priority: Low
- Category: Acceptance tooling and launcher

## Original failure

On October 26, 2026, the host and first guest could be ready while a slow
Steam startup in the second sandbox caused repeated game launches. A
three-client scenario needs the third endpoint. Making it optional would
have hidden the failure. The launcher needed to start all requested
clients together, report readiness separately and identify any failure.

## Launcher changes on 2026-10-26

These findings describe the PowerShell launcher used for that check.
For the current host tool, see the [acceptance workflow](../../acceptance/workflow.md).

1. **It started sequentially.** Host, wait up to 300 s, guest, wait, alt, wait — the launch cost the SUM of the three, so one slow box made the whole
   run look dead. All three now start in one pass (`Start-ClientProcess` per client, no waiting inside it: Steam start, game start, return).
2. **Every readiness poll spawned a powershell.** `Test-Endpoint` ran `drive-in-process.ps1 -Action ping` through a new `powershell` process, every
   three seconds, per client. Readiness is now a **TCP connect** to the driver port (`Test-Port`, a 400 ms budget), and the plug-in is confirmed with
   ONE `ping` per client afterwards.
3. **Waiting was one loop, not three.** `Wait-Endpoints` polls every listed client in a single 250 ms loop against one deadline
   (`-ReadyTimeoutSeconds`, default 300), so the slowest box decides the launch and the others are reported as they answer.
4. **Sleeps that were graces are now poll intervals.** The 5 s Steam poll, the 10 s restart pauses and the 3 s join poll are 250-500 ms polls; there is
   no fixed grace left in the path (the only remaining `SteamGraceSeconds` use is the "steam did not settle" report).
5. **A box whose game died before answering gets ONE restart**, decided in the wait loop (`Restart-BoxGame`), instead of the old fixed-look retries.
6. **`SbieSvc` is checked before any box starts.** After a machine restart the service is stopped; an unelevated `Start.exe` cannot start it, so the
   sandbox initialization failed without an elevation prompt and processes inside the sandbox reported errors.
   `Ensure-SandboxService` starts the service once with `-Verb RunAs`, waits for `Running` and never elevates again.

## Judged (2026-10-26, `batch-launcher-fix2`)

With the host and the primary guest already up and the alternate guest down:

```
19:04:39 host already running (reused)
19:04:40 guest already running (reused)
19:04:40 alt started
19:04:40 host endpoint up
19:04:40 guest endpoint up
19:04:49 alt endpoint up
19:04:54 all three up
```

**16 seconds end to end, exit 0** — reuse of two clients, a cold alt start, and the three endpoints, with no grace periods. The old path could not do this
in under a minute even when everything was healthy, and one slow box turned it into a failure.

| Row | The check | State |
|---|---|---|
| 1 | All three clients start together and answer within one deadline, and the launch is reported as each one answers | **judged** by the 16 s run above |
| 2 | A readiness poll costs no process spawn (the old path spawned a powershell per poll) | **judged by construction**: `Test-Port` is a socket connect; the only spawn is one `ping` per client after its port answers |
| 3 | After a machine restart, the launcher starts `SbieSvc` elevated once and proceeds | **read 2026-11-08**: `Ensure-SandboxService` checks `Get-Service SbieSvc`, starts it with one `-Verb RunAs`, waits for `Running`, and fails with a sentence when elevation is refused (exercised against a fake stopped service: `SbieSvc is not running; starting it elevated (a UAC prompt is expected)` then `FAIL: elevation was refused or failed…`); the actual post-reboot elevation prompt remained untested |
| 4 | The join half of the launcher (create lobby, join two, start the run, all three in world) still works | **judged 2026-10-26** by a cold run (`batch-launcher-full`): host/guest/alt started `19:06:48-50`, endpoints up `19:06:56-58`, `all three up 19:07:02`, lobby `19:07:04`, both guests joined `19:07:08-09`, `all in world: True 19:07:13` — **25 s end to end, exit 0** |

## Closure on 2026-11-08

Rows 1, 2 and 4 passed their October checks. Row 3 covered service detection
and elevation refusal in the launcher. The operating system prompt after a
reboot was not exercised.
