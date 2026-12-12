#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${1:-http://localhost:5052}"
METER_ID="11111111-1111-4111-8111-111111111111"
COUNT="${2:-100}"

echo "Seeding $COUNT readings for meter $METER_ID at $BASE_URL ..."

for ((i = 0; i < COUNT; i++)); do
  TS=$(date -u -d "2026-01-01T00:00:00Z +${i} hours" +"%Y-%m-%dT%H:%M:%SZ")
  VAL=$(awk "BEGIN { printf \"%.1f\", 1000 + $i * 2.5 }")
  curl -sf -X POST "$BASE_URL/api/meters/$METER_ID/readings" \
    -H "Content-Type: application/json" \
    -d "{\"recordedAt\":\"$TS\",\"value\":$VAL}" > /dev/null
done

ACTUAL=$(curl -sf "$BASE_URL/api/meters/$METER_ID/readings" | grep -o '"id"' | wc -l)
echo "Done! Readings count for $METER_ID: $ACTUAL"
