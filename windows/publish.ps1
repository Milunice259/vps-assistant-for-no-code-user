$ErrorActionPreference = 'Stop'
# Build only: never install runtime, change credentials or run public signing.
Push-Location $PSScriptRoot
try {
    $out = Join-Path $PSScriptRoot 'publish'
    if (Test-Path $out) { throw 'Output exists. Inspect/remove the previous owned publish directory before retrying.' }
    & dotnet publish VpsControlWidget.csproj -c Release -r win-x64 --self-contained false -p:SelfContained=false -p:PublishReadyToRun=false -o $out
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    $files = @(Get-ChildItem $out -File)
    if ($files.Count -ne 1 -or $files[0].Name -ne 'VpsControlWidget.exe') { throw 'Expected exactly one EXE, without runtime or sidecars.' }
    Get-FileHash $files[0].FullName -Algorithm SHA256
    $files | Select-Object Name, Length
} finally { Pop-Location }
