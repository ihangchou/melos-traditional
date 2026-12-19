# Melos Traditional for Windows

> **Unofficial community fork.** This project builds on [Yourkaikai/Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10). Thanks to Yourkaikai, AmorFate and all upstream contributors. The upstream project history, authorship and licence notices are preserved. **ChatGPT assisted** with some of the code changes, tests and documentation in this branch. This is not an official Melos, Apple or OpenAI product or release.

[繁體中文](README.md) · [Fork changelog](FORK-CHANGELOG.md) · [Third-party credits and licences](THIRD-PARTY-FORK.md)

## Features

- Searches for lyrics using verified original Chinese song titles first, without guessing or machine-translating titles.
- Displays Traditional Chinese lyrics, Japanese and Korean romanisation, and Jyutping for recordings identified as Cantonese.
- Includes desktop, taskbar and full-screen lyric layouts, on-demand animated covers, one-way scrolling for long track titles and artist names, and a live audio waveform when synced lyrics are unavailable.

## Interface design

The fork builds on Melos's existing layouts. Its visual and motion design takes cues from Apple Music's synced lyrics and the iPhone's Dynamic Island, adapted for Windows.

- **A consistent look across layouts.** Stripe, Widescreen, desktop lyric cards and full-screen Focus use consistent cover-derived colours, typography and control icons. Artwork edges blend into the background instead of ending at a hard seam.
- **Motion follows the music.** The active lyric stays sharp while surrounding lines are softened. Lyrics stay legible when you scroll manually. Long lyrics in Stripe move forward with the words as they are sung, rather than bouncing back and forth. Track titles and artist names that do not fit scroll in a one-way loop.
- **A quieter fallback.** Supported layouts load animated covers when a track plays and use the static cover as a fallback during the handover. When synced lyrics are unavailable, rounded waveform bars respond to the actual playback audio instead of showing a text prompt.

## Building on Windows

You will need Windows x64, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/). For offline romanisation, also install Python 3.12 x64. From the project root, run:

    py -3.12 -m pip install --target src/AFMediaBar/Assets/Romanization/packages -r src/AFMediaBar/Assets/Romanization/requirements.txt
    dotnet build src/AFMediaBar/AFMediaBar.csproj -c Release
    dotnet test tests/AFMediaBar.Layout.Tests/AFMediaBar.Layout.Tests.csproj -c Release

See the [upstream build and usage instructions](https://github.com/Yourkaikai/Melos/tree/V2.0.10). This branch distributes source code only. It does not include personal installers, individual settings, lyric databases or cached animated covers. Official upstream updates are separate from updates to this fork.

## Licence

Melos and this fork are distributed under the [GNU GPL-3.0-or-later](COPYING). The original AF Media Bar [MIT notice](LICENSE) is preserved. Third-party assets retain their own licences; see the [third-party credits](THIRD-PARTY-FORK.md).
