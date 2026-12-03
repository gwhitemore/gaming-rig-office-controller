@echo off
setlocal

:: Auto-elevate to Administrator when double-clicked from Explorer
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo Requesting Administrator privileges to restore vendor RGB services...
    powershell -NoProfile -Command "Start-Process -FilePath '%~f0' -Verb RunAs"
    exit /b
)

echo ==================================================================
echo  Restoring Vendor RGB Services & Startup Entries
echo ==================================================================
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
    echo   - Restoring %%~S to Automatic and starting...
    sc config %%S start= auto >nul 2>&1
    sc start %%S >nul 2>&1
)

schtasks /Change /TN "\ASUS\ArmourySocketServer" /ENABLE >nul 2>&1

reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "RazerAppEngine" /t REG_SZ /d "\"C:\Program Files\Razer\RazerAppEngine\RazerAppEngine.exe\" --url-params=apps=synapse,chroma-app --launch-force-hidden=synapse,chroma-app --autoStart=1" /f >nul 2>&1
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "RazerAxon" /t REG_SZ /d "\"C:\Program Files (x86)\Razer\Razer Axon\RazerAxon.exe\" -autorun" /f >nul 2>&1
reg add "HKLM\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run" /v "AMD Radeon RX 7900 XTX Series RGB LED" /t REG_SZ /d "\"C:\Program Files (x86)\AMD\AMD Radeon RX 7900 XTX Series RGB LED\AMD_Radeon_RX_7900_XTX_Series_RGB_LED_HID_x64.exe\"" /f >nul 2>&1

echo.
echo Vendor RGB services and startup entries have been restored!
pause
