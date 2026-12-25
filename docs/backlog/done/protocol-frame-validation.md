# Protocol frame envelope validation

- Status: Done
- Priority: High
- Category: Protocol / reliability / robustness
- Source: Loomi architecture review (2026-09-04)

Landed a unified `ProtocolFrameValidator` in front of `KernelProtocolService.HandleFrame`.
It validates exactly one envelope + kind match, payload discriminator, transport
sender consistency, checkpoint metadata, and collection bounds. Unknown
presentation payloads remain non-fatal.

Tests: `ProtocolFrameValidatorTests` (22) plus malformed/forged-frame integration
cases in `KernelProtocolServiceTests`; full suite green.

## Verification by build

- **2026-09-27, offline check on `a23a43b1`**. Checks included `ProtocolFrameValidatorTests`, `KernelProtocolServiceTests`. Cases — 8 passed.
