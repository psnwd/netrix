# Signs an update archive for the in-app updater (Netrix/Services/UpdateSignature.cs verifies it).
#   .\sign.ps1 -GenerateKey              make a key pair: prints the public key, writes the private key to update-signing.key
#   .\sign.ps1 -File Netrix.7z            writes Netrix.7z.sig; private key from $Env:UPDATE_SIGNING_KEY (base64 PKCS#8)
# ECDSA P-256 + SHA-256, IEEE P1363 signature, base64. Keep the private key in the GitHub secret UPDATE_SIGNING_KEY only.
param (
    [string]$File,
    [switch]$GenerateKey,
    # check <File>.sig against the public key compiled into the app (no private key needed, so CI can run it)
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$ecdsa = [Security.Cryptography.ECDsa]::Create()

if ( $Verify ) {
    if ( -Not $File ) { throw 'Usage: .\sign.ps1 -File <archive> -Verify' }

    $source = Get-Content (Join-Path $PSScriptRoot 'Netrix\Services\UpdateSignature.cs') -Raw
    $match = [regex]::Match($source, 'PublicKey\s*=\s*"([^"]+)"')
    if ( -Not $match.Success ) { throw 'PublicKey not found in Netrix\Services\UpdateSignature.cs' }

    $ecdsa.ImportSubjectPublicKeyInfo([Convert]::FromBase64String($match.Groups[1].Value), [ref]$null)

    $sigPath = "$File.sig"
    if ( -Not (Test-Path $sigPath) ) { throw "Missing $sigPath" }

    $ok = $ecdsa.VerifyData(
        [IO.File]::ReadAllBytes((Resolve-Path $File)),
        [Convert]::FromBase64String((Get-Content $sigPath -Raw).Trim()),
        [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)

    if ( -Not $ok ) { throw "The signature does not verify with the public key embedded in the app" }

    Write-Host "Signature verified against the app's public key: $sigPath"
    exit 0
}

if ( $GenerateKey ) {
    $ecdsa.GenerateKey([Security.Cryptography.ECCurve]::CreateFromFriendlyName('nistP256'))
    [IO.File]::WriteAllText("$PWD\update-signing.key", [Convert]::ToBase64String($ecdsa.ExportPkcs8PrivateKey()))
    Write-Host 'Public key (put it in UpdateSignature.PublicKey):'
    Write-Host ([Convert]::ToBase64String($ecdsa.ExportSubjectPublicKeyInfo()))
    Write-Host 'Private key written to update-signing.key: add it as the secret UPDATE_SIGNING_KEY, then delete the file.'
    exit 0
}

if ( -Not $File -or -Not $Env:UPDATE_SIGNING_KEY ) { throw 'Usage: UPDATE_SIGNING_KEY=<base64> .\sign.ps1 -File <archive>' }

[void]$ecdsa.ImportPkcs8PrivateKey([Convert]::FromBase64String($Env:UPDATE_SIGNING_KEY), [ref]$null)
$sig = $ecdsa.SignData([IO.File]::ReadAllBytes((Resolve-Path $File)), [Security.Cryptography.HashAlgorithmName]::SHA256, [Security.Cryptography.DSASignatureFormat]::IeeeP1363FixedFieldConcatenation)
[IO.File]::WriteAllText("$File.sig", [Convert]::ToBase64String($sig))
Write-Host "Signed $File"
