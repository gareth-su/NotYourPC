# Shared by builds, ZIP packaging, release preparation and the draft job.
function Get-ReleaseInfo {
    param([string]$Root = (Split-Path $PSScriptRoot -Parent), [string]$Tag)
    $version = (Get-Content -LiteralPath (Join-Path $Root 'VERSION') -Raw -Encoding UTF8).Trim()
    $number = '(?:0|[1-9][0-9]*)'
    if ($version -cnotmatch "^($number\.$number\.$number)(-(?:beta|rc)\.[1-9][0-9]*)?$") {
        throw 'Invalid VERSION. Expected X.Y.Z, X.Y.Z-beta.N or X.Y.Z-rc.N'
    }
    $numeric = $Matches[1] + '.0'
    $pre = [bool]$Matches[2]
    if ($PSBoundParameters.ContainsKey('Tag') -and $Tag -cne "v$version") {
        throw "Tag mismatch. Expected v$version"
    }
    $manifest = [xml](Get-Content -LiteralPath (Join-Path $Root 'app.manifest') -Raw -Encoding UTF8)
    if ($manifest.assembly.assemblyIdentity.version -cne $numeric) { throw 'Version mismatch in app.manifest' }
    $demo = Get-Content -LiteralPath (Join-Path $Root 'docs/demo.html') -Raw -Encoding UTF8
    if (!$demo.Contains("<h1>NotYourPC · $version</h1>")) { throw 'Version mismatch in docs/demo.html' }
    foreach ($readme in 'README.md','README.en.md') {
        $text = Get-Content -LiteralPath (Join-Path $Root $readme) -Raw -Encoding UTF8
        if (!$text.Contains("v$version · Windows 10 / 11 x64")) { throw "Version mismatch in $readme" }
    }
    $log = Get-Content -LiteralPath (Join-Path $Root 'CHANGELOG.md') -Raw -Encoding UTF8
    $first = ($log -split '(?m)\r?\n(?=# )',2)[0].Trim()
    $section = $first -split '\r?\n',2
    if ($section[0] -cne "# $version" -or [string]::IsNullOrWhiteSpace($section[1])) {
        throw 'Missing current release notes in CHANGELOG.md'
    }
    [pscustomobject]@{
        Version=$version; Numeric=$numeric; Tag="v$version"; Prerelease=$pre
        Portable="NotYourPC-$version-win-x64.zip"; Source="NotYourPC-$version-source.zip"
        Notes=$section[1].Trim()
    }
}

function Assert-ReleaseBinary {
    param($Release, [string]$Path)
    $item = Get-Item -LiteralPath $Path
    $assembly = [Reflection.AssemblyName]::GetAssemblyName($item.FullName)
    if ($assembly.Name -cne 'NotYourPC' -or $assembly.Version.ToString() -cne $Release.Numeric -or
        $item.VersionInfo.FileVersion -cne $Release.Numeric -or $item.VersionInfo.ProductVersion -cne $Release.Version) {
        throw "Binary version mismatch for $($Release.Tag)"
    }
}

function Get-ReleaseNotes {
    param($Release)
    $body = @"
$($Release.Notes)

## 下载 / Downloads

- $($Release.Portable) — Windows x64 便携包，含使用手册。Portable app and guides.
- NotYourPC.exe — 单文件版。Standalone app.
- $($Release.Source) — 对应版本源码。Source for this version.
- SHA256SUMS.txt — 以上三个文件的 SHA-256 校验值。Checksums for these three files.
- NotYourPC.update — 供应用内更新验证使用，无需手动打开。Signed manifest for the in-app updater.

需要 .NET Framework 4.8。程序未使用 Windows 代码签名。请先核对来源与校验值。
Requires .NET Framework 4.8. No Windows code signature. Check the source and hashes before running.
"@
    # Git checkouts and extracted archives can use different line endings.
    return $body.Replace("`r`n","`n")
}

function Get-ReleasePayloads {
    param($Release)
    'NotYourPC.exe'
    $Release.Portable
    $Release.Source
}

function Assert-ReleaseBundle {
    param($Release, [string]$Folder)
    $payloads = @(Get-ReleasePayloads $Release)
    $files = $payloads + @('SHA256SUMS.txt','RELEASE.md')
    $actual = @(Get-ChildItem -Force -LiteralPath $Folder | ForEach-Object { $_.Name })
    if (!$actual.Count -or (Compare-Object $files $actual -CaseSensitive)) { throw 'Unexpected or missing release files' }
    $hashes = @(Get-Content -LiteralPath (Join-Path $Folder 'SHA256SUMS.txt') -Encoding ascii)
    if ($hashes.Count -ne $payloads.Count) { throw 'Checksum list length mismatch' }
    for ($i=0; $i -lt $payloads.Count; $i++) {
        $file = $payloads[$i]
        $hash = (Get-FileHash -LiteralPath (Join-Path $Folder $file) -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hashes[$i] -cne "$hash  $file") { throw "Checksum mismatch for $file" }
    }
    Assert-ReleaseBinary $Release (Join-Path $Folder 'NotYourPC.exe')
    $notes = Get-Content -LiteralPath (Join-Path $Folder 'RELEASE.md') -Raw -Encoding UTF8
    if ($notes.TrimEnd() -cne (Get-ReleaseNotes $Release).TrimEnd()) { throw 'Release notes mismatch' }
}

function Get-DraftArguments {
    param($Release,[string]$Folder,[string]$Repository)
    Assert-ReleaseBundle $Release $Folder
    'release','create',$Release.Tag,'--repo',$Repository,'--draft','--verify-tag','--title',("NotYourPC "+$Release.Tag)
    if ($Release.Prerelease) { '--prerelease' }
    '--notes-file',(Join-Path $Folder 'RELEASE.md')
    foreach ($file in (@(Get-ReleasePayloads $Release) + 'SHA256SUMS.txt')) { Join-Path $Folder $file }
}
