#!/usr/bin/env bash
# Install SteamCMD + Rust Dedicated under /opt/rustkibitka.
# READ THIS before running on the shared VPS — does not touch /srv/mtruck.
set -euo pipefail

INSTALL_ROOT="${INSTALL_ROOT:-/opt/rustkibitka}"
STEAMCMD_DIR="${INSTALL_ROOT}/steamcmd"
GAME_DIR="${INSTALL_ROOT}"
APP_ID=258550

if [[ "$(id -u)" -ne 0 ]]; then
  echo "Run as root (creates user rustkibitka and ${INSTALL_ROOT})." >&2
  exit 1
fi

echo "[FarmKibitka] install root: ${INSTALL_ROOT}"
id -u rustkibitka >/dev/null 2>&1 || useradd --system --home "${INSTALL_ROOT}" --shell /usr/sbin/nologin rustkibitka

mkdir -p "${STEAMCMD_DIR}" "${GAME_DIR}"
chown -R rustkibitka:rustkibitka "${INSTALL_ROOT}"

if [[ ! -x "${STEAMCMD_DIR}/steamcmd.sh" ]]; then
  apt-get update
  apt-get install -y ca-certificates curl lib32gcc-s1
  curl -fsSL "https://steamcdn-a.akamaihd.net/client/installer/steamcmd_linux.tar.gz" \
    | tar -xz -C "${STEAMCMD_DIR}"
  chown -R rustkibitka:rustkibitka "${STEAMCMD_DIR}"
fi

sudo -u rustkibitka "${STEAMCMD_DIR}/steamcmd.sh" \
  +force_install_dir "${GAME_DIR}" \
  +login anonymous \
  +app_update "${APP_ID}" validate \
  +quit

echo "[FarmKibitka] Steam app ${APP_ID} installed/updated in ${GAME_DIR}"
echo "Next: deploy/install-carbon.sh"
