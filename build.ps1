# Builds, tests and packages DevLink.
#   .\build.ps1                 -> artifacts\DevLink (app folder), portable zip, installer (if Inno Setup is installed), SHA256SUMS.txt
#   .\build.ps1 -SkipInstaller  -> everything except the installer
param([switch]$SkipInstaller, [switch]$SkipTests)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

[xml]$props = Get-Content Directory.Build.props
$version = $props.Project.PropertyGroup.Version
$out = Join-Path $PSScriptRoot 'artifacts'
$app = Join-Path $out 'DevLink'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }

if (-not $SkipTests) {
    dotnet test -c Release
    if ($LASTEXITCODE) { throw 'Tests failed' }
}

foreach ($proj in 'src/DevLink.App', 'src/DevLink.Mcp') {
    dotnet publish $proj -c Release -o $app
    if ($LASTEXITCODE) { throw "Publish failed: $proj" }
}
Copy-Item LICENSE, THIRD-PARTY-NOTICES.txt $app

$zip = Join-Path $out "DevLink-$version-win-x64-portable.zip"
Compress-Archive -Path "$app\*" -DestinationPath $zip

if (-not $SkipInstaller) {
    $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
              "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $iscc) { throw 'Inno Setup 6 not found. Install it (winget install JRSoftware.InnoSetup) or pass -SkipInstaller.' }
    & $iscc /Q "/DAppVersion=$version" "/DSourceDir=$app" "/DOutputDir=$out" installer\DevLink.iss
    if ($LASTEXITCODE) { throw 'Installer build failed' }
}

Get-ChildItem $out -File | ForEach-Object { "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLower())  $($_.Name)" } |
    Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
Get-ChildItem $out -File | Format-Table Name, @{n='MB'; e={[math]::Round($_.Length / 1MB, 1)}}
