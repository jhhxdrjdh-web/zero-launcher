$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$relDir = Join-Path $root 'bin\Release\net9.0-windows'
$stageDir = Join-Path $PSScriptRoot 'stage'
$zipPath = Join-Path $PSScriptRoot 'payload.zip'
$outExe = Join-Path $root 'LumiLauncherSetup.exe'
$desktopExe = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'LumiLauncherSetup.exe'

# 1. Build fresh Release of Lumi Launcher
Stop-Process -Name LumiLauncher,ZeroLauncher,AetherStrap,LumiLauncherSetup,ZeroLauncherSetup,AetherStrapSetup -Force -ErrorAction SilentlyContinue
dotnet build (Join-Path $root 'AetherStrap.csproj') -c Release --nologo | Out-Host
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }

# 2. Stage minimal Release payload (exclude .pdb and non-x64 runtimes)
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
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
    } else {
      Copy-Item $_.FullName $dst -Recurse -Force
    }
  } else {
    Copy-Item $_.FullName $dst -Force
  }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

# 3. Compile standalone .NET Framework 4.8 installer EXE with embedded payload & custom icon
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$ico = Join-Path $root 'Assets\zero.ico'
$png = Join-Path $root 'Assets\zero.png'
$src = Join-Path $PSScriptRoot 'Program.cs'

& $csc /nologo /target:winexe /optimize+ /platform:x64 `
  /out:$outExe `
  /win32icon:$ico `
  /resource:"$zipPath,payload.zip" `
  /resource:"$png,zero.png" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  $src | Out-Host

if ($LASTEXITCODE -ne 0) { throw "csc compilation failed with exit code $LASTEXITCODE" }

Remove-Item $stageDir -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $zipPath -Force -ErrorAction SilentlyContinue

$fi = Get-Item $outExe
Write-Output "OK: $outExe ($([Math]::Round($fi.Length / 1MB, 2)) MB)"
