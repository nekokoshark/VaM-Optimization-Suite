# VaM Optimization Suite — VaM 1.22.0.13 / 1.22.0.3

[简体中文](README.md)

## Download v0.5.6

[Windows installer (EXE)](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/download/v0.5.6/VaM-Optimization-Suite-Installer-v0.5.6.exe) · [Latest releases](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/latest)

Select your exact VaM game version and game directory, then run the environment check. Install only the compatible components offered by the installer. Version 1.22.0.13 is the full target; 1.22.0.3 has a separate, limited compatibility package. See the [03 feature matrix](03-FEATURE-MATRIX.md) and [user guide](installer/README.md). Native68 is supported only on 13 native SteamVR/OpenVR with the certified automatic-VRS proxy. OFXR is for OpenXR. Not every runtime, headset or third-party modification has been tested.

## Modified game core or Mono

When Assembly-CSharp.dll or Mono/EmbedRuntime/mono.dll does not match a known version, there are two safe choices:

1. For the full set of features supported by the selected game version, back up your changes; restore the corresponding original files using the official updater; then rerun the environment check.
2. To keep your existing changes, choose the general UI compatibility mode. The installer checks the actual API and loader contracts, preserves Assembly-CSharp and Mono, and enables only compatible UI/control features. Performance, GC, BC7, cache prebuild, VRS and frame generation are not installed in this mode. Failed contracts are not bypassed.

## Existing installations

Updating the installer does not itself replace game components. The new independently tracked Keybindings 22 and ZIP64 compatibility fixes can be added to a compatible existing installation after the environment check. Full 13 users who want the updated Memory, Quest3TriggerUI and Performance components should restore the previous suite with the new installer and reinstall. The installer does not silently overwrite binaries recorded by an older transaction. Unknown or incompatible dependencies are retained and the corresponding optional fix is skipped.

See [v0.5.6 release notes (Chinese)](RELEASE-NOTES-v0.5.6-zh.md). This project does not distribute the game itself; use files from your legitimate, matching VaM installation.
