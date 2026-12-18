#!/usr/bin/env bash
# Builds dist/probe/openhub-probe.exe (self-contained single file) and runs it on Windows. The probe is read-only.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/env.sh
dotnet publish src/OpenHub.Probe -c Release -r win-x64 --self-contained \
  -p:PublishSingleFile=true -p:DebugType=none -o dist/probe
./dist/probe/openhub-probe.exe
