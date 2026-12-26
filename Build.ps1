param([switch]$Test,[switch]$Package,[string]$SignThumbprint,[switch]$UseSignedHelper,[switch]$StoreBuild)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
# The manifest is the single source for assembly, installer and GitHub release versions.
$manifest = [xml](Get-Content -LiteralPath 'app.manifest' -Raw)
$version = [version]$manifest.assembly.assemblyIdentity.version
$number = $version.ToString(3)
if ($version.Major -gt 255 -or $version.Minor -gt 255 -or $version.Build -lt 0 -or $version.Build -gt 65535 -or $version.Revision -ne 0) {throw 'Use a valid three-part MSI version with a zero revision.'}
$product = 'RUST OPTIMIZER'
$exe = 'Rust Optimizer.exe'
New-Item -ItemType Directory -Path 'obj' -Force | Out-Null
$releaseSource='obj\Release.g.cs'
$storeFlag='false'
if ($StoreBuild) {
    if ($Package -or $UseSignedHelper -or $SignThumbprint) {throw 'Use Store.ps1 to prepare the Store package separately.'}
    New-Item -ItemType Directory -Path 'obj\store' -Force | Out-Null
    $exe='obj\store\RustOptimizer.exe'
    $releaseSource='obj\store\Release.g.cs'
    $storeFlag='true'
}
function Set-ReleaseSignature([string]$Path) {
    if (!$SignThumbprint) {return}
    $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SignThumbprint"
    if (!$cert.HasPrivateKey) { throw 'Code signing requires a private key.' }
    $signed = Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
    if ($signed.Status -ne 'Valid' -or !$signed.TimeStamperCertificate) {throw "Unable to sign and timestamp $Path."}
}
if ($UseSignedHelper) {
    if ($SignThumbprint -or $Package) {throw 'Use the separate packaging stage for SignPath.'}
    $scriptFile = 'obj\signed-helper\Ethernet.ps1'
    & '.\signpath\Check.ps1' -Files $scriptFile
    $original = (Get-Content 'Ethernet.ps1' -Encoding UTF8 -Raw).Replace([string][char]13,'').TrimEnd()
    $returned = (Get-Content $scriptFile -Encoding UTF8 -Raw).Replace([string][char]13,'') -split '(?m)^# SIG # Begin signature block$',2
    if ($returned.Count -ne 2 -or $returned[0].TrimEnd() -cne $original) {throw 'Signed helper differs from the reviewed source.'}
} else {
    $scriptFile = 'Ethernet.ps1'
}
$helperHash=''
if (!$StoreBuild) {
    Copy-Item -LiteralPath $scriptFile -Destination 'obj\Ethernet.ps1' -Force
    Set-ReleaseSignature 'obj\Ethernet.ps1'
    $helperHash = (Get-FileHash -LiteralPath 'obj\Ethernet.ps1' -Algorithm SHA256).Hash
}
@"
using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("$product")]
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyCompany("Plokasmo")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Plokasmo")]
[assembly: AssemblyVersion("$version")]
[assembly: AssemblyFileVersion("$version")]
namespace RustV3 {
    internal static class Release {
        internal const string Number="$number";
        internal const string Title="$product";
        internal static readonly bool Store=$storeFlag;
        internal const string HelperHash="$helperHash";
    }
}
"@ | Set-Content -LiteralPath $releaseSource -Encoding UTF8
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$refs = @('/r:System.Xaml.dll','/r:System.Core.dll')
foreach ($library in 'WindowsBase','PresentationCore','PresentationFramework') {
    $refs += "/r:$framework\WPF\$library.dll"
}
Add-Type -AssemblyName System.Drawing
$bitmap = [System.Drawing.Bitmap]::new(64,64)
$canvas = [System.Drawing.Graphics]::FromImage($bitmap)
$canvas.SmoothingMode = 'AntiAlias'
$canvas.Clear([System.Drawing.Color]::FromArgb(238,73,49))
$points = foreach($p in @('16,12','46,12','53,20','50,32','40,37','49,52','36,52','26,33','40,27','41,22','24,22','18,52','7,52')){
    $x,$y = $p.Split(',')
    [System.Drawing.Point]::new([int]$x,[int]$y)
}
$canvas.FillPolygon([System.Drawing.Brushes]::Black,[System.Drawing.Point[]]$points)
$ico = [System.Drawing.Icon]::FromHandle($bitmap.GetHicon())
$outFile = [IO.File]::Create((Join-Path $PSScriptRoot 'Optimizer.ico'))
try { $ico.Save($outFile) } finally { $outFile.Dispose(); $ico.Dispose(); $bitmap.Dispose(); $canvas.Dispose() }
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/resource:Main.xaml,Main.xaml','/win32icon:Optimizer.ico','/win32manifest:app.manifest') + $refs + @('SystemInfo.cs','Profiles.cs','Scene.cs','App.cs','Dialogs.cs','Tuning.cs','Dashboard.cs','Health.cs','Benchmark.cs')
$common += @('Comparison.cs','RustConsole.cs','AutoBench.cs','WindowsOptions.cs','PcAndSteam.cs','SteamConfig.cs','Recommended.cs')
$common += @('Ethernet.cs','LinkBenchmark.cs','ServerTarget.cs','/r:System.Runtime.Serialization.dll','Activity.cs','Updates.cs')
$common += @('WipeBoard.cs','WipeDay.cs',$releaseSource,'InterfaceModes.cs')
if ($StoreBuild) { $common += '/define:STORE' }
$common += @('CustomProfiles.cs','ProfileEditor.cs','/r:System.Xml.Linq.dll')
$common += @('Crosshair.cs','CrosshairOverlay.cs','CrosshairPage.cs','PixelEditor.cs')
$common += @('ErrorViewer.cs','Bindings.cs','BindsPage.cs','NewEngine.cs')
& $compiler '/target:winexe' "/out:$exe" @common
if ($LASTEXITCODE) {throw 'App compilation failed.'}
Set-ReleaseSignature $exe
if ($Test) {
    if ($StoreBuild) {
        & $compiler '/target:exe' '/main:RustV3.StoreChecks' '/out:obj\store\StoreChecks.exe' @common StoreChecks.cs
    } else {
        & $compiler '/target:exe' '/main:RustV3.Tests' '/out:Checks.exe' @common Tests.cs DiagnosticsTests.cs BindTests.cs
    }
    if ($LASTEXITCODE) {throw 'Test compilation failed.'}
    if ($StoreBuild) { & '.\obj\store\StoreChecks.exe' } else { & '.\Checks.exe' }
    if ($LASTEXITCODE) {throw 'Checks failed.'}
}
if ($Package) {
    & '.\Package.ps1' -SignThumbprint $SignThumbprint
    & '.\Publish.ps1' -Prepare
}
