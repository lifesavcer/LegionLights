$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $framework=Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    $wpf=Join-Path $framework 'WPF'
    $csc=Join-Path $framework 'csc.exe'
    $common=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll',"/r:$wpf\UIAutomationClient.dll","/r:$wpf\UIAutomationTypes.dll","/r:$wpf\WindowsBase.dll")
    $sources=@('Ui.cs','RgbDevice.cs','Modes.cs','Word.cs','LegionLights.cs','Effects.cs','Gallery.cs','OutputLevel.cs','SessionPeak.cs','VoiceWave.cs','Playback.cs')
    & $csc @common /target:winexe /out:LegionLights.exe @sources
    if($LASTEXITCODE -ne 0){throw 'Application build failed'}
    & $csc @common /target:exe /main:Checks /out:Checks.exe @sources Checks.cs
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    & .\Checks.exe
    if($LASTEXITCODE -ne 0){throw 'Verification failed'}
} finally {Pop-Location}
