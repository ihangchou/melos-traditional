# Fork changes
## 2026-12-20 · Interface documentation

Documented design inspiration and the Windows fork's visual and motion changes in the bilingual README. Added Windows demonstration screenshots, contributor credits, and a privacy notice for the fork. No application code changed.

## 2026-12-19 · Windows community snapshot

Modified from Melos V2.0.10, upstream commit 9f1e23766080b7bd5b6a228661ab4d0373899dae. ChatGPT assisted with parts of the implementation, tests and documentation.

- Added Traditional Chinese lyric handling, recording-verified Chinese title lookup, Japanese/Korean romanisation and Cantonese Jyutping.
- Refined lyric navigation, typography, shared palettes, artwork transitions, on-demand animation, scrolling labels and native no-lyrics waveforms.
- Avoided redundant native waveform drawing and kept unused Janome bytecode out of Windows build outputs.
