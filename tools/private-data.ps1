<#
.SYNOPSIS
  Finds private data of the person who builds the mod, so that it never gets into a release.
  Dot-sourced by other scripts (. tools\private-data.ps1); does nothing on its own.

.DESCRIPTION
  None of the words are in this file. They come from the computer the script runs on: the name of the Windows account and
  its profile folder, the name of the computer and the e-mail address from git's global settings. The author's pen name is
  public, so it doesn't count.
#>

function Get-PrivateWords {
    $pen = 'ElitarnyLes'
    $common = @('user', 'users', 'admin', 'administrator', 'owner', 'public', 'default', 'desktop', 'laptop')
    $email = try { & git config --global --get user.email 2>$null } catch { $null }
    @((Split-Path $env:USERPROFILE -Leaf), $env:USERNAME, $env:COMPUTERNAME, $email) |
        Where-Object { $_ -and $_.Length -ge 4 -and $common -notcontains $_ -and ($_ -replace '\W') -ne $pen } |
        Sort-Object -Unique
}

# A pattern for any of these words, as a whole word, ignoring case; $null when there are none.
function Get-PrivateRegex {
    $w = @(Get-PrivateWords | ForEach-Object { [regex]::Escape($_) })
    if ($w.Count -eq 0) { return $null }
    [regex]::new('(?<![\p{L}\p{N}])(?:' + ($w -join '|') + ')(?![\p{L}\p{N}])', 'IgnoreCase, CultureInvariant')
}

# Looks in the bytes of a file for private words and disk paths written as UTF-8 or UTF-16. Returns descriptions of hits.
# A disk path is a letter, a colon, a slash and at least one whole folder; -OnlyWords looks for the words alone.
function Find-PrivateInBytes([string]$Path, [switch]$OnlyWords) {
    $latin = [Text.Encoding]::Latin1
    $text = $latin.GetString([IO.File]::ReadAllBytes($Path))
    foreach ($w in Get-PrivateWords) {
        foreach ($enc in @([Text.Encoding]::UTF8, [Text.Encoding]::Unicode)) {
            $at = $text.IndexOf($latin.GetString($enc.GetBytes($w)), [StringComparison]::OrdinalIgnoreCase)
            if ($at -ge 0) { "private word ($($enc.WebName), byte $at)" }
        }
    }
    if ($OnlyWords) { return }
    foreach ($m in [regex]::Matches($text, '[A-Za-z]:[\\/][\w .()-]{3,}[\\/]')) { "disk path (utf-8, byte $($m.Index))" }
    foreach ($m in [regex]::Matches($text, '[A-Za-z]\0:\0[\\/]\0(?:[\w .()-]\0){3,}[\\/]\0')) { "disk path (utf-16, byte $($m.Index))" }
}
