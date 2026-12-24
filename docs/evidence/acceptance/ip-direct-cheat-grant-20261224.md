# IP-direct host cheat grant and reconnect whitelist

- Date: 2026-12-24
- Commit: `18c7bc3b26a1dacfac2216d4a88524750add9de9`
- Build: `0.1.0+18c7bc3b26a1dacfac2216d4a88524750add9de9`
- Acceptance directory: `.acceptance/direct-identity-5c-ip-offline-pair-20261224-1000z`
- Pair: isolated IP-direct host in the Steam2 sandbox and guest in the Steam3 sandbox. The launch record reports 54
  verified plugin files on each client. The recorded process IDs were host `36984` and guest `12988`. Both game
  instances were subsequently closed through the Acceptance driver.

## Result

The host's Admin → Members row showed the verified guest as handshaken and displayed both the current-session cheat
grant and the reconnect whitelist. The available actions were **Revoke cheat permission** and **Remove from whitelist**.
After the guest left and rejoined with the same IP-direct identity, both states were still present. The guest's Admin
view showed the two members and connection status without host member-management buttons.

This is a pass for the tested IP-direct grant, whitelist persistence and operator-only UI path. It does not verify
Steam grant/revoke, the global member-cheat switch being off, an unverified member's controls, long names, English
localization, or a live refusal of an ungranted command.

## Screenshots

- Host member row after reconnect: `.acceptance/direct-identity-5c-ip-offline-pair-20261224-1000z/frames/admin-host-members.png`
- Guest member view: `.acceptance/direct-identity-5c-ip-offline-pair-20261224-1000z/frames/admin-guest-members.png`
- Additional Admin-page context: `frames/admin-host.png` and `frames/admin-guest.png` in the same directory.

The available screenshots show the Chinese UI. They are visual evidence for the listed visible state only.

## Capture limitation

The host roster was scrolled once using the Acceptance `host input` action. That helper can force the game window to
the foreground and send input, so this was an avoidable focus-affecting step. It was used on the isolated sandbox game
window, and the screenshots still show the resulting member rows, but this run does not establish a background-safe
scroll/capture path. Future inspection should use the process-bound Acceptance driver and non-activating window
capture, without `host input`.
