# One release only. The source stays in a draft until the scheduled time.
param([switch]$Publish)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
$PSNativeCommandUseErrorActionPreference=$true
$repo='Plokasmo/rust-optimizer'
$api="repos/$repo"
$tag='v3.7.0'
if ($env:GITHUB_REPOSITORY -cne $repo -or $env:GITHUB_REF -cne 'refs/heads/main' -or
    $env:GITHUB_ACTOR -cne 'Plokasmo' -or $env:BUNDLE_SHA -cnotmatch '^[0-9a-f]{64}$') {throw 'Unexpected dispatch'}
$when=[DateTimeOffset]::Parse('2026-12-24T19:54:00Z')
if ($Publish) {
    $left=[Math]::Ceiling(($when-[DateTimeOffset]::UtcNow).TotalSeconds)
    if ($left -gt 900) {throw 'Deployment gate opened too early'}
    if ($left -gt 15) {Start-Sleep -Seconds ($left-15)}
}
$expected=@{
    'RustOptimizer.msi'='b1ac0a75ed933402fb00957d60f2928fbc778ce14ca992617a4a63f8a158a1a9'
    'RustOptimizer.zip'='edc61113632511d74da56fead595101a75902b68e921cbcf34a4f8a54071780a'
    'SHA256SUMS.txt'='d3517c245499ead772c72f0ad7bc98276608dac3ce57bacc4529565bcd5cfd3b'
    'DesktopSource.bundle'=$env:BUNDLE_SHA
}
function Read-ReviewedDraft {
    $all=gh api "$api/releases" | ConvertFrom-Json
    $match=@($all | Where-Object tag_name -CEQ $tag)
    if ($match.Count -ne 1) {throw 'Expected one release draft'}
    $item=$match[0]
    if (!$item.draft -or $item.prerelease -or $item.body -notlike '*unsigned*' -or
        $item.target_commitish -cne $env:GITHUB_SHA -or $item.assets.Count -ne $expected.Count) {throw 'Unexpected draft'}
    foreach ($name in $expected.Keys) {
        $asset=@($item.assets | Where-Object name -CEQ $name)
        if ($asset.Count -ne 1 -or $asset[0].state -ne 'uploaded' -or
            $asset[0].digest -cne "sha256:$($expected[$name])") {throw "Unexpected asset $name"}
    }
    return $item
}
function Confirm-Base {
    if ((gh api "$api/commits/main" --jq .sha) -cne $env:GITHUB_SHA -or
        (gh api "$api/releases/latest" --jq .tag_name) -cne 'v3.5.2' -or
        (gh api "$api/git/matching-refs/tags/$tag" --jq '.[].ref') -contains "refs/tags/$tag") {throw 'The release base changed'}
}
Confirm-Base
$draft=Read-ReviewedDraft
$stage=Join-Path $env:RUNNER_TEMP 'reviewed'
New-Item -ItemType Directory -Path $stage | Out-Null
$headers=@{Authorization="Bearer $env:GH_TOKEN";Accept='application/octet-stream'}
foreach ($asset in $draft.assets) {
    $path=Join-Path $stage $asset.name
    Invoke-WebRequest "https://api.github.com/$api/releases/assets/$($asset.id)" -Headers $headers -OutFile $path
    if ((Get-FileHash $path).Hash -ne $expected[$asset.name]) {throw "File failed verification: $($asset.name)"}
}
$bundle=Join-Path $stage 'DesktopSource.bundle'
git bundle verify $bundle
$head=git bundle unbundle $bundle
if ($head -isnot [string] -or $head -cnotmatch '^([a-f0-9]{40}) HEAD$') {throw 'Expected one candidate'}
$commit=$Matches[1]
if ((git show -s --format=%P $commit) -cne $env:GITHUB_SHA -or
    (git diff --name-only $env:GITHUB_SHA $commit -- .github) -or
    (git show "${commit}:app.manifest" | Out-String) -notmatch 'assemblyIdentity version="3\.7\.0\.0"') {throw 'Unexpected source changes'}
git diff --check $env:GITHUB_SHA $commit
"Verified the draft and source $commit."
if (!$Publish) {
    $old=Join-Path $stage 'previous.msi'
    Invoke-WebRequest "https://github.com/$repo/releases/download/v3.5.2/RustOptimizer.msi" -OutFile $old
    if ((Get-FileHash $old).Hash -ne '99c6dc17389c3dd0083ec0af0da815d3637d8e102a00dcde647d4310086f8418') {throw 'Unexpected previous installer'}
    git checkout --detach $commit
    return
}
while ([DateTimeOffset]::UtcNow -lt $when) {Start-Sleep -Milliseconds 250}
if ([DateTimeOffset]::UtcNow -ge $when.AddHours(3)) {throw 'Release window closed'}
Confirm-Base
$checked=Read-ReviewedDraft
if ($draft.id -ne $checked.id) {throw 'Draft replaced'}
git push origin "${commit}:refs/heads/main"
for ($attempt=0;$attempt -lt 6;$attempt++) {
    if ((gh api "$api/commits/main" --jq .sha) -ceq $commit) {break}
    Start-Sleep -Seconds 2
}
if ($attempt -eq 6) {throw 'Main did not advance to reviewed commit'}
# Remove only this job's temporary transport file from the draft.
$transport=$checked.assets | Where-Object name -CEQ 'DesktopSource.bundle'
gh api -X DELETE "$api/releases/assets/$($transport.id)"
$expected.Remove('DesktopSource.bundle')
$final=Read-ReviewedDraft
if ($final.id -ne $draft.id) {throw 'Draft changed during publication'}
$published=gh api -X PATCH "$api/releases/$($draft.id)" -F draft=false -f "tag_name=$tag" -f "target_commitish=$commit" -f make_latest=true | ConvertFrom-Json
if ($published.draft -or $published.tag_name -cne $tag -or (gh api "$api/git/ref/tags/$tag" --jq .object.sha) -cne $commit) {
    throw 'Check the release and tag'
}
"Published $tag at $commit."
