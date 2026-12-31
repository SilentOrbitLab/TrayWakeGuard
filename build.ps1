$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath dist)){ New-Item -ItemType Directory -Path dist | Out-Null }
if(!(Test-Path -LiteralPath test)){ New-Item -ItemType Directory -Path test | Out-Null }
& $csc /nologo /optimize+ /platform:x64 /define:ICON /out:test\DrawIcon.exe src\Icon.cs
if($LASTEXITCODE){throw 'Icon compile failed'}
& .\test\DrawIcon.exe
if($LASTEXITCODE){throw 'Icon generation failed'}
& $csc /nologo /target:winexe /platform:x64 /optimize+ /win32icon:src\awake.ico /out:dist\TrayWakeGuard.exe src\Icon.cs src\Monitor.cs src\Install.cs src\Tray.cs
if($LASTEXITCODE){throw 'Build failed'}
& $csc /nologo /target:exe /platform:x64 /optimize+ /nowarn:0649 /define:FIXTURE /out:test\InstallTest.exe src\Monitor.cs src\Install.cs test\InstallTest.cs
if($LASTEXITCODE){throw 'Install test build failed'}
& $csc /nologo /target:exe /platform:x64 /optimize+ /define:FIXTURE /out:test\Lifecycle.exe src\Monitor.cs test\Lifecycle.cs
if($LASTEXITCODE){throw 'Lifecycle test build failed'}
Copy-Item -LiteralPath test\Lifecycle.exe -Destination test\TwgTestTarget.exe
