param(
    [string]$Configuration = "Release",
    [switch]$SkipPublish,
    [string]$InnoSetupPath = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "build\sift-win"

if (-not $SkipPublish) {
    $go = Get-Command go -ErrorAction SilentlyContinue
    if ($go) {
        Write-Host "Building Go DNS helper..."
        Push-Location (Join-Path $root "native\sift-engine")
        try { & go build -o bin\sift-engine.exe . ; if ($LASTEXITCODE -ne 0) { throw "Go build failed." } }
        finally { Pop-Location }
    } else {
        Write-Warning "Go was not found. Using existing native\sift-engine\bin\sift-engine.exe if present."
    }

    if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
    dotnet publish (Join-Path $root "src\Sift.Desktop\Sift.Desktop.csproj") -c $Configuration -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "Desktop publish failed." }

    foreach ($project in @("Sift.Admin", "Sift.Service")) {
        $proj = Join-Path $root "src\$project\$project.csproj"
        dotnet build $proj -c $Configuration -v:q
        if ($LASTEXITCODE -ne 0) { throw "$project build failed." }
        $out = Join-Path $root "src\$project\bin\$Configuration\net10.0"
        Get-ChildItem $out -File | Where-Object { $_.Extension -in ".exe", ".dll", ".json" } | ForEach-Object {
            Copy-Item $_.FullName (Join-Path $publishDir $_.Name) -Force
        }
    }

    $engine = Join-Path $root "native\sift-engine\bin\sift-engine.exe"
    if (-not (Test-Path $engine)) { throw "Missing $engine. Build the Go helper first." }
    Copy-Item $engine (Join-Path $publishDir "sift-engine.exe") -Force
    Write-Host "Published Sift files to $publishDir"
}

$iscc = $InnoSetupPath
if ([string]::IsNullOrWhiteSpace($iscc)) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) {
        $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if ($cmd) { $iscc = $cmd.Source }
    }
}
if (-not $iscc -or -not (Test-Path $iscc)) {
    Write-Error "ISCC.exe (Inno Setup 6) was not found. Install Inno Setup 6, then run this script again. Published app files are ready in build\sift-win."
    exit 1
}

& $iscc (Join-Path $root "installer\sift.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compile failed." }
$installer = Join-Path $root "build\installer\SiftSetup-0.2.0.exe"
Write-Host "Installer created: $installer"

if ($env:SIFT_SIGN_CERT) {
    & (Join-Path $PSScriptRoot "sign.ps1") -Path $installer -CertPath $env:SIFT_SIGN_CERT
    if ($LASTEXITCODE -ne 0) { throw "Installer signing failed." }
} else {
    Write-Host "Installer is unsigned. Set SIFT_SIGN_CERT (and SIFT_CERT_PASSWORD) and run scripts\sign.ps1 to sign it."
}
