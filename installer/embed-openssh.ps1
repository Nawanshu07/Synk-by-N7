# Build the argument from trusted source at compile time, never from the installed files.
$script = Get-Content -Raw -LiteralPath "$PSScriptRoot\openssh.ps1"
[void][scriptblock]::Create($script)
$encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($script))
$chunks = [regex]::Matches($encoded, '.{1,160}') | ForEach-Object { "    '$($_.Value)'" }
("function OpenSSHCommand(): String;","begin","  Result :=",($chunks -join " +`r`n"),";","end;") | Set-Content "$PSScriptRoot\..\build\openssh.iss" -Encoding ascii
