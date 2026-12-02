# VPS Rust deploy

- Host: 173.242.62.135, live `/opt/rustkibitka`, clone `/opt/rustkibitka-src` (created 2026-12-02 via HTTPS clone of Makmillerme/rustkibitka).
- Update: `bash /opt/rustkibitka-src/deploy/vps-update.sh` (pull + organizer; no auto game restart).
- 2026-12-02: pushed main to 49394d0, ran vps-update, removed leftover Farm*.cs duplicates. rustkibitka.service was inactive (stopped since 2026-11-28); not restarted without ask.
- Do not touch `/srv/mtruck` or Docker.
