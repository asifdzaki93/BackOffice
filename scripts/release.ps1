param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "Pembaruan mingguan SIMPOS BackOffice",
    [switch]$Upload
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "BackOffice\BackOffice.csproj"
$pubDir = Join-Path $repoRoot "_publish_velopack"
$outDir = Join-Path $repoRoot "_releases"

Write-Host "==> Update versi ke $Version di BackOffice.csproj" -ForegroundColor Cyan
$xml = Get-Content $csproj -Raw
$xml = [regex]::Replace($xml, "<Version>.*?</Version>", "<Version>$Version</Version>")
Set-Content $csproj $xml -Encoding UTF8

if (Test-Path $pubDir) { Remove-Item $pubDir -Recurse -Force }
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Write-Host "==> Publish BackOffice (Release | x64 | win-x64)" -ForegroundColor Cyan
dotnet publish $csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true -p:PublishTrimmed=false -p:PublishSingleFile=false -o $pubDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "==> Validasi Pra-Kemas (Smoke Gate WinUI 3 Unpackaged)" -ForegroundColor Cyan
$requiredFiles = @(
    "BackOffice.exe",
    "App.xbf",
    "appsettings.json",
    "Microsoft.UI.Xaml.dll",
    "Microsoft.WindowsAppRuntime.dll",
    "Views\Windows\LoginWindow.xbf"
)
$missing = @()
foreach ($rel in $requiredFiles) {
    if (-not (Test-Path (Join-Path $pubDir $rel))) {
        $missing += $rel
    }
}
$hasPri = (Test-Path (Join-Path $pubDir "BackOffice.pri")) -or (Test-Path (Join-Path $pubDir "resources.pri"))
if (-not $hasPri) {
    $missing += "BackOffice.pri (atau resources.pri)"
}
if ($missing.Count -gt 0) {
    Write-Host "GAGAL SMOKE GATE: File wajib WinUI 3 hilang dari ${pubDir}:" -ForegroundColor Red
    $missing | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}
$xbfCount = (Get-ChildItem $pubDir -Recurse -Filter "*.xbf").Count
Write-Host "    Smoke Gate lolos ($xbfCount file .xbf, PRI & runtime WinUI 3 lengkap)." -ForegroundColor Green

if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "Tool 'vpk' belum terpasang. Pasang dengan: dotnet tool install -g vpk" -ForegroundColor Yellow
    Write-Host "Hasil publish siap di: $pubDir"
    exit 0
}

$iconPath = Join-Path $repoRoot "BackOffice\Assets\Release\Icon.ico"
$vpkArgs = @(
    "pack",
    "--packId", "SIMPOSBackOffice",
    "--packVersion", $Version,
    "--packDir", $pubDir,
    "--mainExe", "BackOffice.exe",
    "--packTitle", "SIMPOS BackOffice",
    "--runtime", "win-x64",
    "--framework", "vcredist143-x64",
    "--outputDir", $outDir
)
if (Test-Path $iconPath) {
    $vpkArgs += @("--icon", $iconPath)
}

$tmpVpk = Join-Path $repoRoot ".vpk_temp"
$prevTemp = $env:TEMP
$prevTmp = $env:TMP
try {
    New-Item -ItemType Directory -Force -Path $tmpVpk | Out-Null
    $env:TEMP = $tmpVpk
    $env:TMP = $tmpVpk
    Write-Host "==> Paket Velopack (Setup.exe + Delta .nupkg + RELEASES + vcredist143-x64)" -ForegroundColor Cyan
    & vpk @vpkArgs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    $env:TEMP = $prevTemp
    $env:TMP = $prevTmp
    if (Test-Path $tmpVpk) { Remove-Item $tmpVpk -Recurse -Force -ErrorAction SilentlyContinue }
}

Write-Host "==> Paket rilis selesai di: $outDir" -ForegroundColor Green
Get-ChildItem $outDir | Select-Object Name, @{N="SizeMB";E={[math]::Round($_.Length/1MB,2)}}

if ($Upload) {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        Write-Host "GitHub CLI ('gh') belum terpasang. Upload isi folder $outDir secara manual ke GitHub Release tag v$Version." -ForegroundColor Yellow
        exit 0
    }
    $assets = (Get-ChildItem $outDir -File).FullName
    gh release create "v$Version" $assets --title "SIMPOS BackOffice v$Version" --notes $Notes
}

