param([string]$Redist = '')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$cc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if ([string]::IsNullOrWhiteSpace($Redist)) {
    $versions=Get-ChildItem -LiteralPath 'HKLM:\SOFTWARE\SolidWorks' -ErrorAction SilentlyContinue |
        Where-Object {$_.PSChildName -match '^SOLIDWORKS \d{4}$'} |
        Sort-Object PSChildName -Descending
    foreach($version in $versions) {
        $setup=Get-ItemProperty -LiteralPath "$($version.PSPath)\Setup" -ErrorAction SilentlyContinue
        $root=$setup.'SolidWorks Folder'
        if ($root -and (Test-Path -LiteralPath "$root\api\redist\SolidWorks.Interop.sldworks.dll")) {
            $Redist=Join-Path $root 'api\redist'
            break
        }
    }
}
if (!$Redist -or !(Test-Path -LiteralPath "$Redist\SolidWorks.Interop.sldworks.dll")) {throw 'Use -Redist with the local SOLIDWORKS\api\redist path.'}
Write-Host "SOLIDWORKS API: $Redist"
New-Item -Type Directory -Force bin | Out-Null
$flags=@('/nologo','/platform:x64','/codepage:65001','/utf8output','/optimize+')
foreach($lib in 'sldworks','swconst','swpublished'){
    $path=Join-Path $Redist "SolidWorks.Interop.$lib.dll"
    $flags+="/r:$path"
    Copy-Item -LiteralPath $path -Destination bin -Force
}
function Build-Target([string]$filename,[string]$kind,[string[]]$units) {
    & $cc @flags "/target:$kind" "/out:bin\$filename" @units
    if($LASTEXITCODE){throw "Compile failed: $filename"}
}
$core=@('src\Reader.cs','src\Rules.cs','src\Formatting.cs','src\Window.cs')
Build-Target 'DrawingDraft.V11.dll' 'library' ($core+'src\Addin.cs')
Build-Target '技术要求助手.exe' 'winexe' ($core+'src\Standalone.cs')
Build-Target 'Setup.exe' 'winexe' @('src\Setup.cs')
Build-Target 'Verify.exe' 'exe' ($core+'tests\Verify.cs')
Build-Target 'Probe.exe' 'exe' @('src\Reader.cs','tests\Probe.cs')
Build-Target 'Commands.exe' 'exe' @('src\Reader.cs','tests\Commands.cs')
Add-Type -AssemblyName System.Drawing
foreach($n in 20,32,40,64,96,128) {
    $bitmap=[System.Drawing.Bitmap]::new($n,$n)
    $g=[System.Drawing.Graphics]::FromImage($bitmap)
    $g.ScaleTransform(($n/20.0),($n/20.0))
    $g.SmoothingMode='AntiAlias'
    $ink=[System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(12,94,161))
    $pen=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(0,142,109),2.5)
    $g.FillRectangle($ink,2,1,14,18)
    foreach($y in 4,8,12){$g.FillRectangle([System.Drawing.Brushes]::White,5,$y,8,1.6)}
    $g.FillEllipse([System.Drawing.Brushes]::White,8,9,12,11)
    $g.DrawLine($pen,10,14,13,17)
    $g.DrawLine($pen,13,17,19,10)
    $bitmap.Save((Join-Path $PSScriptRoot "bin\Draft$n.png"),[System.Drawing.Imaging.ImageFormat]::Png)
    $pen.Dispose();$ink.Dispose();$g.Dispose();$bitmap.Dispose()
}
& .\bin\Verify.exe
if ($LASTEXITCODE) {throw 'Tests failed'}
