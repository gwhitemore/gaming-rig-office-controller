@echo off
setlocal

:: Auto-elevate to Administrator when double-clicked from Explorer
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges to make OpenRGB Master Sync permanent...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

echo ==================================================================
echo  Making OpenRGB Master Sync Permanent (Across Reboots)
echo ==================================================================
echo.

echo [1/6] Stopping and disabling competing RGB Windows services...
for %%S in (
    "LightingService"
    "ArmouryCrateService"
    "Aura Wallpaper Service"
    "Razer Chroma SDK Server"
    "Razer Chroma SDK Service"
    "Razer Chroma Stream Server"
    "RzActionSvc"
    "logi_lamparray_service"
) do (
    echo   - Disabling %%~S
    sc stop %%S >nul 2>&1
    sc config %%S start= disabled >nul 2>&1
)

echo.
echo [2/6] Disabling Armoury Crate background scheduled task...
schtasks /Change /TN "\ASUS\ArmourySocketServer" /DISABLE >nul 2>&1

echo.
echo [3/6] Removing competing RGB auto-start entries (keeping Fanatec/StreamDeck/SimHub/SBCommand intact)...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "RazerAppEngine" /f >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "RazerAxon" /f >nul 2>&1
reg delete "HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run" /v "AMD Radeon RX 7900 XTX Series RGB LED" /f >nul 2>&1

echo.
echo [4/6] Ensuring Windows Dynamic Lighting stays OFF...
reg add "HKCU\Software\Microsoft\Lighting" /v "AmbientLightingEnabled" /t REG_DWORD /d 0 /f >nul 2>&1

echo.
echo [5/6] Stopping leftover vendor RGB processes and duplicate OpenRGB GUI...
for %%P in (
    ArmouryCrate.exe
    ArmouryCrate.UserSessionHelper.exe
    ArmourySocketServer.exe
    ArmouryHtmlDebugServer.exe
    ArmourySwAgent.exe
    AacAmbientLighting.exe
    AuraWallpaperService.exe
    LightingService.exe
    AMD_Radeon_RX_7900_XTX_Series_RGB_LED_HID_x64.exe
    RzChromaStreamServer.exe
    RzSDKServer.exe
    RzSDKService.exe
    RazerCentralService.exe
    RzDeviceManager.exe
    RzChromaConnectServer.exe
    RzChromaConnectManager.exe
    RzWDLDeviceManager.exe
    OpenRGB.exe
) do (
    taskkill /F /IM %%P >nul 2>&1
)

echo.
echo [6/6] Starting single OpenRGB Windows Service (Automatic) and rescanning...
sc config OpenRGB start= auto >nul 2>&1
net stop OpenRGB >nul 2>&1
timeout /t 2 /nobreak >nul
net start OpenRGB

echo Waiting 6 seconds for OpenRGB service device detection...
timeout /t 6 /nobreak >nul

echo Triggering GamingRigController rescan (auto-resizes ASUS ARGB Header 1 to 120 LEDs)...
powershell -NoProfile -Command "try { Invoke-RestMethod -Uri 'http://127.0.0.1:17500/nanoleaf/syncpc/rescan' -TimeoutSec 3 | Out-Null; Start-Sleep -Seconds 2; $st = (Invoke-RestMethod -Uri 'http://127.0.0.1:17500/status' -TimeoutSec 3).lightingSync; Write-Host ('Live Sync Status: ' + $st.summary) } catch { Write-Host 'Rescan skipped (GamingRigController not reachable).' }"

echo.
echo === Final Service Status ===
powershell -NoProfile -Command "Get-Service 'LightingService','ArmouryCrateService','Aura Wallpaper Service','Razer Chroma SDK Server','Razer Chroma SDK Service','Razer Chroma Stream Server','RzActionSvc','logi_lamparray_service','OpenRGB' -ErrorAction SilentlyContinue | Select-Object Name, Status, StartType | Format-Table -AutoSize"

echo.
echo All done! OpenRGB Master Sync is now permanent across reboots.
echo (Run Restore_Vendor_RGB_Services.bat anytime if you ever want Armoury Crate / Razer RGB back.)
pause
