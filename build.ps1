param(
    [string]$OutDir = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$src = Join-Path $PSScriptRoot 'KeyWatch.cs'
$exe = Join-Path $OutDir 'FS22KeyWatch.exe'

& $csc /nologo /target:exe /platform:anycpu /optimize+ `
    /out:$exe `
    /r:System.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $src

if ($LASTEXITCODE -ne 0) { throw "build failed ($LASTEXITCODE)" }
Write-Host "built: $exe"
