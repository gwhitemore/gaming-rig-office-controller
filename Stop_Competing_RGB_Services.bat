@echo off
setlocal

:: Auto-elevate to Administrator when launched normally from Explorer
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges to stop competing RGB services...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

echo ==========================================================
echo  Stopping Competing RGB Services for OpenRGB Master Sync
echo ==========================================================
echo.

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
    echo Stopping %%~S...
    sc stop %%S >nul 2>&1
)

timeout /t 2 /nobreak >nul

echo.
echo Stopping any leftover competing RGB helper processes...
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
) do (
    taskkill /F /IM %%P >nul 2>&1
)

echo.
echo Restarting OpenRGB service for clean hardware control...
net stop OpenRGB >nul 2>&1
timeout /t 2 /nobreak >nul
net start OpenRGB

echo.
echo Waiting 5 seconds for OpenRGB device detection...
timeout /t 5 /nobreak >nul

echo Triggering GamingRigController OpenRGB rescan...
powershell -NoProfile -Command "try { Invoke-RestMethod -Uri 'http://127.0.0.1:17500/nanoleaf/syncpc/rescan' -TimeoutSec 3 | Out-Null; Write-Host 'Rescan triggered!' } catch { Write-Host 'Rescan skipped (GamingRigController not reachable).' }"

echo.
echo === Final Service Status ===
powershell -NoProfile -Command "Get-Service 'LightingService','ArmouryCrateService','Aura Wallpaper Service','Razer Chroma SDK Server','Razer Chroma SDK Service','Razer Chroma Stream Server','RzActionSvc','logi_lamparray_service','OpenRGB' -ErrorAction SilentlyContinue | Select-Object Name, Status | Format-Table -AutoSize"

echo.
echo Done! Check your PC lights now.
pause
