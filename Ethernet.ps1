param([Guid]$AdapterId, [ValidateRange(0,3)][int]$Selection, [ValidateRange(-1,4)][int]$Target, [Guid]$SessionId=[Guid]::Empty)
# A positive sentinel avoids ambiguous negative arguments with Windows PowerShell -File.
if ($Target -eq 4) { $Target = -1 }
Write-Host 'RUST OPTIMIZER  |  Checking Ethernet settings. This window closes when the task finishes.'
$ErrorActionPreference = 'Stop'
$env:PSModulePath = Join-Path $PSHOME 'Modules'
$keys = @('*InterruptModeration', '*EEE')
function Read-EthernetProperties {
    $items = @(Get-NetAdapterAdvancedProperty -Name ([System.Management.Automation.WildcardPattern]::Escape($adapter.Name)) -AllProperties)
    $state = @{}
    foreach ($key in $keys) {
        $matchesForKey = @($items | Where-Object { $_.Name -eq $adapter.Name -and $_.RegistryKeyword -eq $key })
        if ($matchesForKey.Count -ne 1) { continue }
        $item = $matchesForKey[0]
        if ($item.RegistryValue.Count -eq 1 -and $item.RegistryValue[0] -in '0','1' -and
            $item.ValidRegistryValues -contains '0' -and $item.ValidRegistryValues -contains '1') {
            $state[$key] = $item
        }
    }
    return $state
}
function Get-EthernetBits($state) {
    $value = 0
    for ($i=0; $i -lt 2; $i++) {
        $key = $keys[$i]
        $bit = 1 -shl $i
        if (!$state.ContainsKey($key)) {
            if ($Selection -band $bit) { throw 'Property unavailable' }
        } elseif ($state[$key].RegistryValue[0] -eq '1') { $value = $value -bor $bit }
    }
    return $value
}
function Set-EthernetBits([int]$value) {
    $settings = Read-EthernetProperties
    $delta = ((Get-EthernetBits $settings) -bxor $value) -band $Selection
    if (!$delta) { return }
    for ($i=0; $i -lt 2; $i++) {
        if ($delta -band (1 -shl $i)) {
            $newValue = [string](($value -shr $i) -band 1)
            Set-NetAdapterAdvancedProperty -InputObject $settings[$keys[$i]] -RegistryValue $newValue -NoRestart -Confirm:$false
        }
    }
    if (((Get-EthernetBits (Read-EthernetProperties)) -bxor $value) -band $Selection) { throw 'Verification failed' }
    Restart-NetAdapter -InputObject $adapter -Confirm:$false
}
function Test-GameOpen {
    return [bool](Get-Process -Name RustClient,Rust,RustClient_EAC -ErrorAction SilentlyContinue)
}
$bench = $SessionId -ne [Guid]::Empty
try {
    Import-Module (Join-Path $PSHOME 'Modules\NetAdapter\NetAdapter.psd1')
    $cards = @(Get-NetAdapter -Physical | Where-Object { $_.InterfaceType -eq 6 -and [Guid]$_.InterfaceGuid -eq $AdapterId })
    if ($cards.Count -ne 1) { exit 10 }
    $adapter = $cards[0]
    $before = Read-EthernetProperties
    $supported = [int]$before.ContainsKey($keys[0]) + 2 * [int]$before.ContainsKey($keys[1])
    if (($Selection -band $supported) -ne $Selection) { exit 11 }
    $initial = Get-EthernetBits $before
    if (!$Selection) { exit (100 + 4 * $supported + $initial) }
    if (($bench -or $Target -lt 0) -and $adapter.Status -ne 'Up') { exit 10 }
    if ($bench -and ($Target -ne $initial -or $Selection -ne $supported)) { exit 11 }
    if ($Target -lt 0 -and ($initial -band $Selection) -ne $Selection) { exit 11 }
    if (Test-GameOpen) { exit 12 }
} catch { exit 13 }
if (!$bench) {
    try {
        Set-EthernetBits ([Math]::Max(0,$Target))
        exit 0
    } catch {
        if ($Target -lt 0) { try { Set-EthernetBits $initial } catch {} }
        exit 14
    }
}
# One approval, one physical adapter, two fixed properties. No command text crosses the pipe.
$pipe = $null
$changed = $false
try {
    $pipe = [IO.Pipes.NamedPipeClientStream]::new('.', $SessionId.ToString('N'), [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous, [Security.Principal.TokenImpersonationLevel]::Identification)
    $pipe.Connect(10000)
    $pipe.WriteByte(8 + $initial)
    $activeBits = $initial
    $request = [byte[]]::new(1)
    for ($step=0; $step -lt 10; $step++) {
        $pending = $pipe.ReadAsync($request,0,1)
        if (!$pending.Wait(90000) -or $pending.Result -ne 1) { throw 'Client disconnected' }
        $value = [int]$request[0]
        if (Test-GameOpen) { throw 'Rust started' }
        if ((Get-EthernetBits (Read-EthernetProperties)) -ne $activeBits) { throw 'Driver did not keep settings' }
        if ($value -eq 4 -and $changed) { exit 0 }
        if (($value -band $Selection) -ne $value) { throw 'Invalid setting' }
        $changed = $true
        Set-EthernetBits $value
        $activeBits = $value
        $pipe.WriteByte($value)
    }
    throw 'Trial limit reached'
} catch {
    try { if ($changed) { Set-EthernetBits $initial } } catch { exit 14 }
    exit 20
} finally { if ($null -ne $pipe) { $pipe.Dispose() } }
