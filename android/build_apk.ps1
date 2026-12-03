$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $scriptDir

$sdkDir = "$env:LOCALAPPDATA\Android\Sdk"
$buildToolsDir = Join-Path $sdkDir "build-tools\35.0.0"
$platformJar = Join-Path $sdkDir "platforms\android-35\android.jar"
$jdkDir = "C:\Program Files\Android\Android Studio\jbr"
$env:JAVA_HOME = $jdkDir
$env:PATH = "$jdkDir\bin;$env:PATH"

$aapt2 = Join-Path $buildToolsDir "aapt2.exe"
$d8 = Join-Path $buildToolsDir "d8.bat"
$zipalign = Join-Path $buildToolsDir "zipalign.exe"
$apksigner = Join-Path $buildToolsDir "apksigner.bat"
$javac = Join-Path $jdkDir "bin\javac.exe"
$keytool = Join-Path $jdkDir "bin\keytool.exe"
$jar = Join-Path $jdkDir "bin\jar.exe"

Write-Host "Verifying tool paths..."
foreach ($p in @($aapt2, $d8, $zipalign, $apksigner, $javac, $keytool, $jar, $platformJar)) {
    if (-not (Test-Path $p)) {
        Write-Error "Required tool/file missing: $p"
        exit 1
    }
}

$buildDir = Join-Path $scriptDir "build"
if (Test-Path $buildDir) {
    Remove-Item -Recurse -Force $buildDir
}
New-Item -ItemType Directory -Force -Path $buildDir, "$buildDir\gen", "$buildDir\obj", "$buildDir\dex" | Out-Null

$resDir = Join-Path $scriptDir "src\main\res"
$assetsDir = Join-Path $scriptDir "src\main\assets"
$manifest = Join-Path $scriptDir "src\main\AndroidManifest.xml"
$javaSrc = Join-Path $scriptDir "src\main\java\com\gamingrig\controller"

Write-Host "1. Compiling Android Resources with aapt2..."
$resZip = Join-Path $buildDir "res.zip"
& $aapt2 compile --dir $resDir -o $resZip
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "2. Linking resources and generating R.java..."
$unalignedApk = Join-Path $buildDir "unaligned.apk"
& $aapt2 link -I $platformJar `
    --min-sdk-version 26 `
    --target-sdk-version 35 `
    --manifest $manifest `
    -A $assetsDir `
    --java "$buildDir\gen" `
    -o $unalignedApk `
    --auto-add-overlay `
    $resZip
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "3. Compiling Java sources with javac..."
$javaFiles = Get-ChildItem -Recurse -Filter "*.java" "$scriptDir\src\main\java", "$buildDir\gen" | ForEach-Object { $_.FullName }
& $javac -source 8 -target 8 `
    -bootclasspath $platformJar `
    -cp "$buildDir\gen" `
    -d "$buildDir\obj" `
    $javaFiles
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "4. Converting bytecode to Dalvik Executable (classes.dex) with d8..."
$classFiles = Get-ChildItem -Recurse -Filter "*.class" "$buildDir\obj" | ForEach-Object { $_.FullName }
& $d8 --release --output "$buildDir\dex" --lib $platformJar $classFiles
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "5. Adding classes.dex to APK package..."
$dexFile = Join-Path "$buildDir\dex" "classes.dex"
Push-Location "$buildDir\dex"
try {
    & $jar -uf $unalignedApk "classes.dex"
} finally {
    Pop-Location
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "6. Aligning APK with zipalign..."
$finalApk = Join-Path $scriptDir "CockpitController.apk"
if (Test-Path $finalApk) { Remove-Item -Force $finalApk }
& $zipalign -f -p 4 $unalignedApk $finalApk
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "7. Signing APK with apksigner..."
$keystore = Join-Path $scriptDir "debug.keystore"
if (-not (Test-Path $keystore)) {
    Write-Host "Generating debug.keystore..."
    & $keytool -genkeypair -v -keystore $keystore -storepass android -alias androiddebugkey -keypass android -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Android Debug,O=Android,C=US"
}
& $apksigner sign --ks $keystore --ks-pass pass:android --key-pass pass:android $finalApk
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $apksigner verify $finalApk
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "=== SUCCESS: Built signed APK ==="
Get-Item $finalApk | Select-Object Name, Length, LastWriteTime
