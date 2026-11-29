param(
    [int]$TimeoutHours = 24
)

$ErrorActionPreference = 'Stop'

$root = 'Q:\Games\FarmingSimulator2022'
$live = Join-Path $root 'inputBinding.xml'
$log  = Join-Path $root 'workbench\keywatch\shifter-remap.log'
$dev  = '0_044F-B660-0100-XFw/XEhJRCNWSURfMDQ0RiZQSURfQjY2MCM3JjE1MzIwYzA0JjEmMDAwMCN7NGQxZTU1YjItZjE2Zi0xMWNmLTg4Y2ItMDAxMTExMDAwMDMwfQA='

function Log([string]$message) {
    "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $message" | Tee-Object -FilePath $log -Append
}

function Test-GameRunning {
    return [bool](Get-Process -Name 'FarmingSimulator2022Game' -ErrorAction SilentlyContinue)
}

Log 'shifter remap armed; waiting for FS22 to exit'

$deadline = (Get-Date).AddHours($TimeoutHours)
while ((Test-GameRunning) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
if (Test-GameRunning) { Log 'timeout: game still running; nothing changed'; exit 2 }

Start-Sleep -Seconds 6
if (Test-GameRunning) { Log 'game restarted before the edit; nothing changed'; exit 3 }

$bak = Join-Path $root ("inputBinding.xml." + (Get-Date -Format 'yyyyMMdd_HHmmss') + ".shifter-remap.bak")
Copy-Item $live $bak
Log "backup: $bak"

[xml]$doc = Get-Content $live -Raw

# Drop every binding on the shifter
$removed = 0
foreach ($ab in $doc.inputBinding.actionBinding) {
    foreach ($b in @($ab.binding)) {
        if ($b.device -like '0_044F-B660-*') {
            [void]$ab.RemoveChild($b)
            $removed++
        }
    }
}
Log "removed $removed existing shifter binding(s)"

function Get-ActionNode([string]$name) {
    $node = $doc.inputBinding.actionBinding | Where-Object { $_.action -eq $name }
    if (-not $node) {
        $node = $doc.CreateElement('actionBinding')
        $node.SetAttribute('action', $name)
        [void]$doc.inputBinding.AppendChild($node)
    }
    return $node
}

function Add-ShifterBinding([System.Xml.XmlNode]$ab, [string]$buttonInput, [int]$slot) {
    $el = $doc.CreateElement('binding')
    $el.SetAttribute('device', $dev)
    $el.SetAttribute('input', $buttonInput)
    $el.SetAttribute('axisComponent', '+')
    $el.SetAttribute('neutralInput', '0')
    $el.SetAttribute('index', [string]$slot)
    [void]$ab.AppendChild($el)
}

# 1st..7th gear -> BUTTON_1..7
for ($n = 1; $n -le 7; $n++) {
    $ab = Get-ActionNode "SHIFT_GEAR_SELECT_$n"
    Add-ShifterBinding $ab "BUTTON_$n" 2
}

# Any forward gate also forces the driving direction forward
$pos = Get-ActionNode 'DIRECTION_CHANGE_POS'
for ($n = 1; $n -le 7; $n++) {
    Add-ShifterBinding $pos "BUTTON_$n" $n
}

# R gate forces reverse
$neg = Get-ActionNode 'DIRECTION_CHANGE_NEG'
Add-ShifterBinding $neg 'BUTTON_8' 1

$doc.Save($live)

try {
    [xml]$check = Get-Content $live -Raw
    $left = @($check.inputBinding.actionBinding | ForEach-Object { $_.binding } | Where-Object { $_.device -like '0_044F-B660-*' })
    Log ("saved and validated; {0} shifter binding(s) written" -f $left.Count)
    foreach ($ab in $check.inputBinding.actionBinding) {
        foreach ($b in $ab.binding) {
            if ($b.device -like '0_044F-B660-*') { Log ("  {0,-22} {1}" -f $ab.action, $b.GetAttribute('input')) }
        }
    }
}
catch {
    Log "ERROR: saved file does not parse: $($_.Exception.Message); restoring backup"
    Copy-Item $bak $live -Force
    exit 4
}

exit 0
