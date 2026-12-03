# VPS Rust private / unlist (2026-12-03)

Facepunch method: keep `server.port` **28015** UDP open; block Steam **queryport** so the server leaves the public browser.

## Applied on `173.242.62.135`
- `server.queryport` already **28017** (`server.cfg` + systemd `RUST_QUERY_PORT`).
- UFW: removed `ALLOW 28017/udp`; added **`DENY 28017/udp`** (v4+v6) comment `Rust-query-hidden`.
- Left **`ALLOW 28015/udp`** (game) and site 80/443/SSH untouched. RCON stays `127.0.0.1:28016`.
- No Rust process restart required for the firewall change.

## Join
Direct only: `client.connect 173.242.62.135:28015` or `steam://connect/173.242.62.135:28015`.
Hidden connect (no console leak): `client.connecthidden 173.242.62.135:28015`.

## Not done (true admit-list)
Vanilla has no `server.password`. Whitelist plugin / `server.maxplayers 0` + `skipqueueid` not enabled — anyone who knows IP:28015 can still attempt join until that is added.

## Ops note
Do not re-`ufw allow 28017` on redeploy.