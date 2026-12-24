param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
. "$root/scripts/ReleaseTools.ps1"
$release = Get-ReleaseInfo
$Folder = (Resolve-Path -LiteralPath $Folder).Path

function Assert-Rejected {
    param([scriptblock]$Run,[string]$Expected)
    try { & $Run | Out-Null }
    catch {
        if (!$_.Exception.Message.Contains($Expected)) { throw }
        Write-Host "PASS rejected $Expected"
        return
    }
    throw "Expected rejection: $Expected"
}

$plan = @(Get-DraftArguments $release $Folder 'owner/repository')
$expected = @('release','create',$release.Tag,'--repo','owner/repository','--draft','--verify-tag','--title',("dontouchmypc "+$release.Tag))
if ($release.Version.Contains('-')) { $expected += '--prerelease' }
$expected += '--notes-file',(Join-Path $Folder 'RELEASE.md')
foreach ($file in 'dontouchmypc.exe',$release.Portable,$release.Source,'SHA256SUMS.txt') {
    $expected += Join-Path $Folder $file
}
if (($plan -join '|') -cne ($expected -join '|')) { throw 'Unexpected draft command' }
Write-Host "PASS offline draft plan $($release.Tag), 4 assets, prerelease=$($release.Prerelease)"
$null = Get-ReleaseInfo -Tag $release.Tag
foreach ($bad in @('', $release.Version, $release.Tag.ToUpperInvariant(), ($release.Tag+'0-extra'), ('v'+$release.Numeric.Substring(0,$release.Numeric.Length-2)))) {
    if ($bad -cne $release.Tag) { Assert-Rejected { Get-ReleaseInfo -Tag $bad } 'Tag mismatch' }
}

# Only mutate disposable copies, never the reviewed files or the original release.
$fixture = Join-Path $root ('bin/release-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path "$fixture/docs" | Out-Null
$inputs = @('VERSION','app.manifest','CHANGELOG.md','README.md','README.en.md','docs/demo.html')
foreach ($file in $inputs) { Copy-Item -LiteralPath "$root/$file" -Destination "$fixture/$file" }
$log = [IO.File]::ReadAllText("$fixture/CHANGELOG.md").Replace("`r`n","`n")
foreach ($eol in "`n","`r`n") {
    [IO.File]::WriteAllText("$fixture/CHANGELOG.md",$log.Replace("`n",$eol))
    $info = Get-ReleaseInfo -Root $fixture
    Assert-ReleaseBundle $info $Folder
}
Write-Host 'PASS identical release notes across LF and CRLF checkouts'
foreach ($file in $inputs) {
    $expectedError = switch ($file) {
        'VERSION' { 'Invalid VERSION' }
        'CHANGELOG.md' { 'Missing current release notes' }
        default { "Version mismatch in $file" }
    }
    if ($file -eq 'app.manifest') {
        $text = [IO.File]::ReadAllText("$fixture/$file").Replace($release.Numeric,'9.9.9.9')
    } else { $text = 'invalid' }
    [IO.File]::WriteAllText("$fixture/$file",$text)
    Assert-Rejected { Get-ReleaseInfo -Root $fixture } $expectedError
    Copy-Item -LiteralPath "$root/$file" -Destination "$fixture/$file"
}
foreach ($suffix in '', '-beta.2', '-rc.1') {
    $version = $release.Numeric.Substring(0,$release.Numeric.Length-2) + $suffix
    foreach ($file in $inputs) {
        if ($file -eq 'app.manifest') { continue }
        $text = [IO.File]::ReadAllText("$root/$file").Replace($release.Version,$version)
        [IO.File]::WriteAllText("$fixture/$file",$text)
    }
    $info = Get-ReleaseInfo -Root $fixture -Tag "v$version"
    if ($info.Prerelease -ne [bool]$suffix) { throw "Classification failed: $version" }
}
Write-Host 'PASS stable, beta and rc classification'
$copy = Join-Path $fixture 'bundle'
Copy-Item -LiteralPath $Folder -Destination $copy -Recurse
foreach ($file in (Get-ReleasePayloads $release)) {
    [IO.File]::AppendAllText("$copy/$file",'altered')
    Assert-Rejected { Get-DraftArguments $release $copy 'owner/repository' } "Checksum mismatch for $file"
    Copy-Item -LiteralPath "$Folder/$file" -Destination "$copy/$file"
}
[IO.File]::AppendAllText("$copy/RELEASE.md",'altered')
Assert-Rejected { Assert-ReleaseBundle $release $copy } 'Release notes mismatch'
Copy-Item -LiteralPath "$Folder/RELEASE.md" -Destination "$copy/RELEASE.md"
[IO.File]::WriteAllText("$copy/old.zip",'unexpected')
Assert-Rejected { Assert-ReleaseBundle $release $copy } 'Unexpected or missing release files'
Assert-ReleaseBundle $release $Folder
Write-Host 'PASS release checks'
