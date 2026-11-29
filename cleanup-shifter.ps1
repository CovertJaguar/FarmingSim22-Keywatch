param(
    [int]$TimeoutHours = 24
)

$ErrorActionPreference = 'Stop'

$root = 'Q:\Games\FarmingSimulator2022'
$live = Join-Path $root 'inputBinding.xml'
$log  = Join-Path $root 'workbench\keywatch\shifter-cleanup.log'

function Log([string]$message) {
    "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $message" | Tee-Object -FilePath $log -Append
}

function Test-GameRunning {
    return [bool](Get-Process -Name 'FarmingSimulator2022Game' -ErrorAction SilentlyContinue)
}

Log 'shifter cleanup armed; waiting for FS22 to exit'

$deadline = (Get-Date).AddHours($TimeoutHours)
while ((Test-GameRunning) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 2
}

if (Test-GameRunning) {
    Log 'timeout: game still running; nothing changed'
    exit 2
}

Start-Sleep -Seconds 6
if (Test-GameRunning) {
    Log 'game restarted before the edit; nothing changed'
    exit 3
}

$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$bak = Join-Path $root ("inputBinding.xml.$stamp.cleanup.bak")
Copy-Item $live $bak
Log "backup: $bak"

[xml]$doc = Get-Content $live -Raw

$removals = New-Object System.Collections.ArrayList
foreach ($ab in $doc.inputBinding.actionBinding) {
    foreach ($b in $ab.binding) {
        if ($b.device -notlike '0_044F-B660-*') { continue }

        $drop = $false
        $tokens = @($b.input -split '\s+' | Where-Object { $_ })
        if ($tokens.Count -gt 1) { $drop = $true }
        elseif ($b.input -like 'AXIS_*') { $drop = $true }
        elseif ($b.input -match '^BUTTON_(\d+)$') {
            if ([int]$matches[1] -gt 8) { $drop = $true }
        }

        if ($drop) {
            [void]$removals.Add([pscustomobject]@{ Parent = $ab; Node = $b; Action = $ab.action; Input = $b.input })
        }
    }
}

foreach ($r in $removals) {
    [void]$r.Parent.RemoveChild($r.Node)
    Log ("removed {0,-24} {1}" -f $r.Action, $r.Input)
}

$doc.Save($live)

try {
    [xml]$check = Get-Content $live -Raw
    $left = @($check.inputBinding.actionBinding | ForEach-Object { $_.binding } | Where-Object { $_.device -like '0_044F-B660-*' })
    Log ("saved and validated; {0} binding(s) removed, {1} shifter binding(s) remain" -f $removals.Count, $left.Count)
}
catch {
    Log "ERROR: saved file does not parse: $($_.Exception.Message); restoring backup"
    Copy-Item $bak $live -Force
    exit 4
}

exit 0
