param(
    [string]$Version = "v2.1.0"
)

$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$ArtifactsDir = Join-Path $RootDir "artifacts"
$StageDir = Join-Path ([System.IO.Path]::GetTempPath()) "trpz-stage-$Version"
$ArchiveName = "energy-accounting-$Version.zip"
$ArchivePath = Join-Path $ArtifactsDir $ArchiveName
$ShaPath = "$ArchivePath.sha256"
$InstructionsSrc = Join-Path $ArtifactsDir "$Version/INSTRUCTIONS.txt"

if (-not (Test-Path $InstructionsSrc)) {
    throw "Missing instructions file: $InstructionsSrc"
}

if (Test-Path $StageDir) {
    Remove-Item -Recurse -Force $StageDir
}

New-Item -ItemType Directory -Path (Join-Path $StageDir "api") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $StageDir "client") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $StageDir "telegram-bot") -Force | Out-Null
New-Item -ItemType Directory -Path $ArtifactsDir -Force | Out-Null

Write-Host "Publishing Labka (API) for $Version..."
dotnet publish (Join-Path $RootDir "Labka/Labka.csproj") -c Release -o (Join-Path $StageDir "api") --nologo

Write-Host "Publishing Labka.Client for $Version..."
dotnet publish (Join-Path $RootDir "Labka.Client/Labka.Client.csproj") -c Release -o (Join-Path $StageDir "client") --nologo

Write-Host "Publishing Labka.TelegramBot for $Version..."
dotnet publish (Join-Path $RootDir "Labka.TelegramBot/Labka.TelegramBot.csproj") -c Release -o (Join-Path $StageDir "telegram-bot") --nologo

Copy-Item $InstructionsSrc (Join-Path $StageDir "INSTRUCTIONS.txt") -Force

if (Test-Path $ArchivePath) { Remove-Item -Force $ArchivePath }
if (Test-Path $ShaPath) { Remove-Item -Force $ShaPath }

Compress-Archive -Path (Join-Path $StageDir "api"), (Join-Path $StageDir "client"), (Join-Path $StageDir "telegram-bot"), (Join-Path $StageDir "INSTRUCTIONS.txt") -DestinationPath $ArchivePath

$Hash = (Get-FileHash -Path $ArchivePath -Algorithm SHA256).Hash.ToLowerInvariant()
"$Hash  $ArchiveName" | Set-Content -Path $ShaPath -Encoding ascii

Remove-Item -Recurse -Force $StageDir

Write-Host "Created archive: $ArchivePath"
Write-Host "Created checksum: $ShaPath"
Get-Content $ShaPath
