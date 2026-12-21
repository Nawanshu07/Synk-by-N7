# Simulate Windows optional features and services. Never call real machine setup commands.
$ErrorActionPreference = 'Stop'
$source = Get-Content "$PSScriptRoot\..\installer\openssh.ps1" -Raw
$mock = [scriptblock]::Create(($source -replace '(?m)^[$]env:PSModulePath.*','' -replace '\bexit ', 'return '))
function Get-Service {
    if ($case -eq 'running') { @{Status='Running'} }
    elseif ($case -eq 'custom' -or $calls.Contains('install')) { @{Status='Stopped'} }
}
function Get-NetFirewallRule {
    if ($case -eq 'custom') { @{Enabled='True';Profile='Any'} }
    elseif ($calls.Contains('install') -and $case -ne 'missing') { @{Enabled='True'} }
}
function Get-NetFirewallAddressFilter { @{RemoteAddress='Any'} }
function Add-WindowsCapability {
    if ($case -eq 'failed') { throw 'simulated failure' }
    $calls.Add('install')
    @{RestartNeeded=($case -eq 'restart')}
}
function Set-NetFirewallRule($Name,$Profile,$RemoteAddress,$Enabled) {
    $calls.Add("restrict $Profile $RemoteAddress")
}
function New-NetFirewallRule($Profile,$RemoteAddress,$LocalPort) {
    $calls.Add("create $Profile $RemoteAddress $LocalPort")
}
function Start-Service { $calls.Add('start') }
function Set-Service($StartupType) { $calls.Add($StartupType) }
function Get-CimInstance { @{ProcessId=123} }
function Get-NetTCPConnection($LocalPort,$OwningProcess) { $LocalPort -eq 22 -and $OwningProcess -eq 123 }
$expected = @{
    fresh='0 install restrict Private LocalSubnet start Automatic'
    missing='0 install create Private LocalSubnet 22 start Automatic'
    custom='31'
    running='0'
    failed='10'
    restart='20 install'
}
foreach($case in $expected.Keys) {
    $calls = New-Object 'System.Collections.Generic.List[string]'
    $result = & $mock
    $actual = (@($result) + $calls.ToArray()) -join ' '
    if ($actual -ne $expected[$case]) { throw "$case got $actual" }
    Write-Host "$case passed"
}
