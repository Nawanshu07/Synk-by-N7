param([string]$Compiler="$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference='Stop'
$env:PSModulePath = "$PSHOME\Modules;$env:PSModulePath"
Set-Location (Split-Path -Parent $PSScriptRoot)
$uninstall='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$real="$uninstall\Synk.N7.Desktop_is1"
$qaKey="$uninstall\Synk.N7.SetupTest_is1"
if (Test-Path $qaKey) { throw 'Remove the previous QA installation before testing' }
$before=(Get-ItemProperty $real -ErrorAction SilentlyContinue).UninstallString
if (!(Test-Path $Compiler)) { $Compiler=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe' }
& .\installer\embed-openssh.ps1
& $Compiler /Q /DSynkTest installer\Synk.iss
if ($LASTEXITCODE) { throw 'QA setup compilation failed' }
$qa=Join-Path (Resolve-Path build).Path ('Installer Test '+[guid]::NewGuid())
$group='Synk-QA-'+[guid]::NewGuid()
function Invoke-SynkTestProcess ($File,$Parameters) {
  $p=Start-Process -FilePath $File -WindowStyle Hidden -ArgumentList $Parameters -PassThru
  if(!$p.WaitForExit(90000)){throw "$File timed out"}
  if($p.ExitCode -ne 0){throw "$File returned $($p.ExitCode)"}
}
try {
  foreach ($pass in 1,2) {
    $arguments='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS /DIR="{0}" /GROUP={1} /LOG="{2}\build\install-{3}.log"' -f $qa,$group,$PWD,$pass
    Invoke-SynkTestProcess "$PWD\build\Synk-QA.exe" $arguments
    if (!(Test-Path $qaKey)) { throw 'QA registration missing' }
    Get-ChildItem build\portable -Recurse -File | ForEach-Object {
      $relative=$_.FullName.Substring((Resolve-Path build\portable).Path.Length+1)
      if((Get-FileHash $_.FullName).Hash -ne (Get-FileHash (Join-Path $qa $relative)).Hash){throw "Mismatch for $relative"}
    }
    Write-Host "Install $pass matches the packaged files"
  }
  Invoke-SynkTestProcess "$qa\Synk.exe" '--smoke-test'
  Write-Host 'Installed editor opened'
} finally {
  if ((Test-Path $qaKey) -and (Test-Path "$qa\unins000.exe")) {
    Invoke-SynkTestProcess "$qa\unins000.exe" '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
    Start-Sleep -Seconds 2
  }
  if ((Test-Path $qaKey) -or (Test-Path "$qa\Synk.exe")) {throw 'Uninstall incomplete'}
  if ($before -ne (Get-ItemProperty $real -ErrorAction SilentlyContinue).UninstallString) {throw 'Production registration changed'}
  Write-Host 'Uninstalled test copy'
}
