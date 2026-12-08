#!/bin/bash
set -e
DIR="$(cd "$(dirname "$0")" && pwd)"
chmod +x "$DIR/build_mac.sh"
"$DIR/build_mac.sh"
open "$DIR/dist/DesktopSnow.app"
