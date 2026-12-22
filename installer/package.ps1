param([string]$Compiler="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
$env:PSModulePath = "$PSHOME\Modules;$env:PSModulePath"
Set-Location (Split-Path -Parent $PSScriptRoot)
if (!(Test-Path $Compiler)) { $Compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
$stage=Join-Path $PWD 'build\portable'
if(Test-Path $stage){
  # Only package the explicit file list, never leftovers from another build.
  $archive=Join-Path $PWD ('build\stage-'+[guid]::NewGuid())
  Move-Item -LiteralPath $stage -Destination $archive
}
New-Item -ItemType Directory -Force "$stage\docs","$stage\runtime\web","$stage\Android",dist\Extras | Out-Null
Copy-Item build\Synk.exe,build\Synk.exe.config,README.md,'docs\Start Here.txt' -Destination $stage
Copy-Item docs\Automations.md,docs\desktop.png -Destination "$stage\docs"
Copy-Item build\Synk-Android.apk -Destination "$stage\Android"
$bootstrap = 'build\MicrosoftEdgeWebview2Setup.exe'
if (!(Test-Path $bootstrap)) {
  Invoke-WebRequest -UseBasicParsing 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrap
}
$signature = Get-AuthenticodeSignature -FilePath $bootstrap
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '(^|, )CN=Microsoft Corporation(,|$)') {
  throw 'WebView2 bootstrapper must be signed by Microsoft'
}
Copy-Item build\runtime\hub.cjs,build\runtime\node.exe,build\runtime\Microsoft.Web.WebView2.Core.dll,build\runtime\Microsoft.Web.WebView2.Wpf.dll,build\runtime\WebView2Loader.dll -Destination "$stage\runtime"
New-Item -ItemType Directory "$stage\runtime\node_modules" | Out-Null
Copy-Item build\runtime\node_modules\node-pty -Destination "$stage\runtime\node_modules" -Recurse
Copy-Item build\runtime\web\app.css,build\runtime\web\app.js,build\runtime\web\index.html,build\runtime\web\icon.svg,build\runtime\web\synk.svg,build\runtime\web\synk-dark.svg,build\runtime\web\favicon.png -Destination "$stage\runtime\web"
$fonts = [regex]::Matches((Get-Content build\runtime\web\app.css -Raw), '[\w-]+\.woff2') | ForEach-Object Value | Sort-Object -Unique
if (!$fonts) { throw 'Could not locate bundled web fonts' }
foreach ($font in $fonts) {
  Copy-Item "build\runtime\web\$font" -Destination "$stage\runtime\web"
}
$nodeVersion=& .\build\runtime\node.exe --version
Invoke-WebRequest -UseBasicParsing "https://raw.githubusercontent.com/nodejs/node/$nodeVersion/LICENSE" -OutFile "build\node-LICENSE.txt"
node installer/notices.cjs
if($LASTEXITCODE){throw 'Notices failed'}
Add-Type -AssemblyName System.Drawing
function Write-SynkWizardBitmap([string]$name,[int]$w,[int]$h,[int]$size,[string]$color){
  $bitmap=[Drawing.Bitmap]::new($w,$h,[Drawing.Imaging.PixelFormat]::Format24bppRgb)
  $graphics=[Drawing.Graphics]::FromImage($bitmap)
  $icon=[Drawing.Image]::FromFile((Resolve-Path 'brand\Synk.png').Path)
  try{
    $graphics.Clear([Drawing.ColorTranslator]::FromHtml($color))
    $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.DrawImage($icon,[int](($w-$size)/2),[int](($h-$size)/2),$size,$size)
    $bitmap.Save((Join-Path $PWD "build\$name.bmp"),[Drawing.Imaging.ImageFormat]::Bmp)
  }finally{$graphics.Dispose();$bitmap.Dispose();$icon.Dispose()}
}
Write-SynkWizardBitmap welcome 492 942 342 '#FFFEF0'
Write-SynkWizardBitmap header 165 174 134 '#FFFFFF'
& .\installer\embed-openssh.ps1
& $Compiler /Qp installer\Synk.iss
if ($LASTEXITCODE){throw 'Setup compiler failed'}
Compress-Archive -Path "$stage\*" -DestinationPath dist\Extras\Synk-Windows-Portable.zip -Force
Copy-Item build\Synk-Android.apk,'docs\Start Here.txt' -Destination dist -Force
$lines=foreach ($file in 'Synk-Windows-Setup.exe','Extras/Synk-Windows-Portable.zip','Synk-Android.apk'){
  $hash=(Get-FileHash "dist\$file" -Algorithm SHA256).Hash.ToLowerInvariant()
  "$hash  $file"
}
$lines | Set-Content dist\Extras\SHA256SUMS.txt -Encoding ascii
