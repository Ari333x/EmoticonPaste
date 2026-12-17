[CmdletBinding()]
param([switch]$Test)

$ErrorActionPreference = 'Stop'
$msbuild = $env:EMOTICONPASTE_MSBUILD
if (-not $msbuild) {
    $msbuild = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe'
}
if (-not (Test-Path -LiteralPath $msbuild -PathType Leaf)) {
    throw 'MSBuild not found. Set EMOTICONPASTE_MSBUILD to the path to MSBuild.exe.'
}

$target = if ($Test) { 'Test' } else { 'Build' }
$project = Join-Path $PSScriptRoot 'EmoticonPaste.csproj'
& $msbuild $project /nologo /verbosity:minimal "/target:$target" /property:Configuration=Release
if ($LASTEXITCODE -ne 0) {
    throw 'Check the error above. If the app is running, choose File > Exit and try again.'
}
