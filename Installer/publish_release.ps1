$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$relDir = Join-Path $root 'bin\Release\net9.0-windows'
$stageDir = Join-Path $PSScriptRoot 'release_stage'
$outDir = Join-Path $root 'ReleaseArtifacts'
$updateZip = Join-Path $outDir 'LumiLauncher-update.zip'

# Build fresh Release + Setup EXE
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build_installer.ps1')
if ($LASTEXITCODE -ne 0) { throw "build_installer.ps1 failed with exit code $LASTEXITCODE" }

New-Item -ItemType Directory -Path $outDir -Force | Out-Null
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir | Out-Null

Get-ChildItem $relDir | ForEach-Object {
  if ($_.Extension -eq '.pdb' -or $_.Extension -eq '.xml') { return }
  if ($_.PSIsContainer -and ($_.Name -eq 'ui' -or $_.Name -eq 'win-x64' -or $_.Name -eq 'publish')) { return }
  $dst = Join-Path $stageDir $_.Name
  if ($_.PSIsContainer) {
    if ($_.Name -eq 'runtimes') {
      New-Item -ItemType Directory -Path $dst | Out-Null
      foreach ($r in @('win','win-x64')) {
        $srcR = Join-Path $_.FullName $r
        if (Test-Path $srcR) { Copy-Item $srcR (Join-Path $dst $r) -Recurse -Force }
      }
    } else { Copy-Item $_.FullName $dst -Recurse -Force }
  } else { Copy-Item $_.FullName $dst -Force }
}

if (Test-Path $updateZip) { Remove-Item $updateZip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $updateZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Copy-Item (Join-Path $root 'LumiLauncherSetup.exe') (Join-Path $outDir 'LumiLauncherSetup.exe') -Force
Remove-Item $stageDir -Recurse -Force -ErrorAction SilentlyContinue

Write-Output "READY FOR GITHUB RELEASE:"
Write-Output "  1) $updateZip"
Write-Output "  2) $(Join-Path $outDir 'LumiLauncherSetup.exe')"
Write-Output "Upload at: https://github.com/jhhxdrjdh-web/zero-launcher/releases/new"
