$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "C# compiler not found at $csc"
    exit 1
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"

$mainSources = @(
    (Join-Path $srcDir "AssemblyInfo.cs"),
    (Join-Path $srcDir "ConfigManager.cs"),
    (Join-Path $srcDir "DisplayManager.cs"),
    (Join-Path $srcDir "AudioManager.cs"),
    (Join-Path $srcDir "HardwareAndProcessManager.cs"),
    (Join-Path $srcDir "NanoleafClient.cs"),
    (Join-Path $srcDir "OpenRgbClient.cs"),
    (Join-Path $srcDir "LightingSyncService.cs"),
    (Join-Path $srcDir "SamsungTvClient.cs"),
    (Join-Path $srcDir "ArcadeWheelBridge.cs"),
    (Join-Path $srcDir "PcRgbManager.cs"),
    (Join-Path $srcDir "StreamDeckBridge.cs"),
    (Join-Path $srcDir "SettingsDialogs.cs"),
    (Join-Path $srcDir "GalacticWheelHudForm.cs"),
    (Join-Path $srcDir "MediaManager.cs"),
    (Join-Path $srcDir "TabletManager.cs"),
    (Join-Path $srcDir "WidgetForm.cs"),
    (Join-Path $srcDir "Program.cs")
)

$manifestPath = Join-Path $srcDir "app.manifest"
$mainOut = Join-Path $root "GamingRigController.exe"
$mainIcon = Join-Path $srcDir "rig_main.ico"
$deckMainIcon = Join-Path $srcDir "deck_main.ico"
$deckF1Icon = Join-Path $srcDir "deck_f1.ico"
$iconGenScript = Join-Path $root "generate_icons.ps1"

$needIcons = (-not (Test-Path $mainIcon)) -or (-not (Test-Path $deckMainIcon)) -or (-not (Test-Path $deckF1Icon))
if ((-not $needIcons) -and (Test-Path $iconGenScript)) {
    $genTime = (Get-Item $iconGenScript).LastWriteTimeUtc
    if (((Get-Item $mainIcon).LastWriteTimeUtc -lt $genTime) -or
        ((Get-Item $deckMainIcon).LastWriteTimeUtc -lt $genTime) -or
        ((Get-Item $deckF1Icon).LastWriteTimeUtc -lt $genTime)) {
        $needIcons = $true
    }
}
if ($needIcons -and (Test-Path $iconGenScript)) {
    Write-Host "Generating application icons..."
    & $iconGenScript
}

# Politely ask any running instances to exit before rebuilding
try {
    Invoke-WebRequest -Uri "http://127.0.0.1:17500/exit" -TimeoutSec 1 -UseBasicParsing -ErrorAction SilentlyContinue | Out-Null
    Start-Sleep -Milliseconds 350
} catch {
}

try {
    if (-not ("HelperWinCloseV2" -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class HelperWinCloseV2 {
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    public static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);
    public static void CloseTitle(string title) {
        IntPtr h = FindWindow(null, title);
        if (h != IntPtr.Zero) { PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
    }
    public static void QuitThread(int tid) {
        PostThreadMessage((uint)tid, 0x0012, IntPtr.Zero, IntPtr.Zero);
    }
}
"@
    }
    [HelperWinCloseV2]::CloseTitle("StreamDeck Main Gaming Mode")
    [HelperWinCloseV2]::CloseTitle("StreamDeck F1 Rig Mode")
} catch {
}

foreach ($procName in @("StreamDeck_MainMode", "StreamDeck_F1Mode")) {
    Get-Process -Name $procName -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            if (-not $_.CloseMainWindow()) {
                foreach ($pt in $_.Threads) {
                    try { [HelperWinCloseV2]::QuitThread($pt.Id) } catch { }
                }
            }
            $_.WaitForExit(1500) | Out-Null
        } catch {
        }
    }
}

function Clear-LockedExe([string]$exePath) {
    $oldPath = "$exePath.old"
    if (Test-Path $oldPath) {
        try { Remove-Item $oldPath -Force -ErrorAction Stop } catch { }
    }
    if (Test-Path $exePath) {
        try {
            $fs = [System.IO.File]::OpenWrite($exePath)
            $fs.Close()
        } catch {
            Write-Host "Moving running/locked $(Split-Path -Leaf $exePath) aside before rebuild..."
            Move-Item -Path $exePath -Destination $oldPath -Force -ErrorAction SilentlyContinue
        }
    }
}

