[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][string]$Iscc,
    [Parameter(Mandatory)][string]$Runtime,
    [Parameter(Mandatory)][string]$Python,
    [Parameter(Mandatory)][string]$Packages,
    [string]$DotNet = 'dotnet',
    [string]$NuGetSource,
    [string]$Version = '2.0.10-traditional.1'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$target = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $target) { throw 'Use a new release staging directory.' }
$payload = (New-Item -ItemType Directory -Path (Join-Path $target 'payload') -Force).FullName
$assets = (New-Item -ItemType Directory -Path (Join-Path $target 'release') -Force).FullName
$common = @('-c','Release','-p:AppHostDotNetSearch=AppRelative','-p:AppHostRelativeDotNet=dotnet',
    '-p:MelosTraditionalRelease=true','-p:NuGetAudit=false','-p:DebugType=None','-p:DebugSymbols=false')
if ($NuGetSource) { $common += "-p:RestoreSources=$NuGetSource" }
function Publish-Project([string]$Path, [string]$Destination) {
    & $DotNet publish $Path @common -o $Destination
    if ($LASTEXITCODE) { throw "Publish failed: $Path" }
}
Push-Location -LiteralPath $root
try {
    Publish-Project 'src\AFMediaBar\AFMediaBar.csproj' $payload
    $follower = (New-Item -ItemType Directory -Path (Join-Path $target 'follower')).FullName
    Publish-Project 'installer\fork\AppleMusicFollower\MelosAppleMusicFollower.csproj' $follower
    foreach ($filename in @('MelosAppleMusicFollower.exe','MelosAppleMusicFollower.dll','MelosAppleMusicFollower.deps.json','MelosAppleMusicFollower.runtimeconfig.json')) {
        Copy-Item -LiteralPath (Join-Path $follower $filename) -Destination $payload
    }
    $runtimeTarget=(New-Item -ItemType Directory -Path (Join-Path $payload 'dotnet')).FullName
    foreach ($entry in @('host','shared','LICENSE.txt','ThirdPartyNotices.txt')) {
        Copy-Item -LiteralPath (Join-Path $Runtime $entry) -Destination $runtimeTarget -Recurse
    }
    $roman=Join-Path $payload 'Assets\Romanization'
    Copy-Item -LiteralPath $Python -Destination (Join-Path $roman 'Python') -Recurse
    $packageTarget=(New-Item -ItemType Directory -Path (Join-Path $roman 'packages')).FullName
    $allowed='^(deprecated|jaconv|janome|korean_romanizer|pykakasi|tojyutping|wrapt)([-.]|$)'
    Get-ChildItem -LiteralPath $Packages -Directory | Where-Object Name -Match $allowed | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $packageTarget -Recurse
    }
    Get-ChildItem -LiteralPath $packageTarget -File -Recurse -Filter '*.pyc' | ForEach-Object {
        Remove-Item -LiteralPath $_.FullName
    }
    Copy-Item -LiteralPath 'THIRD-PARTY-FORK.md' -Destination $payload
    $libraryNotices=Join-Path $payload 'Licenses\Dependencies'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'notices') -Destination $libraryNotices -Recurse
    $adapterHash=(Get-FileHash -LiteralPath (Join-Path $payload 'ChineseConverter.dll')).Hash
    $legacyHash='CAFF0CC5D190F5292D4615B06902BE2754C53673A69D4998F80AFD3BFECCE00A'
    if ($adapterHash -eq $legacyHash) { throw 'Refusing to package the legacy converter binary.' }
    "FORK_ADAPTER_SHA256=$adapterHash"
    $check = Start-Process -FilePath (Join-Path $payload 'AFMediaBar.exe') -ArgumentList '--package-self-test' -WorkingDirectory $payload -WindowStyle Hidden -Wait -PassThru
    if ($check.ExitCode) { throw "Package self-test failed: $($check.ExitCode)" }
    $py=Join-Path $roman 'Python\python.exe'
    $proof='[{"lang":"ja","text":"君"},{"lang":"ko","text":"사랑해"},{"lang":"yue","text":"你好"}]' |
        & $py -I -B (Join-Path $roman 'romanize.py') | ConvertFrom-Json
    if (($proof -join '|') -ne 'kimi|saranghae|nei5 hou2') { throw 'Installed pronunciation dependencies did not pass validation.' }
    & $Iscc "/DPayloadDir=$payload" "/DOutDir=$assets" "/DForkVersion=$Version" (Join-Path $PSScriptRoot 'Melos-Traditional.iss')
    if ($LASTEXITCODE) { throw 'Inno Setup did not produce the installer.' }
}
finally { Pop-Location }
