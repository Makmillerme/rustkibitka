#!/usr/bin/env bash
# Overlay Carbon Linux Release on the Rust game root. Stop the service first if it exists.
set -euo pipefail

INSTALL_ROOT="${INSTALL_ROOT:-/opt/rustkibitka}"
CARBON_URL="${CARBON_URL:-https://github.com/CarbonCommunity/Carbon/releases/download/production_build/Carbon.Linux.Release.tar.gz}"

if [[ "$(id -u)" -ne 0 ]]; then
  echo "Run as root." >&2
  exit 1
fi

if [[ ! -x "${INSTALL_ROOT}/RustDedicated" ]]; then
  echo "RustDedicated not found in ${INSTALL_ROOT}. Run install-steamcmd.sh first." >&2
  exit 1
fi

if systemctl is-active --quiet rustkibitka.service 2>/dev/null; then
  systemctl stop rustkibitka.service
fi

tmp="$(mktemp)"
curl -fL -o "${tmp}" "${CARBON_URL}"
tar -xzf "${tmp}" -C "${INSTALL_ROOT}"
rm -f "${tmp}"

mkdir -p "${INSTALL_ROOT}/carbon/logs"
chmod +x "${INSTALL_ROOT}/carbon.sh"
chown -R rustkibitka:rustkibitka "${INSTALL_ROOT}/carbon" "${INSTALL_ROOT}/carbon.sh" "${INSTALL_ROOT}/libdoorstop.so" 2>/dev/null || true

echo "[FarmKibitka] Carbon installed. systemd ExecStart must use carbon.sh (see systemd/rustkibitka.service)."
