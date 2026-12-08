#!/usr/bin/env bash
# SPDX-License-Identifier: MIT
# Copyright (c) 2026 Cristian Antonioli (crisim)
#
# Build the ArubaSignService plugin release archive in the host plugin layout.
#
# Usage:
#   scripts/package-release.sh <version> [output-dir]
#
# Default output: artifacts/release/<version>/assets
# The archive contains plugins/<plugin-id>/<plugin>.dll plus README and LICENSE.

set -euo pipefail

VERSION="${1:?usage: $0 <version> [output-dir]}"
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="${2:-${ROOT}/artifacts/release/${VERSION}}"
# Resolve a relative output dir against the invocation directory: archive paths are
# consumed from subshells, where a relative path would point nowhere (zip fails
# with "Could not create output file", exit 15).
case "${OUT}" in
  /*) ;;
  *) OUT="$(pwd)/${OUT#./}" ;;
esac
ASSETS="${OUT}/assets"
WORK="${OUT}/work"
PLUGIN_ID="aruba-sign"
PLUGIN_DLL="P7mLinuxToolbox.Plugin.Aruba"

rm -rf "${ASSETS}" "${WORK}"
mkdir -p "${ASSETS}" "${WORK}/${PLUGIN_ID}/plugins/${PLUGIN_ID}"
cd "${ROOT}"

echo ">>> build ${PLUGIN_DLL} ${VERSION}"
dotnet build src/P7mLinuxToolbox.Plugin.Aruba/P7mLinuxToolbox.Plugin.Aruba.csproj \
    -c Release -p:Version="${VERSION}" --nologo >/dev/null

BIN="src/P7mLinuxToolbox.Plugin.Aruba/bin/Release/net10.0"
STAGE="${WORK}/${PLUGIN_ID}"
cp "${BIN}/${PLUGIN_DLL}.dll" "${STAGE}/plugins/${PLUGIN_ID}/"
[[ -f "${BIN}/${PLUGIN_DLL}.pdb" ]] && cp "${BIN}/${PLUGIN_DLL}.pdb" "${STAGE}/plugins/${PLUGIN_ID}/"
if [[ -d "${BIN}/locale" ]]; then
  mkdir -p "${STAGE}/plugins/${PLUGIN_ID}/locale"
  cp "${BIN}/locale/"*.json "${STAGE}/plugins/${PLUGIN_ID}/locale/"
fi

cp README.md LICENSE "${STAGE}/"

ARCHIVE="${ASSETS}/${PLUGIN_DLL}-${VERSION}.zip"
(cd "${STAGE}" && zip -qr "${ARCHIVE}" .)

(cd "${ASSETS}" && sha256sum "${ARCHIVE##*/}" > SHA256SUMS.txt)

echo
echo "Release assets in ${ASSETS}:"
ls -lh "${ASSETS}"
