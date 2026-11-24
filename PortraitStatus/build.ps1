param(
    [string]$GameDir = 'D:\Program Files (x86)\Steam\steamapps\common\MindOverMagic'
)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'mindovermagic_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
if (-not (Test-Path -LiteralPath $managed) -or -not (Test-Path -LiteralPath (Join-Path $core 'BepInEx.dll')) -or -not (Test-Path -LiteralPath (Join-Path $core '0Harmony.dll'))) {
    throw 'Game managed assemblies or BepInEx libraries were not found. Specify -GameDir.'
}
$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
$sdkVersion = (& $dotnet --version).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Could not determine the .NET SDK version.' }
$compiler = Join-Path (Split-Path -Parent $dotnet) "sdk\$sdkVersion\Roslyn\bincore\csc.dll"
if (-not (Test-Path -LiteralPath $compiler)) { throw "C# compiler not found: $compiler" }
$project = $PSScriptRoot
$sources = Get-ChildItem -LiteralPath $project -Filter '*.cs' -File | Sort-Object Name
$references = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' -File | ForEach-Object { '/reference:"' + $_.FullName + '"' })
$references += '/reference:"' + (Join-Path $core 'BepInEx.dll') + '"'
$references += '/reference:"' + (Join-Path $core '0Harmony.dll') + '"'
$response = Join-Path $project 'build.rsp'
@('/nostdlib+', '/target:library', ('/out:"' + (Join-Path $project 'PortraitStatus.dll') + '"')) + @($sources | ForEach-Object { '"' + $_.FullName + '"' }) + $references | Set-Content -LiteralPath $response -Encoding utf8
& $dotnet $compiler "@$response"
if ($LASTEXITCODE -ne 0) { throw 'Plugin compilation failed.' }
