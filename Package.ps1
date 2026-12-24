param([switch]$ReuseVerifiedBuild)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if(!$ReuseVerifiedBuild){ & .\Build.ps1 -Test }
    if ($LASTEXITCODE) { throw 'Tests failed' }
    . .\scripts\ReleaseTools.ps1
    $release=Get-ReleaseInfo
    Assert-ReleaseBinary $release 'bin/dontouchmypc.exe'
    $label = 'dontouchmypc-' + $release.Version + '-win-x64'
    $root = Join-Path $PSScriptRoot ('bin\package-'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path "$root\docs" -Force | Out-Null
    Copy-Item -LiteralPath 'README.md','README.en.md','SECURITY.md','CHANGELOG.md','CONTRIBUTING.md','LICENSE','bin\dontouchmypc.exe' -Destination $root
    Copy-Item -Path 'docs\*' -Destination "$root\docs" -Recurse
    Compress-Archive -Path "$root\*" -DestinationPath "bin\$label.zip" -Force
    $hashes=foreach($path in @("bin\$label.zip",'bin\dontouchmypc.exe')){
        $hash=Get-FileHash -Algorithm SHA256 -LiteralPath $path
        $hash.Hash.ToLowerInvariant()+'  '+(Split-Path -Leaf $path)
    }
    $hashes | Set-Content bin\SHA256SUMS.txt -Encoding ascii
    $hashes
} finally { Pop-Location }
