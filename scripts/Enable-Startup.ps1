$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\EmoticonPaste.exe')).Path
$startup = [Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)
$path = Join-Path $startup 'Emoticon Paste.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($path)
if ((Test-Path -LiteralPath $path) -and
    [IO.Path]::GetFileName($link.TargetPath) -ne 'EmoticonPaste.exe') {
    throw "A different shortcut already uses $path"
}
$link.TargetPath = $exe
$link.Arguments = '--minimized'
$link.WorkingDirectory = Split-Path -Parent $exe
$link.Description = 'Start Emoticon Paste in the notification area at sign-in'
$link.Save()

$saved = $shell.CreateShortcut($path)
if ($saved.TargetPath -ne $exe -or $saved.Arguments -ne '--minimized') {
    throw "Could not verify $path"
}
Write-Output "Verified $path"
Write-Output "$($saved.TargetPath) $($saved.Arguments)"
