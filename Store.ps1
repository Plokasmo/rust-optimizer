# Separate channel. A Store payload must never contain the GitHub updater or admin helper.
[CmdletBinding(DefaultParameterSetName='Preview')]
param(
    [Parameter(ParameterSetName='Preview')][switch]$Preview,
    [Parameter(Mandatory,ParameterSetName='Identity')][string]$IdentityPath
)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$real=$PSCmdlet.ParameterSetName -eq 'Identity'
if ($real) {
    $id=Get-Content -LiteralPath $IdentityPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($id.Name -isnot [string] -or $id.Name -cnotmatch '\A[a-zA-Z0-9.-]{3,50}\z' -or
        $id.Publisher -isnot [string] -or $id.Publisher -notmatch '\ACN=[^\r\n]{1,8189}\z' -or
        $id.PublisherDisplayName -isnot [string] -or [string]::IsNullOrWhiteSpace($id.PublisherDisplayName) -or
        $id.PublisherDisplayName.Length -gt 256 -or $id.Name -eq 'Plokasmo.RustOptimizerPreview' -or
        $id.Publisher -eq 'CN=Rust Optimizer Preview') {throw 'Use the three exact Product identity fields from Partner Center.'}
    [void][System.Security.Cryptography.X509Certificates.X500DistinguishedName]::new($id.Publisher)
    $folder='Store-upload'
} else {
    $id=[pscustomobject]@{Name='Plokasmo.RustOptimizerPreview';Publisher='CN=Rust Optimizer Preview';PublisherDisplayName='Preview only'}
    $folder='Store-preview'
}
$kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
$sdk=Get-ChildItem -LiteralPath $kits -Directory | Where-Object {
    $_.Name -match '^10\.0\.\d+\.0$' -and [version]$_.Name -ge [version]'10.0.19041.0' -and
    (Test-Path -LiteralPath (Join-Path $_.FullName 'x64\makeappx.exe'))
} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1
if (!$sdk) {throw 'Install the Windows 10 or 11 SDK with x64 MSIX packaging tools.'}
$tool=Join-Path $sdk.FullName 'x64\makeappx.exe'
$version=([xml](Get-Content -LiteralPath 'app.manifest' -Raw)).assembly.assemblyIdentity.version
if ([version]$version -lt [version]'1.0.0.0' -or ([version]$version).Revision -ne 0) {throw 'Store packages need a positive major version and zero revision.'}
.\Build.ps1 -Test -StoreBuild
$root=Join-Path $PSScriptRoot ('obj\store\pack-'+[guid]::NewGuid().ToString('N'))
$payload=Join-Path $root 'payload'
$assets=Join-Path $payload 'Assets'
$check=Join-Path $root 'verify'
$output=Join-Path $PSScriptRoot "dist\$folder"
$listing=Join-Path $output 'Listing'
New-Item -ItemType Directory -Force -Path $assets,$listing | Out-Null
$manifest=[xml]@'
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
 xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
 xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
 IgnorableNamespaces="uap rescap">
 <Identity Name="" Publisher="" Version="" ProcessorArchitecture="x64"/>
 <Properties>
  <DisplayName>RUST OPTIMIZER</DisplayName>
  <PublisherDisplayName/>
  <Logo>Assets\Logo50.png</Logo>
 </Properties>
 <Resources><Resource Language="en-US"/></Resources>
 <Dependencies>
  <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0"/>
 </Dependencies>
 <Applications>
  <Application Id="RustOptimizer" Executable="RustOptimizer.exe" EntryPoint="Windows.FullTrustApplication">
   <uap:VisualElements DisplayName="RUST OPTIMIZER" Description="Graphics profiles, benchmarks and shortcuts for the Steam edition of Rust."
    BackgroundColor="#17181B" Square150x150Logo="Assets\Logo150.png" Square44x44Logo="Assets\Logo44.png">
    <uap:DefaultTile Square310x310Logo="Assets\Logo310.png" Wide310x150Logo="Assets\WideLogo.png" />
   </uap:VisualElements>
  </Application>
 </Applications>
 <Capabilities><rescap:Capability Name="runFullTrust"/></Capabilities>
