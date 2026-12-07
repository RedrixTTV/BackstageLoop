# Bumps version.txt - the only place the version is stored. The app (title bar, sidebar, tray, Settings,
# exe file details), build.bat, the installer, the file names and the GitHub release all read it from there.
#   minor (default): 1.1.0 -> 1.2.0. After 1.9.x the next one is 2.0.0, never 1.10.0.
#   patch:           1.1.0 -> 1.1.1
#   major:           1.1.0 -> 2.0.0
#   1.5.0:           set it exactly
param([string]$Part = 'minor')

$ErrorActionPreference = 'Stop'
$file = Join-Path $PSScriptRoot '..\version.txt'
$v = (Get-Content $file -Raw).Trim()
if ($v -notmatch '^(\d+)\.(\d+)\.(\d+)$') { throw "version.txt should hold a version like 1.1.0, found '$v'" }
$major = [int]$Matches[1]; $minor = [int]$Matches[2]; $patch = [int]$Matches[3]

switch -Regex ($Part) {
  '^\d+\.\d+\.\d+$' { $new = $Part }
  '^major$' { $new = "$($major + 1).0.0" }
  '^minor$' { if ($minor -ge 9) { $new = "$($major + 1).0.0" } else { $new = "$major.$($minor + 1).0" } }
  '^patch$' { $new = "$major.$minor.$($patch + 1)" }
  default   { throw "Use minor, patch, major or an exact version such as 1.5.0." }
}

Set-Content -Path $file -Value $new -NoNewline -Encoding ascii
Write-Host "Version: $v -> $new"
Write-Host "Add a '## $new' section to CHANGELOG.md, then run build.bat (or publish a v$new release on GitHub)."
