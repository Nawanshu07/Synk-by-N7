param([switch]$Tests)
$ErrorActionPreference = 'Stop'
$env:PSModulePath = "$PSHOME\Modules;$env:PSModulePath"
Set-Location (Split-Path -Parent $PSScriptRoot)
$version = '1.0.3537.50'
if (!(Test-Path build\wv\lib\net462\Microsoft.Web.WebView2.Core.dll)) {
    New-Item -ItemType Directory build -Force | Out-Null
    Invoke-WebRequest -UseBasicParsing "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile build\wv.zip
    Expand-Archive build\wv.zip build\wv -Force
}
if(!$Tests){node scripts/bundle.cjs; if ($LASTEXITCODE) {throw 'Bundle failed'}}
$lib = 'build\wv\lib\net462'
Copy-Item "$lib\Microsoft.Web.WebView2.Core.dll","$lib\Microsoft.Web.WebView2.Wpf.dll",'build\wv\runtimes\win-x64\native\WebView2Loader.dll',(Get-Command node.exe).Source -Destination build\runtime -Force
Copy-Item windows/Synk.exe.config -Destination build/Synk.exe.config -Force
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& .\windows\editor\embed-fonts.ps1 -ProjectRoot "$PWD\windows\editor"
$files=Get-ChildItem windows\editor\*.cs -Exclude Tests.cs | ForEach-Object FullName
$target='Synk'
$options=@('/target:winexe')
if($Tests){ $target='EditorTests'; $options=@('/target:exe','/main:Tests','/define:EDITOR_TESTS','windows\editor\Tests.cs') }
& "$fx\csc.exe" /nologo /platform:x64 /optimize+ /win32icon:brand\Synk.ico "/out:build\$target.exe" "/resource:build\fonts.resources,$target.g.resources" /resource:windows\editor\Main.xaml,Main.xaml /resource:windows\editor\Prompt.xaml,Prompt.xaml /resource:brand\Synk.png,Logo /resource:brand\Synk-dark.png,Wordmark /resource:windows\editor\assets\fonts\LICENSE.txt,InterLicense /r:Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Net.Http.dll "/r:$fx\WPF\PresentationCore.dll,$fx\WPF\PresentationFramework.dll,$fx\WPF\WindowsBase.dll" /reference:$lib\Microsoft.Web.WebView2.Core.dll /reference:$lib\Microsoft.Web.WebView2.Wpf.dll @options windows\Window.cs @files
if ($LASTEXITCODE) {throw 'Windows build failed'}
if($Tests){
    Copy-Item windows/Synk.exe.config build/EditorTests.exe.config -Force
    & .\build\EditorTests.exe
    if ($LASTEXITCODE) {throw 'Editor tests failed'}
}
Get-Item "build/$target.exe" | Select-Object Name,Length
