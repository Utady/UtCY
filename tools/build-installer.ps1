<#
  Builds UtCY-Setup-x64.exe (everything) and UtCY-Update-x64.exe (only what changes from version to version).
  -CoreBundle  v2rayN-windows-64.zip from https://github.com/2dust/v2rayN-core-bin (Xray, sing-box, mihomo, rule files)
  -Cores       optional: folder with newer cores, the zip files of their own releases on GitHub as they are:
               Xray-windows-64.zip, sing-box-*-windows-amd64.zip, mihomo-windows-amd64-v1-v*.zip
  -Iscc        path of ISCC.exe from Inno Setup
#>
param(
    [Parameter(Mandatory)][string]$CoreBundle,
    [Parameter(Mandatory)][string]$Iscc,
    [string]$Cores,
    [string]$Out = (Join-Path $PSScriptRoot '..\artifacts')
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content "$root\v2rayN\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$stage = Join-Path $Out 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

$app = Join-Path $stage 'app'
$runtime = Join-Path $stage 'runtime'
dotnet publish "$root\v2rayN\v2rayN\v2rayN.csproj" -c Release -r win-x64 -p:SelfContained=true -p:EnableWindowsTargeting=true -o $app
if ($LASTEXITCODE) { throw 'publish failed' }
Get-ChildItem $app -Recurse -Filter *.pdb | Remove-Item -Force

# .NET goes into a folder of its own. The list of its files is in the deps file of the app.
New-Item -ItemType Directory $runtime | Out-Null
$deps = Get-Content "$app\UtCY.deps.json" -Raw | ConvertFrom-Json
$packs = @($deps.targets.($deps.runtimeTarget.name).PSObject.Properties | Where-Object Name -like 'runtimepack.*')
if ($packs.Count -lt 2) { throw 'The .NET files were not found in the deps file' }
foreach ($pack in $packs) {
    foreach ($kind in 'runtime', 'native') {
        foreach ($file in $pack.Value.$kind.PSObject.Properties.Name) { Move-Item "$app\$(Split-Path $file -Leaf)" $runtime }
    }
}
# Names these files. The small installer and the update inside the app only go ahead when the installed ones are the same.
$names = [string[]](Get-ChildItem $runtime -File | ForEach-Object Name)
[Array]::Sort($names, [StringComparer]::Ordinal)
$list = ($names | ForEach-Object { "$_ $((Get-FileHash "$runtime\$_" -Algorithm SHA256).Hash)" }) -join "`n"
$sha = [Security.Cryptography.SHA256]::Create()
$short = -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($list))[0..5] | ForEach-Object { $_.ToString('x2') })
$runtimeId = "$(($packs[0].Name -split '/')[1])-$short"
[IO.File]::WriteAllText("$runtime\runtime.id", $runtimeId)

# Only the bin folder of the bundle, file by file, so that nothing unexpected gets in
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $CoreBundle).Path)
try {
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName -notmatch '^v2rayN-windows-64[\\/](bin[\\/].+[^\\/])$') { continue }
        $relative = $Matches[1]
        # Belongs to Progress Software, and nothing says that others may pass it on
        if ((Split-Path $relative -Leaf) -eq 'EnableLoopback.exe') { continue }
        if ($relative -match '\.\.' -or $relative -notmatch '\.(exe|dll|dat|srs|mmdb|metadb)$') { throw "Unexpected file in the bundle: $relative" }
        $target = Join-Path $stage $relative
        New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
    }
}
finally { $zip.Dispose() }

# The bundle can be behind the releases of the cores
if ($Cores) {
    foreach ($core in @(
            @{ Zip = 'Xray-windows-64.zip'; Files = @{ 'xray.exe' = 'xray\xray.exe'; 'wintun.dll' = 'xray\wintun.dll' } },
            @{ Zip = 'sing-box-*-windows-amd64.zip'; Files = @{ 'sing-box.exe' = 'sing_box\sing-box.exe'; 'libcronet.dll' = 'sing_box\libcronet.dll' } },
            @{ Zip = 'mihomo-windows-amd64-v1-v*.zip'; Files = @{ 'mihomo-windows-amd64-v1.exe' = 'mihomo\mihomo.exe' } })) {
        $found = @(Get-ChildItem (Join-Path $Cores $core.Zip))
        if ($found.Count -ne 1) { throw "Expected one $($core.Zip) in $Cores, found $($found.Count)" }
        $zip = [IO.Compression.ZipFile]::OpenRead($found[0].FullName)
        try {
            foreach ($name in $core.Files.Keys) {
                $entry = @($zip.Entries | Where-Object Name -eq $name)
                if ($entry.Count -ne 1) { throw "$name is not in $($found[0].Name)" }
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry[0], "$stage\bin\$($core.Files[$name])", $true)
            }
        }
        finally { $zip.Dispose() }
    }
}

foreach ($needed in 'app\UtCY.exe', 'app\UtCY.dll', 'runtime\coreclr.dll', 'bin\xray\xray.exe', 'bin\xray\wintun.dll', 'bin\sing_box\sing-box.exe', 'bin\mihomo\mihomo.exe', 'bin\geoip.dat', 'bin\geosite.dat') {
    if (-not (Test-Path "$stage\$needed")) { throw "Missing: $needed" }
}
Copy-Item "$root\LICENSE", "$root\THIRD-PARTY.md" $app
Copy-Item "$root\licenses" $app -Recurse
& "$PSScriptRoot\write-licenses.ps1" -Deps "$app\UtCY.deps.json" -Bin "$stage\bin" -Version $version -Out "$app\licenses"

# The next installer deletes the files of this list that it does not have itself
$files = foreach ($folder in $app, $runtime) { Get-ChildItem $folder -Recurse -File | ForEach-Object { $_.FullName.Substring($folder.Length + 1) } }
[IO.File]::WriteAllLines("$app\files.txt", [string[]](@($files) + 'files.txt' | Sort-Object))

foreach ($name in 'UtCY-Setup-x64', 'UtCY-Update-x64') {
    $options = @('/Qp', "/DAppVersion=$version", "/DStage=$stage", "/DRuntimeId=$runtimeId", "/O$Out")
    if ($name -like '*Update*') { $options += '/DUpdateOnly' }
    & $Iscc @options "$root\installer\UtCY.iss"
    if ($LASTEXITCODE) { throw 'Inno Setup failed' }

    $setup = Join-Path $Out "$name.exe"
    $hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLower()
    $lines = @("$hash  $name.exe")
    # Read by the update inside the app
    if ($name -like '*Update*') { $lines += "runtime $runtimeId" }
    $lines | Out-File "$setup.sha256" -Encoding ascii
    "$name $version  $([math]::Round((Get-Item $setup).Length / 1MB, 1)) MB  sha256 $hash  runtime $runtimeId"
}