</Package>
'@
$manifest.Package.Identity.SetAttribute('Name',$id.Name)
$manifest.Package.Identity.SetAttribute('Publisher',$id.Publisher)
$manifest.Package.Identity.SetAttribute('Version',[string]$version)
$manifest.Package.Properties.PublisherDisplayName=$id.PublisherDisplayName
$manifest.Save((Join-Path $payload 'AppxManifest.xml'))
Copy-Item -LiteralPath 'obj\store\RustOptimizer.exe','PRIVACY.md','LICENSE' -Destination $payload
foreach($size in 44,50,150,310) {
    Copy-Item -LiteralPath "obj\store\Logo$size.png" -Destination $assets
}
Copy-Item -LiteralPath 'obj\store\Logo44.png' -Destination (Join-Path $assets 'Logo44.targetsize-44_altform-unplated.png')
Copy-Item -LiteralPath 'obj\store\WideLogo.png' -Destination $assets
foreach($file in '01-Play','02-Binds','03-Crosshair','04-Advanced','Logo300') {
    $name="obj\store\$file.png"
    $bitmap=[Drawing.Image]::FromFile((Resolve-Path $name).Path)
    try {
        if ($file -eq 'Logo300') {
            if ($bitmap.Width -ne 300 -or $bitmap.Height -ne 300) {throw 'Incorrect Store logo size.'}
        } elseif ($bitmap.Width -lt 1366 -or $bitmap.Height -lt 768) {throw "Screenshot too small: $file"}
    } finally { $bitmap.Dispose() }
    Copy-Item -LiteralPath $name -Destination $listing
}
Copy-Item -LiteralPath 'StoreListing.md' -Destination $listing
$archive=Join-Path $root 'RustOptimizer.msix'
& $tool pack /d $payload /p $archive /o /v | Tee-Object -FilePath "$root\pack.log" | Select-String 'error:|warning:|successfully'
if ($LASTEXITCODE) {throw "MakeAppx pack failed. Check $root\pack.log"}
& $tool unpack /p $archive /d $check /o /v | Tee-Object -FilePath "$root\unpack.log" | Select-String 'error:|warning:|successfully'
if ($LASTEXITCODE) {throw "MakeAppx unpack failed. Check $root\unpack.log"}
$verified=[xml](Get-Content -LiteralPath "$check\AppxManifest.xml" -Raw -Encoding UTF8)
if ($verified.Package.Identity.GetAttribute('Name') -cne $id.Name -or
    $verified.Package.Identity.Publisher -cne $id.Publisher -or $verified.Package.Identity.Version -ne $version -or
    $verified.Package.Properties.PublisherDisplayName -cne $id.PublisherDisplayName -or
    $verified.Package.Identity.ProcessorArchitecture -ne 'x64' -or
    $verified.Package.Applications.Application.Executable -cne 'RustOptimizer.exe') {throw 'Unexpected packaged identity or entry point.'}
foreach($entry in Get-ChildItem -LiteralPath $payload -Recurse -File) {
    $filename=$entry.FullName.Substring($payload.Length+1)
    if ((Get-FileHash -LiteralPath $entry.FullName).Hash -ne (Get-FileHash -LiteralPath (Join-Path $check $filename)).Hash) {throw "Unexpected file content: $filename"}
}
$programs=@(Get-ChildItem -LiteralPath $check -Recurse -File | Where-Object { $_.Extension -in '.exe','.msi','.ps1','.bat','.cmd','.dll' })
if ($programs.Count -ne 1 -or $programs[0].Name -cne 'RustOptimizer.exe') {throw 'Unexpected extra executable in MSIX.'}
$binary=[Text.Encoding]::Unicode.GetString([IO.File]::ReadAllBytes($programs[0].FullName))
if ($binary -match 'api\.github\.com/repos|powershell\.exe') {throw 'Unexpected external updater or helper reference in Store app.'}
$packageName=if ($real) {'RustOptimizer.msix'} else {'PREVIEW-ONLY.msix'}
Copy-Item -LiteralPath $archive -Destination (Join-Path $output $packageName) -Force
Copy-Item -LiteralPath 'STORE.md' -Destination $output
"Verified $packageName version $version for Windows x64, with one application and no external helpers."
if (!$real) {Write-Host 'Preview only. Do not install or upload. Rerun with the assigned Partner Center identity.'}
"Output $output"
