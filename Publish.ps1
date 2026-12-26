# Run without arguments to verify the local bundle. Only -Publish contacts GitHub.
param([switch]$Publish,[switch]$Prepare)
$ErrorActionPreference = 'Stop'
if ($Prepare -and $Publish) { throw 'Prepare and publish are separate steps.' }
$repo = 'Plokasmo/rust-optimizer'
$source = @(
    '.gitattributes','.gitignore','README.md','PUBLISH.md','Build.ps1','Publish.ps1',
    'LICENSE','SIGNING.md','PRIVACY.md','SECURITY.md','Package.ps1',
    'signpath\Check.ps1','signpath\app.xml','signpath\helper.xml','signpath\installer.xml',
    'app.manifest','Installer.wxs','Main.xaml','Ethernet.ps1','Activity.cs','App.cs',
    'CustomProfiles.cs','ProfileEditor.cs',
    'Crosshair.cs','CrosshairOverlay.cs','CrosshairPage.cs','PixelEditor.cs',
    'ErrorViewer.cs','DiagnosticsTests.cs',
    'Bindings.cs','BindsPage.cs','BindTests.cs','NewEngine.cs',
    'InterfaceModes.cs','Store.ps1','StoreChecks.cs','STORE.md','StoreListing.md',
    'GUIDE.md','CONTRIBUTING.md','docs\game-profile.png','docs\crosshair.png','docs\errors.png','docs\binds.png','docs\simple.png','docs\new-engine.png',
    'AutoBench.cs','Benchmark.cs','Comparison.cs','Dashboard.cs','Dialogs.cs','Ethernet.cs',
    'Health.cs','LinkBenchmark.cs','PcAndSteam.cs','Profiles.cs','Recommended.cs','RustConsole.cs',
    'Scene.cs','ServerTarget.cs','SteamConfig.cs','SystemInfo.cs','Tests.cs','Tuning.cs',
    'Updates.cs','WindowsOptions.cs','WipeBoard.cs','WipeDay.cs'
)
$assets = @('dist\RustOptimizer.msi','dist\RustOptimizer.zip','dist\SHA256SUMS.txt')
function Get-BundleHash([string]$Path) {
    $file = Get-Item -LiteralPath (Join-Path $PSScriptRoot $Path) -Force
    if ($file.PSIsContainer -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "Unexpected link or directory at $Path"}
    (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}
function Invoke-ReleaseCommand([string]$Program,[string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE) {throw "$Program failed. No force push or release replacement was attempted."}
}
$manifest = [xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'app.manifest'))
$number = ([version]$manifest.assembly.assemblyIdentity.version).ToString(3)
$tag = "v$number"
$checks = Get-Content -LiteralPath (Join-Path $PSScriptRoot $assets[2])
foreach ($asset in $assets[0..1]) {
    if ($checks -cnotcontains ((Get-BundleHash $asset)+'  '+[IO.Path]::GetFileName($asset))) {throw "Checksum mismatch for $asset"}
}
$snapshot = @($source+$assets | ForEach-Object { (Get-BundleHash $_)+'  '+$_ })
$index = Join-Path $PSScriptRoot 'dist\bundle.txt'
if ($Prepare) {
    $snapshot | Set-Content -LiteralPath $index -Encoding ASCII
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $path = Join-Path $PSScriptRoot 'dist\Rust Optimizer - Publish.zip'
    $stream = [IO.File]::Open($path,[IO.FileMode]::Create,[IO.FileAccess]::Write)
    $archive = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in $source+$assets+'dist\bundle.txt') {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,(Join-Path $PSScriptRoot $file),$file.Replace('\','/')) | Out-Null
        }
    } finally { $archive.Dispose() }
    Write-Output "Prepared $path"
}
if (Compare-Object -ReferenceObject $snapshot -DifferenceObject (Get-Content -LiteralPath $index) -CaseSensitive) {
    throw 'The source or release files changed. Run .\Build.ps1 -Test -Package again.'
}
Write-Output "Verified $($source.Count) public source files and $($assets.Count) release assets for $repo $tag."
if (!$Publish) {Write-Output 'Local only. No GitHub connection or publication.';return}

