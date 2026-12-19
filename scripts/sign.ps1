param(
    [Parameter(Mandatory = $true)]
    [string[]]$Path,
    [string]$CertPath = $env:SIFT_SIGN_CERT,
    [string]$CertPassword = $env:SIFT_CERT_PASSWORD,
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($CertPath) -or -not (Test-Path $CertPath)) {
    Write-Error "A code-signing certificate (.pfx) is required. Pass -CertPath or set SIFT_SIGN_CERT."
    exit 1
}
$files = @()
foreach ($item in $Path) {
    if (Test-Path $item -PathType Container) { $files += Get-ChildItem $item -File | Where-Object { $_.Extension -in ".exe", ".dll", ".msi" } | ForEach-Object { $_.FullName } }
    elseif (Test-Path $item) { $files += (Resolve-Path $item).Path }
    else { Write-Error "File not found: $item"; exit 1 }
}

$signtool = $null
$cmd = Get-Command signtool.exe -ErrorAction SilentlyContinue
if ($cmd) { $signtool = $cmd.Source }
if (-not $signtool) {
    $kits = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (Test-Path $kits) {
        $signtool = Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "x64" } | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
}

if ($signtool) {
    foreach ($file in $files) {
        Write-Host "Signing with signtool: $file"
        $args = @("sign", "/fd", "SHA256", "/f", $CertPath)
        if ($CertPassword) { $args += @("/p", $CertPassword) }
        $args += @("/tr", $TimestampUrl, "/td", "SHA256", $file)
        & $signtool @args
        if ($LASTEXITCODE -ne 0) { Write-Error "signtool failed for $file"; exit 1 }
    }
} else {
    Write-Host "signtool.exe was not found. Using PowerShell Set-AuthenticodeSignature."
    try {
        $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($CertPath, $CertPassword)
    } catch {
        Write-Error "Could not open the certificate. Check -CertPassword or SIFT_CERT_PASSWORD. $($_.Exception.Message)"
        exit 1
    }
    $failed = $false
    foreach ($file in $files) {
        Write-Host "Signing: $file"
        $result = Set-AuthenticodeSignature -FilePath $file -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $TimestampUrl
        Write-Host "Status: $($result.Status) $($result.StatusMessage)"
        if ($result.Status -ne "Valid") { $failed = $true }
    }
    if ($failed) { Write-Error "One or more files were not signed with a valid signature."; exit 1 }
}
Write-Host "Signing complete for $($files.Count) file(s)."
