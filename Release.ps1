param([string]$Tag)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    . .\scripts\ReleaseTools.ps1
    if ($PSBoundParameters.ContainsKey('Tag')) { $release = Get-ReleaseInfo -Tag $Tag }
    else { $release = Get-ReleaseInfo }

    $status = git status --porcelain=v1 --untracked-files=all
    if ($LASTEXITCODE -or $status) { throw 'Release requires a clean Git checkout. Use Package.ps1 for local builds.' }
    $commit = git rev-parse --verify HEAD
    if ($LASTEXITCODE) { throw 'Cannot read HEAD' }
    $files = @(git ls-tree -r --name-only $commit)
    if ($LASTEXITCODE -or !$files.Count) { throw 'Cannot enumerate tracked files' }
    # A new file category requires review before it can enter a public archive.
    $allowed = @(
        '^(\.gitattributes|\.gitignore|app\.manifest|VERSION|LICENSE)$',
        '^(README(\.en)?|SECURITY|CONTRIBUTING|CHANGELOG)\.md$',
        '^(Build|Package|Verify|Release)\.ps1$',
        '^src/[A-Za-z0-9_-]+\.(cs|xaml)$',
        '^tests/[A-Za-z0-9_-]+\.(cs|ps1)$',
        '^scripts/[A-Za-z0-9_-]+\.ps1$',
        '^docs/([A-Za-z0-9._-]+\.md|[a-z0-9-]+\.png|brand/[a-z0-9-]+\.svg|demo\.html)$',
        '^\.github/(workflows/[a-z0-9-]+\.yml|ISSUE_TEMPLATE/[a-z0-9_-]+\.md)$'
    ) -join '|'
    foreach ($file in $files) {
        if ($file -cnotmatch $allowed) { throw "Review unexpected public file: $file" }
    }
    $stage = Join-Path $PSScriptRoot ('bin/stage-' + [Guid]::NewGuid().ToString('N'))
    $source = Join-Path $stage 'source'
    $bundle = Join-Path $stage 'release'
    New-Item -ItemType Directory -Path $bundle | Out-Null
    $zip = Join-Path $bundle $release.Source
    git archive --format=zip --output="$zip" $commit
    if ($LASTEXITCODE) { throw 'Cannot export source archive' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($zip,$source)
    $exported = @(Get-ChildItem -LiteralPath $source -Recurse -File -Force | ForEach-Object {
        $_.FullName.Substring($source.Length + 1).Replace('\','/')
    })
    if (Compare-Object $files $exported -CaseSensitive) { throw 'Source ZIP content mismatch' }

    # Build exactly the public source ZIP. No local or ignored files are inputs.
    $null = Get-ReleaseInfo -Root $source -Tag $release.Tag
    & (Join-Path $source 'Package.ps1') | Out-Host
    if ($LASTEXITCODE) { throw 'Portable build failed' }
    foreach ($file in 'dontouchmypc.exe',$release.Portable) {
        Copy-Item -LiteralPath (Join-Path $source "bin/$file") -Destination $bundle
    }
    $expanded = Join-Path $stage 'portable'
    [IO.Compression.ZipFile]::ExtractToDirectory((Join-Path $bundle $release.Portable),$expanded)
    $expected = @('README.md','README.en.md','SECURITY.md','CONTRIBUTING.md','CHANGELOG.md','LICENSE','dontouchmypc.exe')
    $expected += @($files | Where-Object { $_ -clike 'docs/*' })
    $actual = @(Get-ChildItem -LiteralPath $expanded -File -Recurse -Force | ForEach-Object {
        $_.FullName.Substring($expanded.Length + 1).Replace('\','/')
    })
    if (Compare-Object $expected $actual -CaseSensitive) { throw 'Portable ZIP content mismatch' }
    foreach ($file in $expected) {
        $dir = if ($file -eq 'dontouchmypc.exe') { $bundle } else { $source }
        if ((Get-FileHash -LiteralPath (Join-Path $dir $file)).Hash -ne
            (Get-FileHash -LiteralPath (Join-Path $expanded $file)).Hash) { throw "Portable file mismatch: $file" }
    }
    $checksums = foreach ($file in (Get-ReleasePayloads $release)) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $bundle $file) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $file"
    }
    $checksums | Set-Content -LiteralPath (Join-Path $bundle 'SHA256SUMS.txt') -Encoding ascii
    [IO.File]::WriteAllText((Join-Path $bundle 'RELEASE.md'), (Get-ReleaseNotes $release), [Text.UTF8Encoding]::new($false))
    Assert-ReleaseBundle $release $bundle
    Write-Host "PASS $($release.Tag) from $commit, $($files.Count) source files, $($actual.Count) portable files"
    # Return only the reviewed directory to the caller. No tag or network operation.
    $bundle
} finally { Pop-Location }
