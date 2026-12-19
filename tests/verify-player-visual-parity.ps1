param([string]$Dotnet='dotnet')
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$filter=@(
    'PlayerDeckVisualParity','PlayerHoverVisual','WideLyricOptics','WideAdaptiveContext',
    'WideReadingTitle','WideCardCover','WideLyricReadability','PanelArtworkPalette',
    'VerifiedAppleArtwork','ArtworkLoader','ArtworkRecovery','ApplePlayerIcon','HiFiTransport',
    'AppleMotion','WindowsMotion','StripeLyric'
) | ForEach-Object {"FullyQualifiedName~$_"}
& $Dotnet test (Join-Path $PSScriptRoot 'AFMediaBar.Layout.Tests\AFMediaBar.Layout.Tests.csproj') -c Release --filter ($filter -join '|') --nologo
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
$focusTests=@(Get-ChildItem -LiteralPath $PSScriptRoot -Filter 'focus-*.test.mjs' -File | ForEach-Object FullName)
if(!$focusTests.Count){throw 'Expected Focus parity tests were not found.'}
& node --test @focusTests
exit $LASTEXITCODE