param(
    [string]$BaseUrl = "http://localhost:5052",
    [int]$Count = 100
)

$meterId = "11111111-1111-4111-8111-111111111111"
$start = [DateTimeOffset]::Parse("2026-01-01T00:00:00Z", [System.Globalization.CultureInfo]::InvariantCulture)

Write-Host "Seeding $Count readings for meter $meterId at $BaseUrl ..."

for ($i = 0; $i -lt $Count; $i++) {
    $recordedAt = $start.AddHours($i).ToString("o")
    $value = 1000.0 + ($i * 2.5)
    $body = @{ recordedAt = $recordedAt; value = $value } | ConvertTo-Json
    Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/meters/$meterId/readings" -ContentType "application/json" -Body $body | Out-Null
}

$history = Invoke-RestMethod -Method Get -Uri "$BaseUrl/api/meters/$meterId/readings"
Write-Host "Done! Readings count for $meterId : $($history.Count)"
