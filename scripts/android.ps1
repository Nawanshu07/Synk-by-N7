param(
    [string]$Sdk = "$env:LOCALAPPDATA\Android\Sdk",
    [string]$JavaHome = "C:\Program Files\Android\Android Studio\jbr"
)
$ErrorActionPreference = "Stop"
$env:PSModulePath = "$PSHOME\Modules;$env:PSModulePath"
$env:JAVA_HOME = $JavaHome
$root=Split-Path -Parent $PSScriptRoot
Set-Location $root
node scripts/bundle.cjs
if ($LASTEXITCODE){throw "Web build failed"}
if (!(Test-Path build\zxing.jar)){Invoke-WebRequest -UseBasicParsing https://repo.maven.apache.org/maven2/com/google/zxing/core/3.5.3/core-3.5.3.jar -OutFile build\zxing.jar}
if ((Get-FileHash build\zxing.jar).Hash -ne '8D8064C1636FDAEF7189DD9055C7D59950A8940A12F2293956446EC3C109FD82'){throw "Unexpected scanner package"}
$ssh = Join-Path $root "build\jsch.jar"
if (!(Test-Path $ssh)) { Invoke-WebRequest -UseBasicParsing https://repo.maven.apache.org/maven2/com/github/mwiede/jsch/2.28.9/jsch-2.28.9.jar -OutFile $ssh }
if ((Get-FileHash $ssh).Hash -ne 'C474D2EAEBC8B7D9FF019D9BEC37EDE5D8D9A102CEAE5FCEC39B79CEE0402C98') {throw 'Unexpected SSH library'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$jar = [IO.Compression.ZipFile]::OpenRead($ssh)
try {
    $notices = foreach ($entry in $jar.Entries | Where-Object FullName -Like 'META-INF/LICENSE*.txt') {
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $reader.ReadToEnd() } finally { $reader.Dispose() }
    }
    $notices += Get-Content -Raw node_modules/@xterm/xterm/LICENSE,node_modules/@xterm/addon-fit/LICENSE
    $notices | Set-Content build/runtime/web/terminal-licenses.txt -Encoding utf8
} finally { $jar.Dispose() }
$tools = Join-Path $Sdk "build-tools\36.0.0"
$android = Join-Path $Sdk "platforms\android-37.0\android.jar"
$main = Join-Path $root "android"
$build = Join-Path $root "build"
$classes = Join-Path $build "classes"
$generated = Join-Path $build "generated"
$dex = Join-Path $build "dex"
New-Item -ItemType Directory -Force -Path $build,$classes,$generated,$dex | Out-Null
function Invoke-BuildTool($Executable, [string[]]$Arguments) {
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable failed ($LASTEXITCODE)" }
}

Invoke-BuildTool "$tools\aapt2.exe" @("compile", "--dir", "$main\res", "-o", "$build\synk-res.zip")
Invoke-BuildTool "$tools\aapt2.exe" @("link", "-I", $android, "--manifest", "$main\AndroidManifest.xml", "--java", $generated, "--min-sdk-version", "26", "--target-sdk-version", "35", "--version-code", "18", "--version-name", "1.3.0-beta.16", "-o", "$build\resources.apk", "-A", "$build\runtime\web", "$build\synk-res.zip")
$sourceFiles = @(Get-ChildItem "$main",$generated -Recurse -Filter *.java | ForEach-Object FullName)
Invoke-BuildTool "$JavaHome\bin\javac.exe" (@("--release", "8", "-classpath", "$android;$build\zxing.jar;$ssh", "-encoding","UTF-8","-d", $classes) + $sourceFiles)
$classFiles = @(Get-ChildItem $classes -Recurse -Filter *.class | ForEach-Object FullName)
Invoke-BuildTool "$tools\d8.bat" (@("--min-api", "26", "--lib", $android, "--output", $dex) + $classFiles + @("$build\zxing.jar",$ssh))
Copy-Item "$build\resources.apk" "$build\unsigned.apk" -Force
Push-Location $dex
try { Invoke-BuildTool "$tools\aapt.exe" @("add", "$build\unsigned.apk", "classes.dex") } finally { Pop-Location }
Invoke-BuildTool "$tools\zipalign.exe" @("-f", "4", "$build\unsigned.apk", "$build\aligned.apk")
$key = Join-Path $build "debug.keystore"
if (!(Test-Path $key)) {
    Invoke-BuildTool "$JavaHome\bin\keytool.exe" @("-genkeypair", "-keystore", $key, "-storepass", "android", "-keypass", "android", "-alias", "androiddebugkey", "-keyalg", "RSA", "-keysize", "2048", "-validity", "10000", "-dname", "CN=Android Debug,O=Android,C=US")
}
$apk = Join-Path $build "Synk-Android.apk"
Invoke-BuildTool "$tools\apksigner.bat" @("sign", "--ks", $key, "--ks-pass", "pass:android", "--key-pass", "pass:android", "--out", $apk, "$build\aligned.apk")
Invoke-BuildTool "$tools\apksigner.bat" @("verify", "--verbose", $apk)
Write-Host "APK: $apk"
