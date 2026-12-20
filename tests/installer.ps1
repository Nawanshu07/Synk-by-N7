$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
if (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Synk.N7.Desktop_is1'){throw 'Use a test account without Synk installed'}
if (Get-Process Synk -ErrorAction SilentlyContinue) {throw 'Close Synk before this test'}
$qa=Join-Path (Resolve-Path build).Path ('Installer Test '+[guid]::NewGuid())
$group='Synk-QA-'+[guid]::NewGuid()
function Invoke-SynkTestProcess ($File,$Parameters) {
 $p=Start-Process -FilePath $File -WindowStyle Hidden -ArgumentList $Parameters -PassThru
 if(!$p.WaitForExit(90000)){throw "$File timed out"}
 if($p.ExitCode -ne 0){throw "$File returned $($p.ExitCode)"}
}
foreach ($pass in 1,2){
 Invoke-SynkTestProcess "$PWD\dist\Synk-Setup-x64.exe" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR=`"$qa`" /GROUP=$group /NOICONS /LOG=`"$PWD\build\install-$pass.log`""
 Get-ChildItem build\portable -Recurse -File | ForEach-Object {
   $relative=$_.FullName.Substring((Resolve-Path build\portable).Path.Length+1)
   if((Get-FileHash $_.FullName).Hash -ne (Get-FileHash (Join-Path $qa $relative)).Hash){throw "Mismatch for $relative"}
 }
 Write-Host "Install $pass matches the packaged files"
}
try {Invoke-SynkTestProcess "$qa\Synk.exe" '--smoke-test'; Write-Host 'Installed editor opened'}
finally {
 Invoke-SynkTestProcess "$qa\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
 Start-Sleep -Seconds 2
 if(Test-Path "$qa\Synk.exe"){throw 'Uninstall incomplete'}
 Write-Host 'Uninstalled test copy'
}
