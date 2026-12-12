#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
VERSION="${1:-v2.1.0}"
ARTIFACTS_DIR="$ROOT_DIR/artifacts"
STAGE_DIR="/tmp/trpz-stage-$VERSION"
ARCHIVE_NAME="energy-accounting-$VERSION.zip"
ARCHIVE_PATH="$ARTIFACTS_DIR/$ARCHIVE_NAME"
SHA_PATH="$ARCHIVE_PATH.sha256"
INSTRUCTIONS_SRC="$ARTIFACTS_DIR/$VERSION/INSTRUCTIONS.txt"

if [[ ! -f "$INSTRUCTIONS_SRC" ]]; then
  echo "Missing instructions file: $INSTRUCTIONS_SRC" >&2
  exit 1
fi

rm -rf "$STAGE_DIR"
mkdir -p "$STAGE_DIR/api" "$STAGE_DIR/client" "$STAGE_DIR/telegram-bot" "$ARTIFACTS_DIR"

echo "Publishing Labka (API) for $VERSION..."
dotnet publish "$ROOT_DIR/Labka/Labka.csproj" -c Release -o "$STAGE_DIR/api" --nologo

echo "Publishing Labka.Client for $VERSION..."
dotnet publish "$ROOT_DIR/Labka.Client/Labka.Client.csproj" -c Release -o "$STAGE_DIR/client" --nologo

echo "Publishing Labka.TelegramBot for $VERSION..."
dotnet publish "$ROOT_DIR/Labka.TelegramBot/Labka.TelegramBot.csproj" -c Release -o "$STAGE_DIR/telegram-bot" --nologo

cp "$INSTRUCTIONS_SRC" "$STAGE_DIR/INSTRUCTIONS.txt"

rm -f "$ARCHIVE_PATH" "$SHA_PATH"
(
  cd "$STAGE_DIR"
  zip -rq "$ARCHIVE_PATH" api client telegram-bot INSTRUCTIONS.txt
)

(
  cd "$ARTIFACTS_DIR"
  sha256sum "$ARCHIVE_NAME" > "$SHA_PATH"
)

rm -rf "$STAGE_DIR"

echo "Created archive: $ARCHIVE_PATH"
echo "Created checksum: $SHA_PATH"
cat "$SHA_PATH"
