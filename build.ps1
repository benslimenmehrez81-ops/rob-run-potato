$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

Write-Host '========================================' -ForegroundColor Magenta
Write-Host ' ROB RUN - POTATO GRAPHICS PRO' -ForegroundColor Magenta
Write-Host ' Windows build' -ForegroundColor Magenta
Write-Host '========================================' -ForegroundColor Magenta

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if (-not $dotnet) {
    throw ' .NET 8 SDK not found. Install the .NET 8 SDK, reopen PowerShell, then run this script again.'
}

$sdks = & dotnet --list-sdks
if (-not ($sdks -match '^8\.')) {
    throw '.NET 8 SDK is required. Install .NET 8 SDK (not only the runtime).'
}

Write-Host '[1/3] Publishing ROB RUN for Windows x64...' -ForegroundColor Cyan
if (Test-Path '.\publish') { Remove-Item '.\publish' -Recurse -Force }
& dotnet publish '.\RobRun.csproj' -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o '.\publish'
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed. Copy the FIRST error message and send it for fixing.' }

$exe = Join-Path $PSScriptRoot 'publish\RobRun.exe'
if (-not (Test-Path $exe)) { throw 'Publish finished but RobRun.exe was not found.' }

Write-Host '[2/3] Checking Inno Setup 6...' -ForegroundColor Cyan
$candidates = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
) | Where-Object { $_ -and (Test-Path $_) }

if ($candidates.Count -gt 0) {
    Write-Host '[3/3] Creating Setup.exe...' -ForegroundColor Cyan
    & $candidates[0] '.\installer\RobRun.iss'
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup failed. The portable app is still available in publish\RobRun.exe.' }
    Write-Host 'SUCCESS: dist\Setup.exe created.' -ForegroundColor Green
} else {
    Write-Warning 'Inno Setup 6 not found. Installer was skipped; the app is ready at publish\RobRun.exe.'
    Write-Host 'Install Inno Setup 6 and rerun this script if you also want Setup.exe.' -ForegroundColor Yellow
}

Write-Host ''
Write-Host 'Launching ROB RUN...' -ForegroundColor Green
Start-Process -FilePath $exe
