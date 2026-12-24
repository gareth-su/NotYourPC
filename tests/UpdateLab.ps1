# Private fixtures only. No production key, profile, tray, network or desktop.
$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$rsa=[Security.Cryptography.RSA]::Create(3072)
try{
    $lab=Join-Path (Get-Location) ('bin/update lab '+[Guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($lab)
    $key=[Convert]::ToBase64String($rsa.ExportParameters($false).Modulus)
    foreach($version in '1.0.0','1.1.0'){
        @"
[assembly: System.Reflection.AssemblyInformationalVersion("$version")]
namespace NotYourPC {
    static class ReleaseInfo { internal const string Version="$version"; }
    static class UpdateKey { internal const string Modulus="$key"; }
}
"@ | Set-Content -LiteralPath "$lab/Meta.cs" -Encoding ascii
        & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:UPDATE_LAB /target:winexe /platform:x64 /r:System.Runtime.Serialization.dll "/out:$lab\$version.exe" src\UpdateInstall.cs src\Updates.cs tests\UpdateHost.cs "$lab\Meta.cs"
        if($LASTEXITCODE){throw 'Cannot build update fixtures'}
    }
    $binary=Get-Item -LiteralPath "$lab/1.1.0.exe"
    $hash=(Get-FileHash $binary.FullName).Hash.ToLowerInvariant()
    $lf=[string][char]10
    $body=@('NotYourPC/win-x64/1','1.1.0',$binary.Length,$hash,'VGVzdA==') -join $lf
    $sig=$rsa.SignData([Text.Encoding]::ASCII.GetBytes($body),'SHA256',[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    foreach($mode in 'success','rollback','tamper','timeout'){
        $dir=Join-Path $lab $mode
        [void][IO.Directory]::CreateDirectory($dir)
        Copy-Item "$lab/1.0.0.exe" "$dir/NotYourPC.exe"
        Copy-Item $binary.FullName "$dir/fixture.exe"
        [IO.File]::WriteAllText("$dir/fixture.update",$body+$lf+[Convert]::ToBase64String($sig),[Text.Encoding]::ASCII)
        $expected='--updated 1.1.0'
        if($mode -eq 'rollback'){
            [IO.File]::WriteAllText("$dir/fail-boot",'yes')
            $expected='--restored 1.0.0'
        }
        if($mode -eq 'tamper'){
            [IO.File]::WriteAllText("$dir/alter-staged",'yes')
            $expected='--restored 1.0.0'
        }
        if($mode -eq 'timeout'){
            [IO.File]::WriteAllText("$dir/slow-worker",'yes')
            $expected='timeout 1.0.0'
        }
        $process=Start-Process -FilePath "$dir/NotYourPC.exe" -WorkingDirectory $dir -WindowStyle Hidden -PassThru
        if(!$process.WaitForExit(35000)){throw 'Update handoff timed out'}
        for($i=0;$i -lt 200;$i++){
            if((Test-Path "$dir/result") -or (Test-Path "$dir/error")){break}
            Start-Sleep -Milliseconds 100
        }
        if(Test-Path "$dir/error"){throw (Get-Content "$dir/error" -Raw)}
        if($process.ExitCode -ne 0 -or (Get-Content "$dir/result" -Raw) -cne $expected){throw "Unexpected restart in $dir"}
        $reference=$expected.Split(' ')[1]
        if((Get-FileHash "$dir/NotYourPC.exe").Hash -ne (Get-FileHash "$lab/$reference.exe").Hash){throw 'Replaced file mismatch'}
        if(Get-ChildItem $dir -Force -Filter '.NotYourPC-*'){throw 'Handoff files remain'}
        "PASS update $mode, binary match and cleanup"
    }
}finally{$rsa.Dispose();Pop-Location}
