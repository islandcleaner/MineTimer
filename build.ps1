param([switch]$Test,[switch]$MeasureIdle,[switch]$Stage)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force work | Out-Null
    & $compiler /nologo /optimize+ /out:work\IconBuilder.exe /r:System.Drawing.dll src\Mark.cs tools\IconBuilder.cs
    if ($LASTEXITCODE) {throw 'Icon build failed'}
    & .\work\IconBuilder.exe
    if ($LASTEXITCODE) {throw 'Icon render failed'}
    $flags = @('/nologo','/optimize+','/platform:x64','/unsafe+','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Security.dll','/r:System.Management.dll','/win32icon:work\MineTimer.ico','/win32manifest:src\app.manifest')
    $versionSource = Get-Content -LiteralPath src\Window.cs -Raw
    if ($versionSource -notmatch 'AssemblyVersion\("([0-9]+\.[0-9]+\.[0-9]+)\.[0-9]+"\)') {throw 'Missing assembly version'}
    $version=[version]$Matches[1]
    $digits=if($version.Build -eq 0){2}else{3}
    $fileName = "MinerTimer v$($version.ToString($digits)).exe"
    $target=if($Stage){Join-Path work $fileName}else{$fileName}
    & $compiler @flags /target:winexe "/out:$target" src\*.cs
    if ($LASTEXITCODE) {throw 'Build failed'}
    $compiled=[Reflection.AssemblyName]::GetAssemblyName((Resolve-Path -LiteralPath $target).Path).Version
    if ($fileName -ne "MinerTimer v$($compiled.ToString($digits)).exe") {throw 'Version mismatch'}
    if ($Test -or $MeasureIdle) {
        & $compiler @flags /out:work\Check.exe /main:MineTimer.Check src\*.cs tests\Check.cs
        if ($LASTEXITCODE) {throw 'Test build failed'}
        & .\work\Check.exe
        if ($LASTEXITCODE) {throw 'Test failed'}
    }
    if ($MeasureIdle) {
        & $compiler @flags /out:work\Idle.exe /main:MineTimer.Idle src\*.cs tests\Idle.cs
        if ($LASTEXITCODE) {throw 'Measurement build failed'}
        & .\work\Idle.exe
        if ($LASTEXITCODE) {throw 'Measurement failed'}
    }
} finally {Pop-Location}
