#requires -Version 7
<#
.SYNOPSIS
  Builds the mod and packs a zip that unpacks straight into the game folder. Publishes nothing.

.DESCRIPTION
  Output: dist\MiSideAccess-<version>.zip. Inside:
    Mods\MiSideAccess.dll
    UserLibs\prism.dll
    UserData\MiSideAccess\            README.html, LICENSE.txt, THIRD-PARTY-NOTICES.html
    UserData\MiSideAccess\licenses\   licenses of Prism
    UserData\MiSideAccess\lang\<code>\ language packs from src\MiSideAccess\Localization (for example zh)
  The guide is made from README.md. It is HTML, because such a file opens in a browser with Enter and a screen reader can
  move through its headings.

  The build goes to .local\package-build and doesn't touch the game folder or the normal build output.

  No zip is made when something is missing, when the version in the mod's file differs from the newest "## x.y.z" entry in
  CHANGELOG.md, or when the files contain private data of the person who builds them.

.PARAMETER Demo
  Makes the package for MiSide Demo (dist\MiSideAccess-<version>-demo.zip) instead of the full game.

.PARAMETER GameFolder
  The game folder, if it isn't in the default place.

.EXAMPLE
  pwsh -NoProfile -File tools\package.ps1
  pwsh -NoProfile -File tools\package.ps1 -GameFolder "D:\SteamLibrary\steamapps\common\MiSide"
#>
param([switch]$Demo, [string]$GameFolder = "")

$ErrorActionPreference = "Stop"
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
. (Join-Path $PSScriptRoot "private-data.ps1")

$problems = [Collections.Generic.List[string]]::new()
function Add-Problem([string]$text) { $problems.Add($text) }
function Stop-IfProblems {
    if ($problems.Count -eq 0) { return }
    Write-Output "No package was made. Problems: $($problems.Count)."
    $problems | ForEach-Object { Write-Output "- $_" }
    exit 1
}

# 1. Documents: what is missing is known before the build.
$docs = @(
    @{ From = "README.md"; To = "README.html"; Lang = "en" }
    @{ From = "THIRD-PARTY-NOTICES.md"; To = "THIRD-PARTY-NOTICES.html"; Lang = "en" }
)
foreach ($f in @($docs.From) + @("LICENSE", "CHANGELOG.md", "lib\prism.dll", "lib\prism-licenses\NOTICE", "lib\prism-licenses\prism\mpl-2.0.txt")) {
    if (-not (Test-Path -LiteralPath (Join-Path $repo $f))) { Add-Problem "missing file $f" }
}
$private = Get-PrivateRegex
foreach ($d in $docs) {
    $p = Join-Path $repo $d.From
    if (-not (Test-Path -LiteralPath $p)) { continue }
    $text = [IO.File]::ReadAllText($p)
    if ($private -and $private.IsMatch($text)) { Add-Problem "$($d.From) contains the name of the Windows account or other private data" }
    if ($text -match '\.local\\|ZAWIERA-SPOILERY') { Add-Problem "$($d.From) is a working log (it points to the .local folder), not a guide for players" }
}
$packsRoot = Join-Path $repo "src\MiSideAccess\Localization"
$packs = @()
if (Test-Path -LiteralPath $packsRoot) {
    $packs = @(Get-ChildItem -LiteralPath $packsRoot -Directory | Where-Object {
        $_.Name -ne "en" -and (Test-Path -LiteralPath (Join-Path $_.FullName "meta.txt"))
    } | Sort-Object Name)
    foreach ($pack in $packs) {
        if (-not (Test-Path -LiteralPath (Join-Path $pack.FullName "core.txt"))) { Add-Problem "language pack $($pack.Name) lacks core.txt" }
    }
}
$newest = $null
if (Test-Path -LiteralPath (Join-Path $repo "CHANGELOG.md")) {
    $head = Select-String -LiteralPath (Join-Path $repo "CHANGELOG.md") -Pattern '^##\s+\[?v?(\d+\.\d+\.\d+)' | Select-Object -First 1
    if ($head) { $newest = $head.Matches[0].Groups[1].Value } else { Add-Problem 'CHANGELOG.md has no heading like ## 0.22.0' }
}
$spoilers = Join-Path $repo "tools\smoke\check-spoilers.ps1"
if ((Test-Path -LiteralPath $spoilers) -and (Test-Path -LiteralPath (Join-Path $repo ".local\spoiler-denylist-ZAWIERA-SPOILERY.txt"))) {
    $paths = @($docs.From | ForEach-Object { Join-Path $repo $_ } | Where-Object { Test-Path -LiteralPath $_ })
    $said = @(& $spoilers -Paths $paths)
    if ($LASTEXITCODE -ne 0) { $said | Write-Output; Add-Problem "the spoiler check failed (see above)" }
}

# 2. Build: its own output and intermediate folders, always from scratch, without copying to the game.
$name = if ($Demo) { "demo" } else { "full" }
$projDir = Join-Path $repo $(if ($Demo) { "src\MiSideAccess" } else { "src\MiSideAccess.Full" })
$out = Join-Path $repo ".local\package-build\$name"
$obj = Join-Path $projDir "obj\package"
foreach ($dir in @($out, $obj)) { if (Test-Path -LiteralPath $dir) { Remove-Item -LiteralPath $dir -Recurse -Force -Confirm:$false } }
$buildArgs = @("build", $projDir, "-c", "Release", "-o", $out, "-v", "quiet", "-nologo", "-clp:ErrorsOnly",
    "-p:NoDeploy=true", "-p:DebugType=none", "-p:IncludeSourceRevisionInInformationalVersion=false", "-p:IntermediateOutputPath=obj/package/")
