param(
    [string]$Configuration = "Release",
    [switch]$SkipPublish,
    [string]$InnoSetupPath = "",
    [string]$Version = "",
    [ValidateSet("stable", "beta", "nightly")]
    [string]$Channel = "stable",
    [string]$Tag = "",
    [string]$FeedBaseUrl = "https://github.com/yashiscool123/Sift/releases/download"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "build\sift-win"
$publishRoot = Join-Path $root "publish\windows\x64"

if ([string]::IsNullOrWhiteSpace($Version)) {
    $issText = Get-Content (Join-Path $root "installer\sift.iss") -Raw
    if ($issText -match '#define\s+MyAppVersion\s+"([^"]+)"') { $Version = $Matches[1] }
    else { throw "Could not read MyAppVersion from installer\sift.iss." }
}
if ([string]::IsNullOrWhiteSpace($Tag)) {
    $Tag = switch ($Channel) {
        "beta" { "beta-$Version" }
        "nightly" { "nightly-$Version" }
        default { "v$Version" }
    }
}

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
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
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

& $iscc "/DMyAppVersion=$Version" (Join-Path $root "installer\sift.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup compile failed." }
$installer = Join-Path $root "build\installer\SiftSetup-$Version.exe"
if (-not (Test-Path $installer)) { throw "Expected installer was not created: $installer" }

# Every published Windows file is signed. A missing certificate stops the build.
& (Join-Path $PSScriptRoot "sign.ps1") -Path $installer
if ($LASTEXITCODE -ne 0) { throw "Installer signing failed." }
Write-Host "Installer created and signed: $installer"

# Stage the release folder: publish\windows\x64 with the installer, app files and zip.
$appDir = Join-Path $publishRoot "Sift-Windows-$Version"
if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $appDir | Out-Null
Copy-Item (Join-Path $publishDir "*") $appDir -Recurse -Force
Copy-Item $installer $publishRoot -Force

$appFiles = Get-ChildItem $appDir -Recurse -File | Where-Object { $_.Extension -in ".exe", ".dll" } | ForEach-Object { $_.FullName }
& (Join-Path $PSScriptRoot "sign.ps1") -Path $appFiles
if ($LASTEXITCODE -ne 0) { throw "Application signing failed." }

$zip = Join-Path $publishRoot "Sift-Windows-$Version.zip"
Compress-Archive -Path $appDir -DestinationPath $zip -CompressionLevel Optimal -Force
if (-not (Test-Path $zip)) { throw "Zip was not created: $zip" }

$installerName = Split-Path $installer -Leaf
$sha256 = (Get-FileHash $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$entry = [ordered]@{
    version = $Version
    tag = $Tag
    name = "Sift $Version"
    pageUrl = "https://github.com/yashiscool123/Sift/releases/tag/$Tag"
    installerName = $installerName
    installerUrl = "$($FeedBaseUrl.TrimEnd('/'))/$Tag/$installerName"
    sha256 = $sha256
}

$feedPath = Join-Path $root "windows-update.json"
$channels = [ordered]@{}
if (Test-Path $feedPath) {
    try {
        $old = Get-Content $feedPath -Raw | ConvertFrom-Json
        if ($old.PSObject.Properties.Name -contains "channels" -and $old.channels) {
            foreach ($prop in $old.channels.PSObject.Properties) { $channels[$prop.Name] = $prop.Value }
        }
    } catch {
        Write-Warning "Existing windows-update.json could not be read and will be replaced."
    }
}
$channels[$Channel] = $entry
$feed = [ordered]@{
    schema = 1
    updatedUtc = [DateTime]::UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
    channels = $channels
}
$json = $feed | ConvertTo-Json -Depth 6
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($feedPath, $json + [Environment]::NewLine, $utf8NoBom)
[System.IO.File]::WriteAllText((Join-Path $publishRoot "windows-update.json"), $json + [Environment]::NewLine, $utf8NoBom)
Write-Host "Update feed entry written for channel '$Channel': $feedPath"
Write-Host "Published Windows files to $publishRoot"
