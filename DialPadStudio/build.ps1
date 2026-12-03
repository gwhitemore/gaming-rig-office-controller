$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "C# compiler not found at $csc"
    exit 1
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$srcDir = Join-Path $root "src"
$outExe = Join-Path $root "DialPadStudio.exe"

$sources = @(
    (Join-Path $srcDir "Models.cs"),
    (Join-Path $srcDir "CoreAudioHelper.cs"),
    (Join-Path $srcDir "InputEngine.cs"),
    (Join-Path $srcDir "ProfileManager.cs"),
    (Join-Path $srcDir "MainForm.cs"),
    (Join-Path $srcDir "Program.cs")
)

& $csc /nologo /target:winexe /optimize+ /out:$outExe `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Web.Extensions.dll `
    $sources

if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Built $outExe successfully."
