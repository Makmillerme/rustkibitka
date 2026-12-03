#!/usr/bin/env bash
# Flatten plugins/** (per organizer/manifest.json) into carbon/plugins/*.cs
# Usage: bash deploy/plugin-organizer.sh [DEST_DIR]
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
PLUGINS_ROOT="${REPO_ROOT}/plugins"
MANIFEST="${PLUGINS_ROOT}/organizer/manifest.json"
DEST="${1:-${REPO_ROOT}/server/runtime/carbon/plugins}"

if [[ ! -f "${MANIFEST}" ]]; then
  echo "Missing manifest: ${MANIFEST}" >&2
  exit 1
fi

mkdir -p "${DEST}"

if ! command -v python3 >/dev/null 2>&1; then
  echo "python3 required to parse manifest.json" >&2
  exit 1
fi

mapfile -t ENTRIES < <(python3 - "${MANIFEST}" <<'PY'
import json, sys
with open(sys.argv[1], encoding="utf-8") as f:
    data = json.load(f)
for cat, files in data.get("categories", {}).items():
    for name in files or []:
        if name:
            print(f"{cat}\t{name}")
PY
)

copied=0
missing=()
declare -A EXPECTED=()

for line in "${ENTRIES[@]+"${ENTRIES[@]}"}"; do
  [[ -z "${line}" ]] && continue
  cat="${line%%$'\t'*}"
  file="${line#*$'\t'}"
  EXPECTED["${file}"]=1
  src="${PLUGINS_ROOT}/${cat}/${file}"
  dst="${DEST}/${file}"
  if [[ ! -f "${src}" ]]; then
    missing+=("${src}")
    continue
  fi
  # Skip identical content so Carbon does not see a new mtime and recompile EVERY plugin.
  if [[ -f "${dst}" ]] && cmp -s "${src}" "${dst}"; then
    echo "SKIP ${cat}/${file}"
    continue
  fi
  cp -f "${src}" "${dst}"
  echo "OK  ${cat}/${file}"
  copied=$((copied + 1))
done

if ((${#missing[@]} > 0)); then
  echo "Missing files listed in manifest:" >&2
  printf '  %s\n' "${missing[@]}" >&2
  exit 1
fi

DATA_ROOT="$(dirname "${DEST}")/data"
data_copied=0
for line in "${ENTRIES[@]+"${ENTRIES[@]}"}"; do
  [[ -z "${line}" ]] && continue
  cat="${line%%$'\t'*}"
  data_src="${PLUGINS_ROOT}/${cat}/data"
  [[ -d "${data_src}" ]] || continue
  while IFS= read -r -d '' f; do
    rel="${f#${data_src}/}"
    mkdir -p "${DATA_ROOT}/$(dirname "${rel}")"
    dst_data="${DATA_ROOT}/${rel}"
    if [[ -f "${dst_data}" ]] && cmp -s "${f}" "${dst_data}"; then
      continue
    fi
    cp -f "${f}" "${dst_data}"
    echo "OK  data/${rel}"
    data_copied=$((data_copied + 1))
  done < <(find "${data_src}" -type f -print0)
done

orphans=()
while IFS= read -r -d '' f; do
  rel="${f#${PLUGINS_ROOT}/}"
  case "${rel}" in
    organizer/*) continue ;;
  esac
  base="$(basename "${f}")"
  if [[ -z "${EXPECTED[${base}]+x}" ]]; then
    orphans+=("${rel}")
  fi
done < <(find "${PLUGINS_ROOT}" -type f -name '*.cs' -print0)

if ((${#orphans[@]} > 0)); then
  echo "WARNING: orphan .cs not in manifest:" >&2
  printf '  %s\n' "${orphans[@]}" >&2
fi

echo "Plugin Organizer: ${copied} plugin file(s) -> ${DEST}; ${data_copied} data file(s) -> ${DATA_ROOT}"
