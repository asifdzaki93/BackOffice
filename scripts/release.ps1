param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "Pembaruan mingguan SIMPOS BackOffice",
    [switch]$Upload
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "WinUI3Template\WinUI3Template.csproj"
$pubDir = Join-Path $repoRoot "_publish_velopack"
$outDir = Join-Path $repoRoot "_releases"

Write-Host "==> Update versi ke $Version di WinUI3Template.csproj" -ForegroundColor Cyan
$xml = Get-Content $csproj -Raw
$xml = [regex]::Replace($xml, "<Version>.*?</Version>", "<Version>$Version</Version>")
Set-Content $csproj $xml -Encoding UTF8

if (Test-Path $pubDir) { Remove-Item $pubDir -Recurse -Force }
if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

Write-Host "==> Publish BackOffice (Release | win-x64)" -ForegroundColor Cyan
dotnet publish $csproj -c Release -r win-x64 --self-contained true -o $pubDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    Write-Host "Tool 'vpk' belum terpasang. Pasang dengan: dotnet tool install -g vpk" -ForegroundColor Yellow
    Write-Host "Hasil publish siap di: $pubDir"
    exit 0
}

Write-Host "==> Paket Velopack (Setup.exe + Delta .nupkg + RELEASES)" -ForegroundColor Cyan
vpk pack `
    --packId SIMPOSBackOffice `
    --packVersion $Version `
    --packDir $pubDir `
    --mainExe WinUI3Template.exe `
    --packTitle "SIMPOS BackOffice" `
    --runtime win-x64 `
    --outputDir $outDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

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

