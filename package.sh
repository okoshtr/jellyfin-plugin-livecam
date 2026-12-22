#!/usr/bin/env bash
# Builds, tests and creates dist/LiveCam_<version>.zip.
set -euo pipefail
cd "$(dirname "$0")"
./build.sh
python3 scripts/package.py
