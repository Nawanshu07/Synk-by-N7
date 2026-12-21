# Embedded at build time. Never elevate a script from a user-writable install directory.
$ErrorActionPreference = 'Stop'
$env:PSModulePath = "$PSHOME\Modules"
$capability = 'OpenSSH.Server~~~~0.0.1.0'
$rule = 'OpenSSH-Server-In-TCP'
$stage = 10
try {
    $service = Get-Service sshd -ErrorAction SilentlyContinue
    if ($service -and $service.Status -eq 'Running') { exit 0 }
    $existing = Get-NetFirewallRule -Name $rule -ErrorAction SilentlyContinue
    if (!$service) {
        Write-Host 'Synk is installing Microsoft OpenSSH Server. This can take several minutes.'
        $result = Add-WindowsCapability -Online -Name $capability
        if ($result.RestartNeeded) { exit 20 }
        $service = Get-Service sshd
    }
    $stage = 30
    if ($existing -and $existing.Enabled -eq 'True') {
        # Never broaden or silently narrow an existing administrator policy.
        $scope = $existing | Get-NetFirewallAddressFilter
        if ($existing.Profile -ne 'Private' -or ($scope.RemoteAddress -join ',') -ne 'LocalSubnet') { exit 31 }
    } elseif (!$existing) {
        $default = Get-NetFirewallRule -Name $rule -ErrorAction SilentlyContinue
        if ($default) {
            Set-NetFirewallRule -Name $rule -Profile Private -RemoteAddress LocalSubnet -Enabled True
        } else {
            New-NetFirewallRule -Name $rule -DisplayName 'OpenSSH Server (private LAN)' -Profile Private -RemoteAddress LocalSubnet -Protocol TCP -LocalPort 22 -Direction Inbound -Action Allow -Enabled True | Out-Null
        }
    } else { exit 31 }
    $stage = 40
    Start-Service sshd
    Set-Service sshd -StartupType Automatic
    $stage = 50
    for ($i=0; $i -lt 15; $i++) {
        $processId = (Get-CimInstance Win32_Service -Filter "Name='sshd'").ProcessId
        if ($processId -and (Get-NetTCPConnection -LocalPort 22 -State Listen -OwningProcess $processId -ErrorAction SilentlyContinue)) { exit 0 }
        Start-Sleep -Seconds 1
    }
} catch { Write-Warning $_ }
exit $stage
