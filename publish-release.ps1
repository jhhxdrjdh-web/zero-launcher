param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [Parameter(Mandatory = $true)]
    [string]$NotesFile,

    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

# Ensure git & gh are discoverable even before terminal restart
$extraPaths = @('C:\Program Files\Git\cmd', 'C:\Program Files\GitHub CLI')
foreach ($p in $extraPaths) {
    if ((Test-Path $p) -and ($env:Path -notlike "*$p*")) {
        $env:Path = "$p;$env:Path"
    }
}

$ver = $Version.Trim().TrimStart('v', 'V').Replace(',', '.')
if ($ver -notmatch '^\d+\.\d+(\.\d+)?$') {
    throw "Invalid version format '$Version'. Use e.g. 1.2 or 1.2.0"
}
$verSem = if ($ver -match '^\d+\.\d+$') { "$ver.0" } else { $ver }
$tag = "v$ver"

if (-not (Test-Path $NotesFile)) {
    throw "NotesFile not found: $NotesFile"
}
$notesPath = (Resolve-Path $NotesFile).Path

function Replace-InFile([string]$relPath, [string]$pattern, [string]$replacement) {
    $full = Join-Path $root $relPath
    if (-not (Test-Path $full)) { return }
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    $content = [System.IO.File]::ReadAllText($full, $utf8NoBom)
    $updated = [System.Text.RegularExpressions.Regex]::Replace($content, $pattern, $replacement)
    if ($updated -ne $content) {
        [System.IO.File]::WriteAllText($full, $updated, $utf8NoBom)
        Write-Host "  Updated version in $relPath"
    }
}

Write-Host "[1/5] Updating version to $ver ($verSem)..."
Replace-InFile 'AetherStrap.csproj' '<Version>[^<]+</Version>' "<Version>$verSem</Version>"
Replace-InFile 'Services\UpdateService.cs' 'public const string CurrentVersion = "[^"]+";' "public const string CurrentVersion = `"$ver`";"
Replace-InFile 'ui\index.html' '(<span class="brand-ver">)[^<]+(</span>)' "`${1}$ver`${2}"
Replace-InFile 'LauncherBootWindow.xaml' '(Text=")v\d+\.\d+(?:\.\d+)?(")' "`${1}v$ver`${2}"
Replace-InFile 'UpdateWindow.xaml' '(x:Name="CurVerText" Text=")v\d+\.\d+(?:\.\d+)?(")' "`${1}v$ver`${2}"
Replace-InFile 'Installer\Program.cs' '(SetValue\("DisplayVersion",\s*")[^"]+("\))' "`${1}$ver`${2}"
Replace-InFile 'Services\FontService.cs' 'LumiLauncher/\d+\.\d+(?:\.\d+)?' "LumiLauncher/$ver"
Replace-InFile 'Services\RobloxApiService.cs' 'LumiLauncher/\d+\.\d+(?:\.\d+)?' "LumiLauncher/$ver"

Write-Host "[2/5] Running clean Release publish..."
dotnet publish (Join-Path $root 'AetherStrap.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Write-Host "[3/5] Packing release artifacts..."
$installerScript = Join-Path $root 'Installer\publish_release.ps1'
powershell -NoProfile -ExecutionPolicy Bypass -File $installerScript
if ($LASTEXITCODE -ne 0) { throw "Installer/publish_release.ps1 failed with exit code $LASTEXITCODE" }

$outDir = Join-Path $root 'ReleaseArtifacts'
$updateZip = Join-Path $outDir 'LumiLauncher-update.zip'
$setupExe = Join-Path $outDir 'LumiLauncherSetup.exe'
if (-not (Test-Path $updateZip)) { throw "Missing update archive: $updateZip" }

$assets = @($updateZip)
if (Test-Path $setupExe) { $assets += $setupExe }

Write-Host "[4/5] Committing and pushing to GitHub..."
git add -A
if ($LASTEXITCODE -ne 0) { throw "git add failed" }
$staged = git diff --cached --name-only
if ($staged) {
    git commit -m "Release $tag"
    if ($LASTEXITCODE -ne 0) { throw "git commit failed" }
} else {
    Write-Host "  No staged changes to commit."
}
git push -u origin HEAD
if ($LASTEXITCODE -ne 0) { throw "git push failed" }

Write-Host "[5/5] Creating GitHub Release $tag ($(if ($Publish) { 'PUBLIC' } else { 'DRAFT' }))..."
$ghArgs = @('release', 'create', $tag) + $assets + @('--title', "Lumi Launcher $tag", '--notes-file', $notesPath)
if (-not $Publish) { $ghArgs += '--draft' }
& gh @ghArgs
if ($LASTEXITCODE -ne 0) { throw "gh release create failed with exit code $LASTEXITCODE" }

Write-Host "DONE: Lumi Launcher $tag released ($(if ($Publish) { 'public' } else { 'draft' }))."
