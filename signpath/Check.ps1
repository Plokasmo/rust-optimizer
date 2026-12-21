# Only accept timestamped signatures trusted by Windows. All three files in
# a release must have the same publisher, even if a certificate is renewed.
param([Parameter(Mandatory)][string[]]$Files)
$ErrorActionPreference = 'Stop'
$publisher = $null
foreach ($file in $Files) {
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    if ($signature.Status -ne 'Valid' -or !$signature.SignerCertificate -or !$signature.TimeStamperCertificate) {
        throw "Expected a valid timestamped Authenticode signature on $file. Status $($signature.Status)."
    }
    if ($publisher -and $signature.SignerCertificate.Subject -cne $publisher) {
        throw "The signing identity of $file differs from the rest of the release."
    }
    $publisher = $signature.SignerCertificate.Subject
    Write-Output "Verified $file signed by $publisher"
}
