<#
  Builds UtCY-Setup-x64.exe.
  -CoreBundle  v2rayN-windows-64.zip from https://github.com/2dust/v2rayN-core-bin (Xray, sing-box, mihomo, rule files)
  -Iscc        path of ISCC.exe from Inno Setup
#>
param(
    [Parameter(Mandatory)][string]$CoreBundle,
    [Parameter(Mandatory)][string]$Iscc,
    [string]$Out = (Join-Path $PSScriptRoot '..\artifacts')
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content "$root\v2rayN\Directory.Build.props" -Raw)).SelectSingleNode('//Version').InnerText
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$stage = Join-Path $Out 'stage'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }

dotnet publish "$root\v2rayN\v2rayN\v2rayN.csproj" -c Release -r win-x64 -p:SelfContained=true -p:EnableWindowsTargeting=true -o $stage
if ($LASTEXITCODE) { throw 'publish failed' }
Get-ChildItem $stage -Recurse -Filter *.pdb | Remove-Item -Force

# Only the bin folder of the bundle, file by file, so that nothing unexpected gets in
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $CoreBundle).Path)
try {
    foreach ($entry in $zip.Entries) {
        if ($entry.FullName -notmatch '^v2rayN-windows-64[\\/](bin[\\/].+[^\\/])$') { continue }
        $relative = $Matches[1]
        if ($relative -match '\.\.' -or $relative -notmatch '\.(exe|dll|dat|srs|mmdb|metadb)$') { throw "Unexpected file in the bundle: $relative" }
        $target = Join-Path $stage $relative
        New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $true)
    }
}
finally { $zip.Dispose() }

foreach ($needed in 'UtCY.exe', 'bin\xray\xray.exe', 'bin\xray\wintun.dll', 'bin\sing_box\sing-box.exe', 'bin\mihomo\mihomo.exe', 'bin\geoip.dat', 'bin\geosite.dat') {
    if (-not (Test-Path "$stage\$needed")) { throw "Missing: $needed" }
}
Copy-Item "$root\LICENSE", "$root\THIRD-PARTY.md" $stage
Copy-Item "$root\licenses" $stage -Recurse

& $Iscc /Qp "/DAppVersion=$version" "/DStage=$stage" "/O$Out" "$root\installer\UtCY.iss"
if ($LASTEXITCODE) { throw 'Inno Setup failed' }

$setup = Join-Path $Out 'UtCY-Setup-x64.exe'
$hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLower()
"$hash  UtCY-Setup-x64.exe" | Out-File "$setup.sha256" -Encoding ascii
"UtCY $version  $([math]::Round((Get-Item $setup).Length / 1MB, 1)) MB  sha256 $hash"
