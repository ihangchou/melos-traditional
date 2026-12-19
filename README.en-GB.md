# Melos Traditional for Windows

[繁體中文](README.md) · [Changelog](FORK-CHANGELOG.md) · [Third-party credits and licences](THIRD-PARTY-FORK.md)

This unofficial Windows fork of [Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10) displays lyrics in Traditional Chinese and **supports animated album covers from Apple Music**.

## Animated album covers

When a track has animated artwork, supported layouts load it when that track starts playing. There is no need to download artwork for the whole playlist in advance. The static cover stays visible while the animation loads and remains in place if no animation is available.

## Lyrics and layouts

Stripe, Widescreen, desktop lyric cards and full-screen Focus all take their colours from the cover, which blends into the background at the edge. The line being sung stays sharp, and the other lines are easy to read when you scroll manually. In Stripe, long lines move forward with the words instead of sliding back and forth. Track titles and artist names loop in one direction only if they do not fit. If there are no synced lyrics, the waveform responds to the audio playing. The lyrics take cues from Apple Music, and the waveform from the iPhone's Dynamic Island.

For Chinese songs, the app looks up lyrics by a verified original title first, rather than guessing. Japanese and Korean lyrics can show romanisation, and songs identified as Cantonese can show Jyutping.

## Credits

Thanks to Yourkaikai, AmorFate and all upstream contributors. This fork preserves the original commit history, copyright and licence notices. ChatGPT assisted with some of the code changes, tests and documentation. This is not an official release by Melos, Apple or OpenAI.

## Building on Windows

You will need Windows x64, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). For offline romanisation, also install Python 3.12 x64. From the project root, run:

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

See the [upstream build and usage instructions](https://github.com/Yourkaikai/Melos/tree/V2.0.10). This branch distributes source code only. It does not include personal installers, individual settings, lyric databases or cached animated covers. Official upstream updates are separate from updates to this fork.

## Licence

Melos and this fork are distributed under the [GNU GPL-3.0-or-later](COPYING). The original AF Media Bar [MIT notice](LICENSE) is preserved. Third-party assets retain their own licences; see the [third-party credits](THIRD-PARTY-FORK.md).