Clear-LockedExe $mainOut
Write-Host "Building GamingRigController.exe..."
$resourceArgs = @()
$wheelFormulaPng = Join-Path $srcDir "formula_v25.png"
if (Test-Path $wheelFormulaPng) {
    $resourceArgs += "/resource:$wheelFormulaPng,formula_v25.png"
}
$wheelGt3Png = Join-Path $srcDir "csl_gt3.png"
if (Test-Path $wheelGt3Png) {
    $resourceArgs += "/resource:$wheelGt3Png,csl_gt3.png"
}

$winmdCandidates = @(
    "C:\Program Files (x86)\Windows Kits\10\UnionMetadata\10.0.26100.0\Windows.winmd",
    "C:\Program Files (x86)\Windows Kits\10\UnionMetadata\Windows.winmd",
    "C:\Windows\System32\WinMetadata\Windows.winmd"
)
$winWinmd = $winmdCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $winWinmd) {
    $found = Get-ChildItem -Path "C:\Program Files (x86)\Windows Kits\10\UnionMetadata" -Filter "Windows.winmd" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $winWinmd = $found.FullName }
}
$sysRuntime = "C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll"
$winRtDll = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll"

& $csc /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /win32manifest:$manifestPath /win32icon:$mainIcon /out:$mainOut `
    $resourceArgs `
    /reference:System.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    /reference:System.Xml.dll `
    /reference:"$winWinmd" `
    /reference:"$winRtDll" `
    /reference:"$sysRuntime" `
    $mainSources

if ($LASTEXITCODE -ne 0) {
    Write-Error "Build of GamingRigController.exe failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

$helperSrc = Join-Path $srcDir "StreamDeckModeHelper.cs"
$helperSrcTime = (Get-Item $helperSrc).LastWriteTimeUtc
$helperConfigs = @(
    @{ Name = "StreamDeck_MainMode.exe"; Icon = $deckMainIcon },
    @{ Name = "StreamDeck_F1Mode.exe";   Icon = $deckF1Icon }
)
foreach ($cfg in $helperConfigs) {
    $helperName = $cfg.Name
    $helperIcon = $cfg.Icon
    $helperOut = Join-Path $root $helperName
    $latestInputTime = $helperSrcTime
    if (Test-Path $helperIcon) {
        $icoTime = (Get-Item $helperIcon).LastWriteTimeUtc
        if ($icoTime -gt $latestInputTime) {
            $latestInputTime = $icoTime
        }
    }
    if ((Test-Path $helperOut) -and ((Get-Item $helperOut).LastWriteTimeUtc -ge $latestInputTime)) {
        Write-Host "Skipping $helperName (up to date)."
        continue
    }
    Clear-LockedExe $helperOut
    Write-Host "Building $helperName..."
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /win32icon:$helperIcon /out:$helperOut `
        /reference:System.dll `
        /reference:System.Drawing.dll `
        /reference:System.Windows.Forms.dll `
        $helperSrc

    if ($LASTEXITCODE -ne 0) {
        Write-Error "Build of $helperName failed with exit code $LASTEXITCODE"
        exit $LASTEXITCODE
    }
}

# Notify Windows Explorer to refresh shell icon cache immediately
try {
    if (-not ("ShellIconNotify" -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ShellIconNotify {
    [DllImport("shell32.dll")]
    public static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);
}
"@
    }
    [ShellIconNotify]::SHChangeNotify(0x08000000, 0x0000, [IntPtr]::Zero, [IntPtr]::Zero)
} catch {
}

Write-Host "Build succeeded: GamingRigController.exe, StreamDeck_MainMode.exe, StreamDeck_F1Mode.exe"
Get-Item $mainOut, (Join-Path $root "StreamDeck_MainMode.exe"), (Join-Path $root "StreamDeck_F1Mode.exe") | Select-Object Name, Length, LastWriteTime
