param([switch]$HiddenDesktop)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try{
    & .\Build.ps1 -Test
    if ($LASTEXITCODE) { throw 'Build or tests failed' }
    foreach($prefix in '','dark-'){
        Copy-Item -LiteralPath "bin\$($prefix)page0.png" -Destination "docs\$($prefix)overview.png"
        foreach($n in 1..6){Copy-Item -LiteralPath "bin\$($prefix)page$n.png" -Destination docs}
        foreach($n in '1-1','1-2','1-3','1-4','1-5','3-1','3-2','4-1','5-1','6-1','6-2','6-3','6-4','6-5'){
            Copy-Item -LiteralPath "bin\$($prefix)section$n.png" -Destination docs
        }
        foreach($name in 'ai-overview','english','english-entry','english-power','find','solid','ink','clock','overlay','photo'){
            Copy-Item -LiteralPath "bin\$prefix$name.png" -Destination docs
        }
        Copy-Item -LiteralPath "bin\en-$($prefix)clock.png" -Destination "docs\$($prefix)english-clock.png"
    }
    if($HiddenDesktop){
        & .\bin\Checks.exe --lab --slow
        if($LASTEXITCODE){throw 'Cover checks failed'}
        foreach($mode in 'opaque','dim','shade','capture','through','ai','photo','isolatedphoto','solid','isolatedsolid','missingphoto','badalpha','badaffinity','recovery','panel','pin','escape','host'){
            & .\bin\Checks.exe --overlay $mode
            if($LASTEXITCODE){throw "Overlay check failed ($mode)"}
        }
        $samples=Get-Content bin\continuity.log
        "First sample "+$samples[0]
        "Last sample "+$samples[-1]
        "Sample count "+$samples.Count
    }
    & .\Package.ps1 -ReuseVerifiedBuild
    if ($LASTEXITCODE) {throw 'Packaging failed'}
    $out=Join-Path $PSScriptRoot ('bin\extracted-'+[Guid]::NewGuid().ToString('N'))
    . .\scripts\ReleaseTools.ps1
    $archive=Join-Path 'bin' (Get-ReleaseInfo).Portable
    Expand-Archive -LiteralPath $archive -DestinationPath $out
    if((Get-FileHash "$out\NotYourPC.exe").Hash -ne (Get-FileHash bin\NotYourPC.exe).Hash){throw 'Payload mismatch'}
    foreach($line in Get-Content bin\SHA256SUMS.txt){
        $parts = $line -split '  '
        if((Get-FileHash -LiteralPath (Join-Path 'bin' $parts[1])).Hash -ne $parts[0]){throw 'Checksum mismatch'}
    }
    "PASS archive and checksums"
}finally{Pop-Location}
