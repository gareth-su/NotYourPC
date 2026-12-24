param([switch]$Test)
$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force -Path bin | Out-Null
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
$refs=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest','/win32icon:bin\moon.ico','/resource:src\Panel.xaml,Panel.xaml','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll',"/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll",'/r:System.Runtime.WindowsRuntime.dll','/r:System.Runtime.dll','/r:System.Security.dll')
$refs += '/resource:LICENSE,LICENSE'
$refs += @(Get-ChildItem -LiteralPath src -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
& "$fx\csc.exe" /target:winexe /out:bin\dontouchmypc.exe @refs
if($LASTEXITCODE){throw "Build failed"}
$version=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path bin/dontouchmypc.exe).Path).Version
$manifest=([xml](Get-Content app.manifest -Raw -Encoding UTF8)).assembly.assemblyIdentity.version
$demo=Get-Content docs/demo.html -Raw -Encoding UTF8
if($manifest -ne $version.ToString() -or !$demo.Contains(" $($version.ToString(3))</h1>")){
    throw "Version mismatch between assembly, app.manifest and docs/demo.html"
}
Write-Output "PASS version $version (assembly, manifest, demo)"
$program=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path bin/dontouchmypc.exe).Path))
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
 & "$fx\csc.exe" /target:exe /define:TEST /main:Checks /out:bin\Checks.exe @refs tests\Checks.cs tests\DesktopLab.cs
 if($LASTEXITCODE){throw "Test build failed"}
 & .\bin\Checks.exe
 if($LASTEXITCODE){throw "Checks failed"}
}
} finally {Pop-Location}
