## Branding
- Hostname: **Hazyava Rust**
- Description: Farm Kibitka - local test
- Logo: https://files.catbox.moe/hfy2t1.jpg (256)
- Header: https://files.catbox.moe/k94k6m.jpg (1024x512)
- Source: `Газований виживальник HAZYAVA RUST.png` → `branding/`
- Persisted: `.env.local`, `server.cfg`, `deploy/local-start.ps1`

## Query port
- Local: `server.port 28015`, `server.queryport 28017` (MUST differ).
- Same port caused placeholder UI.

## Localhost SESSION UI limitation (2026-11-28)
- Even with correct hostname/logo/header/queryport, the in-game **СЕСІЯ** tab still shows Facepunch placeholders: **Development Server**, Lorem ipsum, 0/0 players when connecting via `client.connect 127.0.0.1`.
- Server itself is fine (RCON shows Hazyava Rust; player can join).
- Likely: Steam A2S / browser metadata not feeding the new menu for pure localhost direct-connect.
- **Follow-up tomorrow:** verify via public IP / favorites / non-loopback connect, or Facepunch local-query quirks; confirm images load when query works.

## RCON PS quoting
Use `server.hostname \"Hazyava Rust\"` as one argv element.