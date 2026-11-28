# Local friend access (no Tailscale)

2026-11-27: User asked to remove Tailscale and related tooling.

Removed:
- Tailscale app uninstalled via winget
- `deploy/local-friend-vpn.ps1`, `deploy/local-friend-firewall-admin.ps1`

Kept (rewritten):
- `docs/local-friend-access.md` — LAN or router port forward only
- backlog note: Tailscale cancelled for Rust Steam auth reasons

Friends: same Wi-Fi → `client.connect <LAN-IP>:28015`; remote → UDP 28015 port forward.