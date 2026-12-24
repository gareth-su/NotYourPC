param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
. .\scripts\ReleaseTools.ps1
$release=Get-ReleaseInfo
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force -Path bin | Out-Null
@"
[assembly: System.Reflection.AssemblyVersion("$($release.Numeric)")]
[assembly: System.Reflection.AssemblyFileVersion("$($release.Numeric)")]
[assembly: System.Reflection.AssemblyInformationalVersion("$($release.Version)")]
namespace NotYourPC { internal static class ReleaseInfo { internal const string Version="$($release.Version)"; } }
"@ | Set-Content -LiteralPath bin\ReleaseInfo.cs -Encoding ascii
Add-Type -AssemblyName System.Drawing
$bitmap=New-Object Drawing.Bitmap 64,64
$g=[Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode='AntiAlias'
$ink=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#416AF3'))
$g.FillEllipse($ink,2,3,58,58)
$g.CompositingMode='SourceCopy'
$g.FillEllipse([Drawing.Brushes]::Transparent,21,-3,43,43)
$g.FillPolygon($ink,[Drawing.Point[]]@('47,2','51,12','61,16','51,20','47,30','43,20','33,16','43,12'))
$buf=[IO.MemoryStream]::new()
$bitmap.Save($buf,[Drawing.Imaging.ImageFormat]::Png)
$bw=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'bin\moon.ico')))
$bw.Write([byte[]]@(0,0,1,0,1,0,64,64,0,0,1,0,32,0))
$bw.Write([int]$buf.Length)
$bw.Write([int]22)
$bw.Write($buf.ToArray())
$bw.Dispose();$buf.Dispose();$ink.Dispose();$g.Dispose();$bitmap.Dispose()
$refs=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest','/win32icon:bin\moon.ico','/resource:src\Panel.xaml,Panel.xaml','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/r:System.Runtime.WindowsRuntime.dll','/r:System.Runtime.dll','/r:System.Security.dll','/r:System.Runtime.Serialization.dll')
$refs += '/resource:LICENSE,LICENSE','bin\ReleaseInfo.cs'
$refs += @(Get-ChildItem -LiteralPath src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
& "$fx\csc.exe" /target:winexe /out:bin\NotYourPC.exe @refs
if($LASTEXITCODE){throw "Build failed"}
Assert-ReleaseBinary $release 'bin/NotYourPC.exe'
Write-Output "PASS version $($release.Tag) (assembly, product, manifest, demo, READMEs, changelog)"
$program=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path bin/NotYourPC.exe).Path))
$stream=$program.GetManifestResourceStream('LICENSE')
if(!$stream){throw 'Missing embedded LICENSE'}
try{
    $hash=[Security.Cryptography.SHA256]::Create()
    try{$embedded=[BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-','')}
    finally{$hash.Dispose()}
}finally{$stream.Dispose()}
if($embedded -ne (Get-FileHash -LiteralPath LICENSE -Algorithm SHA256).Hash){throw 'Embedded LICENSE mismatch'}
Write-Output 'PASS embedded LICENSE matches source'
if($Test){
 & "$fx\csc.exe" /target:exe /define:TEST /main:Checks /out:bin\Checks.exe @refs tests\Checks.cs tests\DesktopLab.cs tests\UpdateChecks.cs
 if($LASTEXITCODE){throw "Test build failed"}
 & .\bin\Checks.exe
 if($LASTEXITCODE){throw "Checks failed"}
}
} finally {Pop-Location}