if ($GameFolder) { $buildArgs += "-p:$(if ($Demo) { 'DemoGameDir' } else { 'FullGameDir' })=$($GameFolder.TrimEnd('\', '/'))" }
& dotnet @buildArgs | Write-Output
$dll = Join-Path $out "MiSideAccess.dll"
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $dll)) { Add-Problem "the build failed (see above)"; Stop-IfProblems }

# 3. The mod's file: version and private data.
$info = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion
$version = ($info -split '\+')[0]
if ($newest -and $newest -ne $version) { Add-Problem "the version in the mod's file is $version, but the newest entry in CHANGELOG.md is $newest" }
foreach ($hit in Find-PrivateInBytes $dll) { Add-Problem "MiSideAccess.dll: $hit" }
foreach ($hit in Find-PrivateInBytes (Join-Path $repo "lib\prism.dll") -OnlyWords) { Add-Problem "prism.dll: $hit" }
Stop-IfProblems

# 4. A folder laid out like the game folder.
$stage = Join-Path $repo ".local\package-build\$name-zip"
if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force -Confirm:$false }
$user = Join-Path $stage "UserData\MiSideAccess"
foreach ($dir in @("Mods", "UserLibs", "UserData\MiSideAccess\licenses")) { [void](New-Item -ItemType Directory -Force -Path (Join-Path $stage $dir)) }
Copy-Item -LiteralPath $dll -Destination (Join-Path $stage "Mods")
Copy-Item -LiteralPath (Join-Path $repo "lib\prism.dll") -Destination (Join-Path $stage "UserLibs")
Copy-Item -LiteralPath (Join-Path $repo "LICENSE") -Destination (Join-Path $user "LICENSE.txt")
Copy-Item -Path (Join-Path $repo "lib\prism-licenses\*") -Destination (Join-Path $user "licenses") -Recurse
foreach ($pack in $packs) {
    $langDir = Join-Path $user "lang\$($pack.Name)"
    [void](New-Item -ItemType Directory -Force -Path $langDir)
    Copy-Item -Path (Join-Path $pack.FullName "*") -Destination $langDir -Recurse
}

$links = @{ "LICENSE" = "LICENSE.txt" }
foreach ($d in $docs) { $links[$d.From] = $d.To }
foreach ($d in $docs) {
    $md = [IO.File]::ReadAllText((Join-Path $repo $d.From)).Replace('lib/prism-licenses', 'licenses').Replace('`LICENSE`', '`LICENSE.txt`')
    $title = if ($md -match '(?m)^#\s+(.+?)\s*$') { $Matches[1] } else { "MiSide Access" }
    $body = (ConvertFrom-Markdown -InputObject $md).Html
    # Links to files of the repository: those in the package stay, others become plain text.
    $body = [regex]::Replace($body, '(?s)<a href="([^"]+)"[^>]*>(.*?)</a>', {
            param($m)
            $to = $m.Groups[1].Value -replace '^\./'
            if ($to -match '^(https?:|mailto:|#)') { return $m.Value }
            $file, $anchor = $to -split '#', 2
            if ($links.ContainsKey($file)) { return "<a href=""$($links[$file])$(if ($anchor) { "#$anchor" })"">$($m.Groups[2].Value)</a>" }
            $m.Groups[2].Value
        })
    $html = "<!DOCTYPE html>`n<html lang=""$($d.Lang)"">`n<head>`n<meta charset=""utf-8"">`n<title>$([Net.WebUtility]::HtmlEncode($title))</title>`n</head>`n<body>`n$body</body>`n</html>`n"
    [IO.File]::WriteAllText((Join-Path $user $d.To), $html, [Text.UTF8Encoding]::new($false))
}

# 5. The zip, and a check after it is written.
$dist = Join-Path $repo "dist"
[void](New-Item -ItemType Directory -Force -Path $dist)
$zip = Join-Path $dist "MiSideAccess-$version$(if ($Demo) { '-demo' }).zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force -Confirm:$false }
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try { $entries = @($archive.Entries | Where-Object { $_.Name } | Select-Object FullName, Length) } finally { $archive.Dispose() }
$need = @("Mods/MiSideAccess.dll", "UserLibs/prism.dll", "UserData/MiSideAccess/LICENSE.txt", "UserData/MiSideAccess/licenses/prism/mpl-2.0.txt") +
    @($docs | ForEach-Object { "UserData/MiSideAccess/$($_.To)" }) +
    @($packs | ForEach-Object { "UserData/MiSideAccess/lang/$($_.Name)/meta.txt"; "UserData/MiSideAccess/lang/$($_.Name)/core.txt" })
foreach ($n in $need) { if ($entries.FullName -notcontains $n) { Add-Problem "the zip lacks $n" } }
if ($problems.Count -gt 0) { Remove-Item -LiteralPath $zip -Force -Confirm:$false; Stop-IfProblems }

Write-Output "Done: $zip"
Write-Output "Version of the mod: $version."
Write-Output "Size of the zip: $((Get-Item -LiteralPath $zip).Length) bytes."
Write-Output "SHA-256 of the zip: $((Get-FileHash -LiteralPath $zip).Hash)"
Write-Output "SHA-256 of MiSideAccess.dll: $((Get-FileHash -LiteralPath $dll).Hash)"
Write-Output "Files in the zip: $($entries.Count)."
$entries | ForEach-Object { Write-Output "- $($_.FullName), $($_.Length) bytes" }
exit 0
