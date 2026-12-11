# Makes windows/dist/Colonel-<version>-Setup.exe to attach to a GitHub release.
#
# Needs the .NET 10 SDK and Inno Setup 6 (winget install JRSoftware.InnoSetup).
# For an installer Windows doesn't warn about, set SIGN_CERT to a code-signing certificate (.pfx) and
# SIGN_PASSWORD to its password; signtool comes with the Windows SDK. Without them it isn't signed,
# and SmartScreen asks people to click More info › Run anyway.
$ErrorActionPreference = 'Stop'
$windows = Resolve-Path "$PSScriptRoot\.."
$version = (Get-Content "$windows\..\VERSION" -Raw).Trim()
$app = "$windows\dist\app"

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish "$windows\Colonel\Colonel.csproj" -c Release -p:Platform=x64 --self-contained -o $app -nologo
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

function Sign([string[]]$files) {
    if (-not $env:SIGN_CERT) { return }
    $signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1
    & $signtool.FullName sign /f $env:SIGN_CERT /p $env:SIGN_PASSWORD /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 @files
    if ($LASTEXITCODE) { throw 'signing failed' }
}
Sign "$app\Colonel.exe"

$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }
& $iscc /Q "/DVersion=$version" "/DSource=$app" "$windows\installer\Colonel.iss"
if ($LASTEXITCODE) { throw 'Inno Setup failed' }
$setup = "$windows\dist\Colonel-$version-Setup.exe"
Sign $setup

Write-Output "Made $setup. To publish, after the Mac release is made:"
Write-Output "  gh release upload v$version $setup"
