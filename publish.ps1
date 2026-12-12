$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $repoRoot

try {
    $localDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
    $dotnetExe = if (Test-Path $localDotnet) {
        $localDotnet
    }
    elseif (Get-Command dotnet -ErrorAction SilentlyContinue) {
        (Get-Command dotnet).Source
    }
    else {
        throw ".NET SDK was not found. Install .NET 8 SDK first."
    }

    $publishDir = Join-Path $repoRoot "publish\win-x64"
    $zipPath = Join-Path $repoRoot "publish\LocalRagAssistant-win-x64.zip"

    if (Test-Path $publishDir) {
        Remove-Item -Path $publishDir -Recurse -Force
    }

    if (Test-Path $zipPath) {
        Remove-Item -Path $zipPath -Force
    }

    Write-Host "Publishing single-file win-x64 release..."
    & $dotnetExe publish LocalRagAssistant.csproj `
        -c Release `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -o $publishDir

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $exePath = Join-Path $publishDir "LocalRagAssistant.exe"
    $configPath = Join-Path $publishDir "appsettings.json"
    $wwwrootPath = Join-Path $publishDir "wwwroot"

    foreach ($required in @($exePath, $configPath, $wwwrootPath)) {
        if (-not (Test-Path $required)) {
            throw "Expected publish artifact missing: $required"
        }
    }

    $dataInsidePublish = Join-Path $publishDir "Data"
    if (Test-Path $dataInsidePublish) {
        Remove-Item -Path $dataInsidePublish -Recurse -Force
    }

    Write-Host "Creating release zip (exe, appsettings.json, wwwroot/)..."
    Compress-Archive `
        -Path @($exePath, $configPath, $wwwrootPath) `
        -DestinationPath $zipPath `
        -Force

    $zipInfo = Get-Item $zipPath
    Write-Host "Created: $($zipInfo.FullName) ($($zipInfo.Length) bytes)"
}
finally {
    Pop-Location
}
