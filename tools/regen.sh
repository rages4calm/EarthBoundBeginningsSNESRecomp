#!/usr/bin/env sh
# Regenerate one edition's C using its verified project recipe: tools/regen.sh [--edition redux] [toolkit options]
# generate.toml in recomp/ (or recomp-redux/) selects the ROM identity and the output folder.
set -eu
ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
ENGINE=${SNESRECOMP_ROOT:-$ROOT/snesrecomp}
[ -f "$ENGINE/tools/regen_project.sh" ] || {
  echo "snesrecomp is not initialized; run git submodule update --init --recursive" >&2
  exit 1
}
[ "${1:-}" = --edition ] && { EBBR_EDITION=$2; shift 2; }
case "${EBBR_EDITION:-ebbr}" in
  ebbr) CFG=recomp;;
  redux) CFG=recomp-redux;;
  *) echo "unknown edition $EBBR_EDITION: ebbr or redux" >&2; exit 1;;
esac
exec sh "$ENGINE/tools/regen_project.sh" --project-root "$ROOT" --cfg-dir "$CFG" "$@"
