[简体中文](README.md) | **English** | [繁體中文](README-ZH_TW.md)

# PCLCE Lite

<div align="center">

**A personal fork of PCL Community Edition**

![Version](https://img.shields.io/badge/version-2.2.9-1171D1?style=for-the-badge)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-0078D4?style=for-the-badge&logo=windows)

[Download](https://github.com/CGZN/PCLCE-Lite-Release/releases) |
[Changelog](CHANGELOG.md) |
[Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues) |
[Source](https://github.com/CGZN/PCLCE-Lite-Release) |
[Upstream PCL CE](https://github.com/PCL-Community/PCL-CE) |
[PCL original](https://github.com/Meloong-Git/PCL)

</div>

> ⚠️ This is a **third-party personal fork**. It is not published by the PCL authors or the PCL CE team.
> Please report problems to [this repository's Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues), **not** to PCL or PCL CE upstream.

## What is this

PCLCE Lite is maintained by **CGZN**. It is a secondary development based on [PCL Community Edition](https://github.com/PCL-Community/PCL-CE), which in turn derives from [Plain Craft Launcher 2](https://github.com/Meloong-Git/PCL).

The goal of this fork is to "subtract and harden on top of the original, and keep iterating":

- **Downloads allowed**: removed the restriction that disallowed downloading the game in mainland China;
- **Subtract**: removed telemetry reporting, the region policy, the Link / EasyTier multiplayer modules, community notice cards, and all kinds of promotional entries;
- **Harden**: filled in launch security protections missing upstream (legacy Log4j2 mitigation, Minecraft2Shell mitigation, the official `logging` channel, version file verification and backup/restore);
- **Adjust policy**: loader compatibility changed from "blocking" to "advisory only", leaving the choice to the user;
- **Active development**: while keeping the above direction, continue fixing defects, syncing upstream security and critical bug fixes, and accepting evaluated new features.

## Differences from upstream

### Privacy and network access

- Removed telemetry reporting, the region policy module, and the Link / EasyTier multiplayer modules.
- Removed the community notice card on the launch page, the snapshot-build promo banner in Personalization, and the "going international" banner plus translation platform entry in Language settings.
- Announcements and the community DoH service (including `doh.pysio.online`) are used normally; no additional domain-level restrictions are applied.

### Downloads and loaders

- Game downloads are not region-restricted.
- Loader compatibility is advisory only: Forge, NeoForge, OptiFine, etc. can be selected together; notices are merged on the cards, and selections are no longer greyed out, cleared, or rejected by the install pipeline.
- When several main loaders are selected, only one is actually installed (Forge + NeoForge resolves to NeoForge); verify the combination yourself.
- OptiFine's NeoForge compatibility handling (`RequiredNeoForgeVersion`) is synced; version lists are sorted as required and never hidden.

### Launch security

| Feature | Description |
|---|---|
| Pre-launch security check | Detects instances using vulnerable Log4j2 (< 2.10) or `lwjgl-freetype` (< 3.4) before launch. Notice only, never blocks; "don't show again" is available |
| Legacy Log4j mitigation | Injects `-Dlog4j.configurationFile` for 1.7.2–1.16.5, pointing at bundled patched configs consistent with Mojang's official ones, choosing the matching layout version at the 17w15a boundary; can be disabled per instance under Instance settings → Advanced, with `LaunchAdvanceDisableLegacyLog4jFix` as the global switch |
| Version JSON `logging` field | Implements the official `logging.client` channel: downloads the config to `assets/log_configs`, verifies SHA1, then injects the argument; falls back to the bundled config automatically on failure without interrupting launch |
| Minecraft2Shell mitigation | While assembling the library list, decides dynamically by the `lwjgl-freetype` version itself: native libraries of any 3.3.x / 3.4.x and legacy `-mojang` builds are replaced with Mojang's 2.15.0 patched branch; for 3.4.3 / 3.4.1 the core library is replaced as a whole, while 3.3.x only replaces the per-platform native libraries (the core Java binding stays on its original version); if nothing matches, the pre-launch notice and the instance upgrade entry cover it |
| Argument precedence | User / modpack supplied > debug-level log4j config > version JSON official config > bundled patched config |

### Version file maintenance and backups

The Manage card on the instance overview page provides **Verify version files**, and the left sidebar of Instance settings offers a **Version file backups** subpage:

- Verification follows `inheritsFrom` down to the base vanilla version and compares all subfields and library entries (`sha1`, `rules`, etc.) of `libraries`, `assetIndex`, `downloads`, and `logging` against Mojang's official manifest; the diff is shown as a list and written only after confirmation, keeping loader sections, `inheritsFrom`, and personal edits as-is.
- Before writing or restoring, a timestamped and labeled backup is created under `.pclbak/` in the version directory, keeping the latest 5 by default (the legacy single `.json.pclbak` is also recognized).
- The "Version file backups" subpage lists backups and shows a diff summary of the selected backup against the current file; before restoring, the current file is automatically saved as a `pre-restore` backup, so restoring itself can be undone.
- **FreeType security upgrade** on the instance overview page: shown as an upgrade card for instances whose effective `lwjgl-freetype` is below 3.4 and not replaced by the native library override table; on confirmation, only the whole `org.lwjgl:lwjgl-freetype` group in the base vanilla JSON is replaced with the 3.4.x entries declared in the official JSON (if the official JSON still declares only 3.3.3, it reports that upgrade is unavailable), and a `freetype` backup is created before writing.

### Interface and branding

- The display name in the title bar and About page is `PCLCE Lite`.
- The icon is a flat brand-blue `#1171D1` square with a white `PCLCE Lite` wordmark (vertical `PCLCE` on the left, large `Lite` on the right); `icon.png`, `icon.ico`, `icon.icns`, `icon.svg`, and the embedded About page icon are updated together.
- Fixed preset instance icons not showing; relative paths in existing configs are normalized to packaged resource URIs.
- The About page's "About" card lists Plain Craft Launcher 2, PCL Community Edition, PCLCE-65534, and PCLCE Lite with their relationships and official links, with the current version shown on the PCLCE Lite row; the "Developer" card lists LTCat (龙腾猫跃), PCL Community, and CGZN; "Special thanks" lists individuals and organizations that helped.
- The Minecraft purchase prompt required by the PCL license is kept: `Beta` / `Release` builds prompt to support the game when no Microsoft profile is detected, and "maybe later" does not block launch; local `Debug` builds do not show it.

## Who is this for

- Users who want game downloads to work normally;
- Users playing old versions such as 1.7.2–1.16.5 who also care about launch security;
- Users who need non-mainstream loader combinations selected together.

Not for:

- Users who need built-in multiplayer;
- Users on Windows ARM64, Linux, macOS, or other non-Windows x64 platforms;
- Users on older Windows 10 or earlier systems, or without .NET 10 unless using the portable build.

## Supported platforms and availability

| Platform | Architecture | Status |
|---|---|---|
| Windows 10 1809 (17763)+ / Windows 11 | x64 | ✅ Supported and verified (the only release target) |
| Windows ARM64 / Linux / macOS | — | ❌ Out of scope; not verified, not supported |

- Download: [Releases](https://github.com/CGZN/PCLCE-Lite-Release/releases). Each release provides a **framework-dependent** package (requires [.NET 10 Desktop Runtime](https://get.dot.net/10)) and a **self-contained portable** package (bundles the runtime).
- Changelog: [CHANGELOG.md](CHANGELOG.md).
- Feedback: [this repository's Issues](https://github.com/CGZN/PCLCE-Lite-Release/issues); please do not submit to upstream repositories.
- Contributing and development: [CONTRIBUTING.md](CONTRIBUTING.md) (development docs link to `docs.pclc.cc`).

## License and compliance

- `PCL.Launcher/`, `PCL.Launcher.Core/`: [PCL custom license](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/PCL.Launcher.Core/LICENCE)
- Everything else: [Apache License 2.0](https://github.com/CGZN/PCLCE-Lite-Release/blob/main/LICENSE)

As required by the PCL license, this fork:

1. States clearly that it is an independent third-party work based on PCL, with a name starting with `PCL` plus a recognizable third-party suffix (`PCLCE Lite`);
2. Keeps the original author **龙腾猫跃 (Meloong)** credited on the About page together with the donation link;
3. Publishes its source code and continues to use the original license as usage terms;
4. Keeps the Minecraft purchase prompt;
5. Keeps blue as the interface's primary hue and offers no donation-unlock-like features;
6. Points feedback to this fork's source repository and does not direct users to upstream PCL / PCL CE.

## Credits

- [龙腾猫跃](https://github.com/Meloong-Git) — author of Plain Craft Launcher
- [PCL Community](https://github.com/PCL-Community) — maintainers of PCL Community Edition
- [MerlinKitsune](https://github.com/MerlinKitsune) — provided some high-quality code
- Every third-party component author listed in `metadata.json`