# Only the reviewed documentation images belong in the public snapshot.
# Use a fresh clone to keep local captures, logs and Steam data out of Git.
Get-Command gh,git -CommandType Application | Out-Null
$login = Invoke-ReleaseCommand 'gh' @('api','--hostname','github.com','user','--jq','.login')
if ($login -cne 'Plokasmo') {throw 'Sign in to github.com with the Plokasmo account first.'}
$remote = "github.com/$repo"
$visibility = & gh repo view $remote --json visibility --jq .visibility
if ($LASTEXITCODE) {
    if ($env:GH_HOST -and $env:GH_HOST -ne 'github.com') {throw 'Set GH_HOST to github.com before creating this repository.'}
    Invoke-ReleaseCommand 'gh' @('repo','create',$repo,'--public','--description','A Windows companion for Rust (the game). Compare FPS and 1% lows, tune graphics, manage Steam launch options and track server wipes.')
    $visibility = Invoke-ReleaseCommand 'gh' @('repo','view',$remote,'--json','visibility','--jq','.visibility')
}
if ($visibility -ne 'PUBLIC') { throw 'The target must be public. Its visibility has not been changed.' }
$clone = Join-Path $PSScriptRoot ('obj\publish-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $clone | Out-Null
Invoke-ReleaseCommand 'git' @('clone',"https://github.com/$repo.git",$clone)
Push-Location -LiteralPath $clone
try {
    $tracked = @(Invoke-ReleaseCommand 'git' @('ls-files'))
    if ($tracked.Count -and $tracked -notcontains 'Installer.wxs' -and ($tracked.Count -gt 1 -or $tracked[0] -ne 'README.md')) {
        throw 'This repository already contains another project. Review it before publishing.'
    }
    $tags = @(Invoke-ReleaseCommand 'git' @('tag','--list'))
    foreach ($existing in $tags) {
        if ($existing -match '^v(\d+\.\d+\.\d+)$' -and ([version]$Matches[1] -ge [version]$number)) {
            throw 'An equal or newer release tag already exists. Review the version before publishing.'
        }
    }
    foreach ($directory in 'signpath','docs') {
        if ((Test-Path -LiteralPath $directory) -and ((Get-Item -LiteralPath $directory -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected directory link at $directory"
        }
        New-Item -ItemType Directory -Force -Path $directory | Out-Null
    }
    foreach ($file in $source) {
        if (Test-Path -LiteralPath $file) {
            $entry=Get-Item -LiteralPath $file -Force
            if ($entry.PSIsContainer -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "Unexpected remote path $file"}
        }
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $file -Force
    }
    Invoke-ReleaseCommand 'git' (@('add','--')+$source)
    if (Invoke-ReleaseCommand 'git' @('diff','--cached','--name-only')) {
        Invoke-ReleaseCommand 'git' @('-c','user.name=Plokasmo','-c','user.email=Plokasmo@users.noreply.github.com','commit','-m',"Release RUST OPTIMIZER $tag")
        Invoke-ReleaseCommand 'git' @('push','origin','HEAD')
    }
    $commit = Invoke-ReleaseCommand 'git' @('rev-parse','HEAD')
    $uploads = @($assets | ForEach-Object {Join-Path $PSScriptRoot $_})
    $notes = 'Use RustOptimizer.msi to install or upgrade from Windows. Extract RustOptimizer.zip for the portable version. Close the optimizer before upgrading. Keep Windows security protections enabled. [Code signing policy](https://github.com/Plokasmo/rust-optimizer/blob/main/SIGNING.md)'
    Invoke-ReleaseCommand 'gh' (@('release','create',$tag,'--repo',$remote,'--target',$commit,'--latest','--title','RUST OPTIMIZER','--notes',$notes)+$uploads)
} finally { Pop-Location }
