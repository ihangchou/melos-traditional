# Windows x64 release build

This folder builds the unofficial Melos Traditional installer, not an upstream Melos release. Its automatic updater does not use the upstream Melos manifest.

Use PowerShell 7, the SDK version in `global.json` and Inno Setup 6. The script requires separately prepared Windows x64 .NET 10 Desktop Runtime files (the `host`, `shared`, licence and notice files), CPython 3.12 x64 with its licence, and the exact packages in [requirements.txt](../../src/AFMediaBar/Assets/Romanization/requirements.txt). Prepare the packages in a new directory with `py -3.12 -m pip install --target <directory> -r src/AFMediaBar/Assets/Romanization/requirements.txt`. Do not pass a live installation, a personal Python environment, or a directory containing user data.

    .\installer\fork\build-release.ps1 -OutputDirectory <new-directory> -Iscc <ISCC.exe> -Runtime <runtime-directory> -Python <python-directory> -Packages <packages-directory>

The build defaults to a per-user installer. The Apple Music follower is optional. WebView2 is needed for Focus; if Windows is missing it or the Visual C++ runtime, obtain the prerequisites from Microsoft. The installer is not digitally signed. Release SHA-256 values are for checking file integrity, not a signature.

Before publishing, verify the installed program using the installer's `/VERIFY=1 /VERYSILENT /NORESTART /NOCLOSEAPPLICATIONS /DIR=<separate-test-directory>` mode. Run the installed `AFMediaBar.exe --package-self-test` and `MelosAppleMusicFollower.exe --self-test`. Include the corresponding fork sources, this installer recipe, licence notices, and the matching source archives for redistributed copyleft dependencies.

The converter DLL in fork builds comes from the [OpenCC adapter](../../src/Compatibility/ChineseConverter), rather than the legacy CHTCHSConv NuGet binary. The assembly name is kept only to satisfy Lyricify Lyrics Helper's public conversion calls. It contains no Microsoft conversion code.

## Dependency notices

The bundle keeps application, font, shader and interface-asset notices, as well as the licence files shipped with the local Python packages and the .NET and Python runtimes. The additional .NET package notices in [notices](notices) cover: WindowsMediaController 2.5.6, CommunityToolkit.Mvvm 8.4.0, Lyricify Lyrics Helper 0.2.1, Microsoft.Extensions 10.0.1, Microsoft.Web.WebView2 1.0.4314.35, Newtonsoft.Json 13.0.3, OpenccFmmsegLib 1.4.0, SharpZipLib 1.4.2, TagLibSharp 2.3.0 and WPF-UI 4.2.0. TagLibSharp is a separate, replaceable DLL; its matching source is [TaglibSharp-2.3.0.0](https://github.com/mono/taglib-sharp/tree/TaglibSharp-2.3.0.0).
