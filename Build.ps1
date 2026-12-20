param([switch]$Test,[switch]$Package,[string]$SignThumbprint)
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
function Set-ReleaseSignature([string]$Path) {
    if (!$SignThumbprint) {return}
    $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SignThumbprint"
    if (!$cert.HasPrivateKey) { throw 'Code signing requires a private key.' }
    $signed = Set-AuthenticodeSignature -FilePath $Path -Certificate $cert -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
    if ($signed.Status -ne 'Valid' -or !$signed.TimeStamperCertificate) {throw "Unable to sign and timestamp $Path."}
}
Copy-Item -LiteralPath 'Ethernet.ps1' -Destination 'obj\Ethernet.ps1' -Force
Set-ReleaseSignature 'obj\Ethernet.ps1'
$helperHash = (Get-FileHash -LiteralPath 'obj\Ethernet.ps1' -Algorithm SHA256).Hash
@"
using System.Reflection;
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("$product")]
[assembly: AssemblyProduct("$product")]
[assembly: AssemblyCompany("Plokasmo")]
[assembly: AssemblyVersion("$version")]
[assembly: AssemblyFileVersion("$version")]
namespace RustV3 {
    internal static class Release {
        internal const string Number="$number";
        internal const string Title="$product";
        internal const string HelperHash="$helperHash";
    }
}
"@ | Set-Content -LiteralPath 'obj\Release.g.cs' -Encoding UTF8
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
$common += @('WipeBoard.cs','WipeDay.cs','obj\Release.g.cs')
& $compiler '/target:winexe' "/out:$exe" @common
if ($LASTEXITCODE) {throw 'App compilation failed.'}
Set-ReleaseSignature $exe
if ($Test) {
    & $compiler '/target:exe' '/main:RustV3.Tests' '/out:Checks.exe' @common Tests.cs
    if ($LASTEXITCODE) {throw 'Test compilation failed.'}
    & '.\Checks.exe'
    if ($LASTEXITCODE) {throw 'Checks failed.'}
}
if ($Package) {
    New-Item -ItemType Directory -Path 'dist' -Force | Out-Null
    if (!(Test-Path -LiteralPath 'obj\tools\wix.exe')) {
        $env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
        $env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
        dotnet tool install wix --tool-path obj\tools --version 4.0.6 --source https://api.nuget.org/v3/index.json
        if ($LASTEXITCODE) {throw 'WiX installation failed.'}
    }
    & '.\obj\tools\wix.exe' build Installer.wxs -arch x64 -d "AppVersion=$number" -intermediateFolder obj\wix -pdbtype none -o dist\RustOptimizer.msi
    if ($LASTEXITCODE) {throw 'MSI build failed.'}
    Set-ReleaseSignature 'dist\RustOptimizer.msi'
    Compress-Archive -LiteralPath $exe,'obj\Ethernet.ps1','README.md' -DestinationPath 'dist\RustOptimizer.zip' -Force
    $assets = @('RustOptimizer.msi','RustOptimizer.zip')
    $assets | ForEach-Object { (Get-FileHash -LiteralPath "dist\$_").Hash.ToLowerInvariant()+'  '+$_ } | Set-Content -LiteralPath 'dist\SHA256SUMS.txt' -Encoding ASCII
    Write-Output "Packaged $product $number in dist"
    & '.\Publish.ps1' -Prepare
}
