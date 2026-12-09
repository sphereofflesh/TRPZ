param(
    [string]$SonarUrl = "http://localhost:9000",
    [string]$ProjectKey = "energy-accounting"
)

$commit = git rev-parse HEAD
Write-Host "Analyzing commit: $commit"
$sonarToken = Read-Host "Введіть токен SonarQube (змінна існуватиме лише в поточному сеансі)"

try {
    dotnet sonarscanner begin /k:"$ProjectKey" `
        /d:sonar.host.url="$SonarUrl" `
        /d:sonar.token="$sonarToken"
    if ($LASTEXITCODE -ne 0) { throw "dotnet sonarscanner begin failed with code $LASTEXITCODE" }

    dotnet build Labka.sln --no-incremental
    if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with code $LASTEXITCODE" }

    dotnet test Labka.sln --no-build
    if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with code $LASTEXITCODE" }

    dotnet sonarscanner end /d:sonar.token="$sonarToken"
    if ($LASTEXITCODE -ne 0) { throw "dotnet sonarscanner end failed with code $LASTEXITCODE" }
}
finally {
    Remove-Variable sonarToken -ErrorAction SilentlyContinue
}
