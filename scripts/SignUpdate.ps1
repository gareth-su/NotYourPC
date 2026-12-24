# Run offline as the maintainer. No secret is passed to GitHub Actions.
[CmdletBinding(DefaultParameterSetName='Sign')]
param(
    [Parameter(Mandatory,ParameterSetName='Init')][switch]$Initialize,
    [Parameter(Mandatory,ParameterSetName='Sign')][string]$Folder
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$publicFile=Join-Path $root 'src/UpdateKey.cs'
$dir=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'NotYourPC-ReleaseSigning'
$privateFile=Join-Path $dir 'update-key.dpapi'
$scope=[Security.Cryptography.DataProtectionScope]::CurrentUser
$rsa=[Security.Cryptography.RSA]::Create()
try {
    if($Initialize){
        if((Test-Path -LiteralPath $privateFile) -or (Test-Path -LiteralPath $publicFile)){throw 'Refusing to overwrite a signing identity'}
        [void][IO.Directory]::CreateDirectory($dir)
        $rsa.KeySize=3072
        $secret=$rsa.ExportPkcs8PrivateKey()
        try{$cipher=[Security.Cryptography.ProtectedData]::Protect($secret,$null,$scope)}
        finally{[Array]::Clear($secret,0,$secret.Length)}
        $key=[IO.File]::Open($privateFile,[IO.FileMode]::CreateNew)
        try{$key.Write($cipher,0,$cipher.Length)}finally{$key.Dispose()}
        $modulus=[Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
        if([Convert]::ToBase64String($rsa.ExportParameters($false).Exponent) -cne 'AQAB'){throw 'Unsupported exponent'}
        [IO.File]::WriteAllText($publicFile,('namespace NotYourPC { internal static class UpdateKey { internal const string Modulus="'+$modulus+'"; } }'+[Environment]::NewLine))
        Write-Output 'Initialized public verification key. Private key protected by Windows CurrentUser DPAPI.'
        return
    }
    . "$PSScriptRoot/ReleaseTools.ps1"
    $release=Get-ReleaseInfo
    $Folder=(Resolve-Path -LiteralPath $Folder).Path
    Assert-ReleaseBundle $release $Folder
    $secret=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($privateFile),$null,$scope)
    try{
        $read=0
        $rsa.ImportPkcs8PrivateKey($secret,[ref]$read)
        if($read -ne $secret.Length){throw 'Incorrect key length'}
    }finally{[Array]::Clear($secret,0,$secret.Length)}
    $modulus=[Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
    if(![IO.File]::ReadAllText($publicFile).Contains('"'+$modulus+'"')){throw 'Signing identity mismatch'}
    $exe=Get-Item -LiteralPath (Join-Path $Folder 'NotYourPC.exe')
    $hash=(Get-FileHash -LiteralPath $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $notes=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($release.Notes.Replace([string][char]13,'')))
    $lf=[string][char]10
    $payload=@('NotYourPC/win-x64/1',$release.Version,$exe.Length,$hash,$notes) -join $lf
    if($exe.Length -gt 32MB -or $payload.Length -gt 62000){throw 'Update exceeds client limits'}
    $sig=$rsa.SignData([Text.Encoding]::ASCII.GetBytes($payload),'SHA256',[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $destination=Join-Path (Split-Path $Folder -Parent) 'NotYourPC.update'
    [IO.File]::WriteAllText($destination,$payload+$lf+[Convert]::ToBase64String($sig),[Text.Encoding]::ASCII)
    Write-Output $destination
} finally {$rsa.Dispose()}
