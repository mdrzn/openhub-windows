#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/env.sh
for target in App Cli; do
  dotnet publish "src/OpenHub.$target" -c Release -r win-x64 --self-contained \
    -p:PublishSingleFile=true -p:DebugType=none -o "dist/preview-0.16.1/${target,,}" "$@"
done
