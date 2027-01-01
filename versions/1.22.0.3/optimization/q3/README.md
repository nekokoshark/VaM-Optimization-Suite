# VaM 1.22.0.3 Quest3TriggerUI restricted candidate

Candidate only. Do not enable the public 03 certification flag on the basis of this report.

## Evidence and scope

- Original clean official 03 Assembly-CSharp SHA-256: 6817470F0F82D668461FBA2E58CE2A954AB5AE68F0F9DA693330AB2CB50FE6BB.
- Independently prepared Core bridge r2 SHA-256: BFEC3721587603814F277BABCA2D49E2674A65A6940D44E58C711B318020D89D.
- Input candidate with original diagnostic paths: 8FBF43F1D864F826C20840494C1355E682417844D80215790E2E30FA9E806A0F. Root independently observed real isolated 03 startup with HotLoader load, payload awake/update, exactly one runtime instance, all four dictionaries loaded, no fatal/MissingMethod/Harmony exception. Startup only, not all VR operations.
- Portable candidate (this source package): EB4E3167C3ABDF0F043CF903ADC510A36014CAF463F012D143897E5DBD51AF09. Compiled against official 03 Managed and exact bridge. NOT yet runtime-smoked. Relative to 8FBF, four diagnostic source files changed; eight hardcoded path sites now use the current instance ConfigPath. Normalized IL comparison including generated static values: 4103 old methods, 4096 unchanged, seven diagnostic methods changed, six path getters added, no removed methods. No old installation path strings or known incompatible references remain.
- Source: existing self-owned Q3 4.6.356 r7 donor with targeted exclusions; not byte-for-byte reconstruction of the public 13 binary. Public 13 unchanged.

## Visible and gated features

Retained CANDIDATE UI: full keyboard (ordinary keys, Ctrl/Shift/Alt/Win locks, offline pinyin), controller gesture detection and temporary shortcut binding, radial menu/pinned tiles, vision/navigation UI, ordinary existing UI groups including Embody, clothing/native fallback, pointing, person/presets, lighting integration, expressions, playback, shot cameras (pose recording, not video), character controls, standby/recovery. Optional scene/plugin dependencies retain existing requirements. Startup only was tested; headset controls and individual ordinary UI actions remain unverified.

Removed from source and UI: VR video recording (DiorBear external camera registration absent), HairPerfProbe (missing diagnostic spatial-hash counters), Doorstop GC icall repair (missing 03 NativeLibrary Linked API). No stub implementations or pretend menu actions.

Hidden/not admitted: OnePassHair and HairMagic mode controls, DLSS UI and overlay activation, SSS, physics package/budget and Performance hair options. Physics budget startup and ticking disabled. Selected autonomous load/profiling installer calls disabled. Retained general source is not certification of all legacy features.

OPH/HM helpers separately compile on bridge: HairMagic.SharedHost D52B3CC2082D9EA424E0681AC813197C65C7A2E95CCFC45535433E2D8313C981, OnePassHairControl 63B91CDC078494DD70F5E1C804F9E7FE0EF43A370788C56EA5DA5CED0AF7D833. Neither activated/runtime tested or included in Q3 package/install list. Keep buttons absent until native-AA/eye/capture and switch/revert tests pass.

## Rebuild

Archive contains only 172 self-owned C# sources, SHA-256 index, build script and report. No original VaM executable, core/Unity DLLs, personal data, VAR, texture, or third-party dictionary files included.

Use the Windows .NET Framework compiler with user-supplied clean official 03, exact bridge and pinned BepInEx/Harmony:

    .\Build-Q3-03.ps1 -OfficialGameRoot 'D:\VaM-Official-03' -CoreBridge 'D:\03-bridge\Assembly-CSharp.03.bridge.r2.candidate.dll' -BepInExCore 'D:\Verified-BepInEx\core' -OutputDirectory 'D:\SeparateBuild\Q3-03'

Script verifies all source hashes and known Unity/Core/bridge/BepInEx/Harmony hashes, rejects overwritten output DLL and output inside the clean game root. New compiler builds may differ by MVID/hash; record and smoke the result.

## Isolated candidate installation

In an exited isolated 03 test game with prepared Core bridge and BepInEx bootstrap, place only:

| Target relative to game | SHA-256/source |
|---|---|
| BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.HotLoader.dll | Pinned public HotLoader; 0B116AB9C876998883E82D3E838D2993F29F8CD63E404F00BDB70E06C67E7E99 |
| BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.payload.dll.disabled | Portable candidate; EB4E3167C3ABDF0F043CF903ADC510A36014CAF463F012D143897E5DBD51AF09 |
| BepInEx/plugins/Quest3TriggerUI/pinyin_dict.txt | Official Quest3TriggerUI_v4.6.302.zip entry; fdeda443ce9f21044d697455ba4b07e1b6a1b7d34b818c83b61fd052ea963eea |
| BepInEx/plugins/Quest3TriggerUI/pinyin_fuzzy.txt | Same official ZIP; 2e3fe618e2bb371cfffaed65318fed5b9fd60ec2e42932cf076a9bfaf926680d |
| BepInEx/plugins/Quest3TriggerUI/pinyin_initials.txt | Same official ZIP; ecf0283578dc0ef98c532a5a04a82367cb41f213e40fc0b3fd90d1230d6ecc37 |
| BepInEx/plugins/Quest3TriggerUI/pinyin_syllables.txt | Same official ZIP; 4b16b34bce2c184ce09199edcdbc3c9c3b65fdc67833ba15ce29ef70774f4635 |

No second ordinary payload DLL. Do not install unadmitted OPH/HM controller, assume compatibility with unrecognized Core, or copy personal config. UI generated from code, no extra texture/script resource required for basic input smoke. Optional texture conversion tools, ClothingOil bundle, external scene plugins are not basic input prerequisites.

Verify logs: exact candidate hash, RuntimeReady, Awake/Update, one active runtime, all dictionaries loaded; no Harmony/MissingMethod errors. Then verify real headset keyboard entry/release, radial hold/selection, gesture binding and menu actions. These checks do not certify advanced features.
