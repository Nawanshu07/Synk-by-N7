$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = '1.0.3537.50'
if (!(Test-Path build\wv\lib\net462\Microsoft.Web.WebView2.Core.dll)) {
    New-Item -ItemType Directory build -Force | Out-Null
    Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile build\wv.zip
    Expand-Archive build\wv.zip build\wv -Force
}
node build.cjs
if ($LASTEXITCODE) {throw 'Bundle failed'}
$lib = 'build\wv\lib\net462'
Copy-Item "$lib\Microsoft.Web.WebView2.Core.dll","$lib\Microsoft.Web.WebView2.WinForms.dll",'build\wv\runtimes\win-x64\native\WebView2Loader.dll',(Get-Command node.exe).Source -Destination build\runtime -Force
New-Item -ItemType Directory -Path runtime -Force | Out-Null
Copy-Item build\runtime\* -Recurse -Force -Destination runtime
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /win32icon:brand\Synk.ico /out:Synk.exe /reference:$lib\Microsoft.Web.WebView2.Core.dll /reference:$lib\Microsoft.Web.WebView2.WinForms.dll src\Window.cs
if ($LASTEXITCODE) {throw 'Windows build failed'}
Get-Item Synk.exe | Select-Object Name,Length
