#!/usr/bin/env bash
# Pull rustkibitka from GitHub and sync plugins/lang (and unit if changed) into the live Carbon tree.
# Usage (on VPS as root): bash /opt/rustkibitka-src/deploy/vps-update.sh
# One-time: clone to /opt/rustkibitka-src with a read-only deploy key, then run this after each push.
set -euo pipefail

SRC="${RUSTKIBITKA_SRC:-/opt/rustkibitka-src}"
LIVE="${RUSTKIBITKA_LIVE:-/opt/rustkibitka}"
BRANCH="${RUSTKIBITKA_BRANCH:-main}"
OWNER="${RUSTKIBITKA_OWNER:-rustkibitka}"

if [[ "$(id -u)" -ne 0 ]]; then
  echo "Run as root" >&2
  exit 1
fi

if [[ ! -d "${SRC}/.git" ]]; then
  echo "Missing git clone at ${SRC}" >&2
  echo "Example: git clone git@github.com:Makmillerme/rustkibitka.git ${SRC}" >&2
  exit 1
fi

if [[ ! -d "${LIVE}/carbon/plugins" ]]; then
  echo "Live Carbon plugins dir missing: ${LIVE}/carbon/plugins" >&2
  exit 1
fi

echo "==> git pull --ff-only (${BRANCH}) in ${SRC}"
git -C "${SRC}" fetch origin
git -C "${SRC}" checkout "${BRANCH}"
git -C "${SRC}" pull --ff-only origin "${BRANCH}"

echo "==> Plugin Organizer flatten -> ${LIVE}/carbon/plugins"
bash "${SRC}/deploy/plugin-organizer.sh" "${LIVE}/carbon/plugins"
chown -R "${OWNER}:${OWNER}" "${LIVE}/carbon/plugins"

if [[ -d "${SRC}/deploy/lang/uk" ]]; then
  echo "==> sync deploy/lang/uk"
  mkdir -p "${LIVE}/carbon/lang/uk"
  rsync -a "${SRC}/deploy/lang/uk/" "${LIVE}/carbon/lang/uk/"
  chown -R "${OWNER}:${OWNER}" "${LIVE}/carbon/lang"
fi

UNIT_SRC="${SRC}/deploy/rustkibitka.service"
UNIT_DST="/etc/systemd/system/rustkibitka.service"
if [[ -f "${UNIT_SRC}" ]]; then
  if ! cmp -s "${UNIT_SRC}" "${UNIT_DST}" 2>/dev/null; then
    echo "==> systemd unit changed — installing (daemon-reload only; no game restart)"
    install -m 644 "${UNIT_SRC}" "${UNIT_DST}"
    systemctl daemon-reload
    echo "Unit updated. Restart when ready: systemctl restart rustkibitka"
  else
    echo "==> systemd unit unchanged"
  fi
fi

echo "==> Carbon will hot-compile changed .cs on next tick"
echo "Done. HEAD=$(git -C "${SRC}" rev-parse --short HEAD)"
