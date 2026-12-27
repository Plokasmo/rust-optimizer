param(
    [ValidateSet('Local','Installer','Finish')][string]$Stage='Local',
    [string]$SignThumbprint
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$number = ([version]([xml](Get-Content 'app.manifest' -Raw)).assembly.assemblyIdentity.version).ToString(3)
$exe = 'obj\package\Rust Optimizer.exe'
$helper = 'obj\Ethernet.ps1'
$installer = 'dist\RustOptimizer.msi'
New-Item -ItemType Directory -Path 'dist','obj\package' -Force | Out-Null
# Ship the complete offline user guide under the existing installed file name.
Copy-Item -LiteralPath 'GUIDE.md' -Destination 'obj\package\README.md' -Force
if ($Stage -ne 'Local' -and $SignThumbprint) {throw 'Choose only one signing method.'}
if ($Stage -ne 'Finish') {
    $source = if ($Stage -eq 'Local') {'Rust Optimizer.exe'} else {'obj\signed-app\Rust Optimizer.exe'}
    Copy-Item -LiteralPath $source -Destination $exe -Force
}
if ($Stage -ne 'Local' -or $SignThumbprint) {
    & '.\signpath\Check.ps1' -Files @($helper,$exe)
}
$info = (Get-Item -LiteralPath $exe).VersionInfo
if ($info.ProductName -cne 'RUST OPTIMIZER' -or $info.CompanyName -cne 'Plokasmo' -or
    $info.OriginalFilename -cne 'Rust Optimizer.exe' -or $info.ProductVersion -ne "$number.0" -or $info.FileVersion -ne "$number.0") {
    throw 'The executable metadata must match the signing policy and app.manifest.'
}
if ($Stage -ne 'Finish') {
    if (!(Test-Path -LiteralPath 'obj\tools\wix.exe')) {
        $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
        $env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
        dotnet tool install wix --tool-path obj\tools --version 4.0.6 --source https://api.nuget.org/v3/index.json
        if ($LASTEXITCODE) {throw 'WiX installation failed.'}
    }
    & '.\obj\tools\wix.exe' build Installer.wxs -arch x64 -d "AppVersion=$number" -intermediateFolder obj\wix -pdbtype none -o $installer
    if ($LASTEXITCODE) {throw 'MSI build failed.'}
    if ($SignThumbprint) {Set-ReleaseSignature $installer}
} else {
    Copy-Item -LiteralPath 'obj\signed-installer\RustOptimizer.msi' -Destination $installer -Force
}

# Check the actual embedded files as well as MSI properties before signing or shipping.
$inspect = Join-Path 'obj' ('inspect-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $inspect | Out-Null
& '.\obj\tools\wix.exe' msi decompile $installer -o "$inspect\installer.wxs" -x "$inspect\extracted"
if ($LASTEXITCODE) {throw 'MSI extraction failed.'}
$msi = ([xml](Get-Content -LiteralPath "$inspect\installer.wxs" -Raw)).Wix.Package
if ($msi.Name -cne 'RUST OPTIMIZER' -or $msi.Version -ne $number -or $msi.Manufacturer -cne 'Plokasmo' -or
    $msi.Scope -ne 'perUser' -or $msi.UpgradeCode -ne '{BDDB1984-2892-4E66-9FAC-9E9B2D474AE1}' -or !$msi.MajorUpgrade -or $msi.CustomAction) {
    throw 'Unexpected installer metadata or upgrade settings.'
}
# Verify the compiled MSI, including independently signed packages.
$ui = $msi.InstallUISequence.Show
$success = @($ui | Where-Object OnExit -eq 'success')
$finish = $msi.UI.Dialog | Where-Object Id -eq 'SetupComplete'
$repair = $msi.UI.Dialog | Where-Object Id -eq 'SetupRepair'
if ($success.Count -ne 1 -or $success[0].Dialog -ne 'SetupComplete' -or
    $success[0].Condition -ne 'NOT REMOVE AND NOT UPGRADINGPRODUCTCODE' -or
    $finish.Control.Id -notcontains 'Finish' -or $finish.Control.Text -notcontains '[ProductName] [ProductVersion] is installed for your Windows account.' -or
    $repair.Control.Publish.Property -notcontains 'REINSTALL' -or
    ($ui | Where-Object OnExit -eq 'error').Dialog -ne 'SetupFailed' -or
    ($ui | Where-Object Dialog -eq 'SetupProgress').Before -ne 'ExecuteAction') {
    throw 'Missing or unsafe installation confirmation, progress or repair UI.'
}
Write-Output 'Verified installer success, repair, progress and failure dialogs.'
$payload = @($exe,$helper,'obj\package\README.md','LICENSE','PRIVACY.md')
$records = @($msi.SelectNodes(".//*[local-name()='File']"))
if ($records.Count -ne $payload.Count) {throw 'Unexpected MSI file count.'}
foreach ($file in $payload) {
    $record = @($records | Where-Object { $_.GetAttribute('Name') -ceq [IO.Path]::GetFileName($file) })
    if ($record.Count -ne 1) {throw "Missing or duplicate MSI file $file"}
    $embedded = Join-Path "$inspect\extracted\File" $record[0].GetAttribute('Id')
    if ((Get-FileHash -LiteralPath $file).Hash -ne (Get-FileHash -LiteralPath $embedded).Hash) {throw "MSI payload changed for $file"}
}
if ($Stage -eq 'Installer') {return}
if ($Stage -eq 'Finish' -or $SignThumbprint) {
    & '.\signpath\Check.ps1' -Files @($helper,$exe,$installer)
}
Compress-Archive -LiteralPath $payload -DestinationPath 'dist\RustOptimizer.zip' -Force
$assets = @('RustOptimizer.msi','RustOptimizer.zip')
$assets | ForEach-Object { (Get-FileHash -LiteralPath "dist\$_").Hash.ToLowerInvariant()+'  '+$_ } | Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Encoding ASCII
Write-Output "Packaged RUST OPTIMIZER $number in dist"
