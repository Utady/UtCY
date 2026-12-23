<#
  Writes the licences of the .NET libraries in UtCY, and where the source code of the included programs is, into the
  folder that ships with the app. Stops when the licence of a library is not known.
#>
param(
    [Parameter(Mandatory)][string]$Deps,
    [Parameter(Mandatory)][string]$Bin,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Out
)
$ErrorActionPreference = 'Stop'
$texts = Join-Path $PSScriptRoot 'license-texts'
$cache = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME '.nuget\packages' }
$known = Get-Content "$texts\packages.txt" | Where-Object { $_ -and $_ -notlike '#*' } | ForEach-Object {
    $part = $_.Split('|').Trim()
    [pscustomobject]@{ Pattern = $part[0]; Text = $part[1]; Copyright = $part[2] }
}

function Read-Text([string]$Path) { ([IO.File]::ReadAllText($Path) -replace "`r`n", "`n").Trim() }

# Libraries with the same text share it
$groups = [ordered]@{}
$notices = @()
$libraries = (Get-Content $Deps -Raw | ConvertFrom-Json).libraries.PSObject.Properties | Where-Object { $_.Value.type -in 'package', 'runtimepack' }
foreach ($library in $libraries) {
    $name, $number = $library.Name -replace '^runtimepack\.' -split '/'
    $folder = Join-Path $cache "$($name.ToLowerInvariant())\$number"
    if (-not (Test-Path $folder)) { throw "Package not found: $folder" }
    $files = @(Get-ChildItem $folder -Recurse -File)
    $file = $files | Where-Object Name -match '^licen[sc]e(\.(txt|md))?$' | Select-Object -First 1
    if ($file) {
        $text = Read-Text $file.FullName
    }
    else {
        $entry = $known | Where-Object { $name -like $_.Pattern } | Select-Object -First 1
        if (-not $entry) { throw "The licence of $name is not known. Add it to tools\license-texts\packages.txt" }
        $text = Read-Text "$texts\$($entry.Text).txt"
        if ($entry.Text -eq 'MIT') { $text = $text.Replace('[year] [fullname]', $entry.Copyright) }
        elseif ($entry.Copyright) { $text = "$($entry.Copyright)`n`n$text" }
    }
    if (-not $groups.Contains($text)) { $groups[$text] = @() }
    $groups[$text] += "$name $number"
    foreach ($notice in $files | Where-Object Name -match '^third-?party-?notices?\.txt$') {
        $content = Read-Text $notice.FullName
        if ($notices.Text -notcontains $content) { $notices += [pscustomobject]@{ Name = $name; Text = $content } }
    }
}
$line = '=' * 100
$sections = foreach ($text in $groups.Keys) { "$line`n$($groups[$text] -join "`n")`n$line`n`n$text`n" }
$sections += foreach ($notice in $notices) { "$line`nThird-party notices of $($notice.Name)`n$line`n`n$($notice.Text)`n" }
$head = "Licences of the .NET libraries in UtCY $Version`n`n"
[IO.File]::WriteAllText("$Out\dotnet-libraries.txt", (($head + ($sections -join "`n")) -replace "`n", "`r`n"))

# The exact versions, so that everybody can get the source code of what is installed
function Get-Number([string]$Exe, [string]$Argument, [string]$Pattern) {
    $text = (& "$Bin\$Exe" $Argument | Out-String)
    if ($text -notmatch $Pattern) { throw "No version found for $Exe" }
    $Matches[1]
}
$xray = Get-Number 'xray\xray.exe' 'version' 'Xray (\d+\.\d+\.\d+)'
$singbox = Get-Number 'sing_box\sing-box.exe' 'version' 'sing-box version (\S+)'
$mihomo = Get-Number 'mihomo\mihomo.exe' '-v' 'Mihomo Meta v(\S+)'
$sources = @"
Source code of the programs in this installer

UtCY $Version       https://github.com/Utady/UtCY/tree/$Version
Xray-core $xray   https://github.com/XTLS/Xray-core/tree/v$xray
sing-box $singbox     https://github.com/SagerNet/sing-box/tree/v$singbox
mihomo $mihomo     https://github.com/MetaCubeX/mihomo/tree/v$mihomo

The cores are the unchanged files of these releases. A core that you update inside UtCY comes from the same places,
in the version that UtCY shows you.
"@
[IO.File]::WriteAllText("$Out\sources.txt", (($sources -replace "`r?`n", "`r`n") + "`r`n"))
"Licences of $(@($libraries).Count) libraries, sources of Xray $xray, sing-box $singbox, mihomo $mihomo"
