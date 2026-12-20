@echo off
chcp 65001 >nul
setlocal

echo [1/3] Closing old launcher processes...
taskkill /F /IM ZeroLauncher.exe >nul 2>&1
taskkill /F /IM ZeroLauncherSetup.exe >nul 2>&1
taskkill /F /IM AetherStrap.exe >nul 2>&1
taskkill /F /IM LumiLauncher.exe >nul 2>&1

echo [2/3] Removing Zero Launcher data, shortcuts and registry entries...
for %%D in (
    "%LocalAppData%\ZeroLauncher"
    "%AppData%\ZeroLauncher"
    "%LocalAppData%\Programs\ZeroLauncher"
    "%LocalAppData%\AetherStrap"
    "%AppData%\AetherStrap"
) do (
    if exist "%%~D" rmdir /S /Q "%%~D" >nul 2>&1
)

for %%F in (
    "%UserProfile%\Desktop\Zero Launcher.lnk"
    "%UserProfile%\Desktop\ZeroLauncher.lnk"
    "%AppData%\Microsoft\Windows\Start Menu\Programs\Zero Launcher.lnk"
    "%AppData%\Microsoft\Windows\Start Menu\Programs\Zero Launcher\Zero Launcher.lnk"
) do (
    if exist "%%~F" del /F /Q "%%~F" >nul 2>&1
)
if exist "%AppData%\Microsoft\Windows\Start Menu\Programs\Zero Launcher" rmdir /S /Q "%AppData%\Microsoft\Windows\Start Menu\Programs\Zero Launcher" >nul 2>&1

reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ZeroLauncher" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ZeroLauncher" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\AetherStrap" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "AetherStrap" /f >nul 2>&1

echo [3/3] Downloading and running latest Lumi Launcher installer...
set "SETUP=%~dp0LumiLauncherSetup.exe"
if not exist "%SETUP%" set "SETUP=%~dp0ReleaseArtifacts\LumiLauncherSetup.exe"
if not exist "%SETUP%" (
    set "SETUP=%TEMP%\LumiLauncherSetup.exe"
    powershell -NoProfile -Command "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; Invoke-WebRequest -Uri 'https://github.com/jhhxdrjdh-web/zero-launcher/releases/latest/download/LumiLauncherSetup.exe' -OutFile '%TEMP%\LumiLauncherSetup.exe' -UseBasicParsing"
)

if exist "%SETUP%" (
    start "" "%SETUP%"
) else (
    echo ERROR: Could not find or download LumiLauncherSetup.exe
    pause
)
endlocal
