param([string]$ProjectRoot)
$ErrorActionPreference = 'Stop'
$writer = New-Object System.Resources.ResourceWriter (Join-Path $ProjectRoot '..\..\build\fonts.resources')
try {
    foreach ($font in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'assets\fonts') -Filter '*.ttf') {
        $stream = [IO.File]::OpenRead($font.FullName)
        $writer.AddResource(('assets/fonts/' + $font.Name.ToLowerInvariant()), $stream, $true)
    }
    $writer.Generate()
} finally { $writer.Dispose() }
