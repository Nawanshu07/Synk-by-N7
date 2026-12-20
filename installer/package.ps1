param([string]$Compiler="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
if (!(Test-Path $Compiler)) { $Compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
$stage=Join-Path $PWD 'build\portable'
if(Test-Path $stage){
  # Only package the explicit file list, never leftovers from another build.
  $archive=Join-Path $PWD ('build\stage-'+[guid]::NewGuid())
  Move-Item -LiteralPath $stage -Destination $archive
}
New-Item -ItemType Directory -Force "$stage\runtime\web",dist | Out-Null
Copy-Item Synk.exe,Synk.exe.config,README.md -Destination $stage
Copy-Item build\runtime\hub.cjs,build\runtime\node.exe,build\runtime\Microsoft.Web.WebView2.Core.dll,build\runtime\Microsoft.Web.WebView2.WinForms.dll,build\runtime\WebView2Loader.dll -Destination "$stage\runtime"
Copy-Item build\runtime\web\app.css,build\runtime\web\app.js,build\runtime\web\index.html,build\runtime\web\icon.svg,build\runtime\web\synk.svg,build\runtime\web\favicon.png -Destination "$stage\runtime\web"
$font=[regex]::Match((Get-Content build\runtime\web\app.css -Raw),'inter-latin-wght-normal-[\w-]+\.woff2').Value
if(!$font){throw 'Could not locate the bundled Inter font'}
Copy-Item "build\runtime\web\$font" -Destination "$stage\runtime\web"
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
Write-SynkWizardBitmap welcome 492 942 342 '#FFF4EE'
Write-SynkWizardBitmap header 165 174 134 '#FFFFFF'
& $Compiler /Qp installer\Synk.iss
if ($LASTEXITCODE){throw 'Setup compiler failed'}
Compress-Archive -Path "$stage\*" -DestinationPath dist\Synk-Portable-x64.zip -Force
Copy-Item Synk.apk dist\Synk.apk -Force
$lines=foreach ($file in 'Synk-Setup-x64.exe','Synk-Portable-x64.zip','Synk.apk'){
  $hash=(Get-FileHash "dist\$file" -Algorithm SHA256).Hash.ToLowerInvariant()
  "$hash  $file"
}
$lines | Set-Content dist\SHA256SUMS.txt -Encoding ascii
