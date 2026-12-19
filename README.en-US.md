# Melos Traditional for Windows

> **Unofficial community fork.** Continued from [Yourkaikai/Melos V2.0.10](https://github.com/Yourkaikai/Melos/releases/tag/V2.0.10). Thanks to Yourkaikai, AmorFate and upstream contributors. Upstream history and copyright notices are retained. **ChatGPT assisted** with parts of this fork's code, tests and documentation. This is not an official Melos, Apple or OpenAI release.

[繁體中文 / Build instructions](README.md) · [Fork changelog](FORK-CHANGELOG.md) · [Third-party notices](THIRD-PARTY-FORK.md)

The fork adds Traditional Chinese lyric presentation, verified Chinese-title-first lookup, optional Japanese/Korean romanisation and Jyutping, on-demand animated cover art, and revised desktop and full-screen players. No personal build, account data, cached audio, lyrics or covers is distributed with this source release.

## Interface design

The fork builds on Melos's existing layouts. Its visual and motion design takes cues from Apple Music's synced lyrics and the iPhone's Dynamic Island, adapted for Windows.

- **A consistent look across layouts.** Stripe, Widescreen, desktop lyric cards and full-screen Focus share a cover-derived colour approach, a typographic hierarchy and a consistent control-icon style. Artwork edges blend into the background instead of ending at a hard seam.
- **Motion follows the music.** The active lyric stays sharp, while surrounding lines are softened and remain readable during manual browsing. Long lyrics in Stripe advance with the sung words rather than bouncing back and forth. Overflowing titles and artist names loop in one direction.
- **A quieter fallback.** Supported layouts load animated artwork on demand and retain static artwork as a fallback during the handover. When synced lyrics are unavailable, rounded waveform bars respond to the actual playback audio instead of showing a text prompt.

Licence: [GPL-3.0-or-later](COPYING); the original AF Media Bar [MIT notice](LICENSE) and third-party notices are retained.
