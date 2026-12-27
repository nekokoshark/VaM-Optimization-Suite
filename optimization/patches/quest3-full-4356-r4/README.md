# Quest3TriggerUI 4.6.356 full compatibility r4

This is a selective compatibility/quality patch of the maintained full payload,
not a second independently installed Q3 plugin. The public payload is
`Quest3TriggerUI.payload.dll.disabled`; SHA-256:
`CB64D6C23C663A7755193720E882F039E6D23299A376A7C131D3638A8A94C20B`.

## Source layout and build procedure

The release payload retains all 4,144 methods in the maintainer's December
2026 full baseline (SHA-256
`0AB94AFBA00DD7902882B632F35C17AADA924B2E99A6005192D299F5F2E137DF`).
The baseline is not bundled with these source patches. Build requires the
corresponding maintainer source tree, baseline and user's own licensed VaM
1.22.0.13 managed/runtime assemblies. This package does not redistribute
those references, paid UI Assist, private presets, or diagnostic logs.

1. With the compiler's `/noconfig /nostdlib+` options, compile
   `AceDonor.cs`, `UiAssistAceCompatibility.cs`, `PersonUndoHooks.cs` and
   `UndoDonorStubs.cs` as one optimized donor library referencing the actual
   game `VaM_Data/Managed/mscorlib.dll` (2.0.0.0), System.dll, System.Core.dll
   (3.5.0.0), Assembly-CSharp, UnityEngine, UnityEngine.CoreModule,
   UnityEngine.UI, UnityEngine.UIModule and UnityEngine.PhysicsModule,
   and BepInEx/core/0Harmony.dll and BepInEx.dll.
   The stubs are only merge boundaries; they are **never** transplanted.
2. Compile `MergeAceFull.cs` against Mono.Cecil (use the game's own
   BepInEx/core/Mono.Cecil.dll, not a downloaded substitute).
   Run `MergeAceFull.exe baseline.dll AceDonor.dll local-compat.dll
   GAME/VaM_Data/Managed GAME/BepInEx/core`.
   The merger rejects any static/instance signature mismatch.
3. Apply `UI-and-performance-source.patch` to the corresponding maintained
   Q3 source directory. Compile those updated sources using the canonical
   Q3 build pipeline with tag `v1224EmbodyOwner`, targeting the exact same
   game references (do not reference the host framework). The source patch
   is a diff, not a standalone full upstream plugin.
4. Compile `SelectiveOverlay.cs` against Mono.Cecil. Run
   `SelectiveOverlay.exe local-compat.dll updated-source.dll combined-local.dll
   GAME/VaM_Data/Managed GAME/BepInEx/core`. Only the named methods and
   their dependent newly-generated closures are transplanted. Existing
   scene, head swap, and Embody methods remain intact.
5. Compile `PortabilityAudit.cs` against Mono.Cecil. Run
   `PortabilityAudit.exe combined-local.dll combined-public.dll
   GAME/VaM_Data/Managed GAME/BepInEx/core GAME`. It rewrites diagnostic
   paths to game-relative destinations and checks no private paths or
   unresolved former-payload type references remain. It uses the target
   mscorlib Path.Combine, not the compiler host framework.
6. Compile `CompatibilityGate.cs` against Mono.Cecil. Run
   `CompatibilityGate.exe baseline.dll combined-public.dll GAME/VaM_Data/Managed
   GAME/BepInEx/core`. Do not release on nonzero exit. Checks strict
   assembly versions, all external type/member resolutions, original
   method preservation, and stack-depth control-flow verification of
   every changed/new method (including exception entries).

The r4 gate passed with 4,218 methods, 74 additions, 35 original body
changes, no removed baseline method, and zero unresolved references or
stack conflicts. The previous r3 payload failed the same gate.

## Runtime regression (isolated process; no game modification)

The test code under tests/ uses the installed game Mono and Harmony,
not a misleading host-CLR-only simulation. Build MonoHost.cs as x64
host-CLR executable. Build UndoFixture.cs together with PersonUndoHooks.cs
as a separate optimized target-runtime executable using /noconfig
/nostdlib+ and game mscorlib, System, System.Core, and 0Harmony
references. Run:

```
MonoHost.exe GAME UndoFixture.exe
```

Build PublicFixture.cs as an optimized target-runtime executable using
/noconfig /nostdlib+ and game mscorlib, System, System.Core references.
Set Q3_TEST_PAYLOAD to the full path of the public payload, then run:

```
MonoHost.exe GAME PublicFixture.exe
```

Expected markers: HARMONY_TARGET_UNDO_PASS, TARGET_MONO_GETTYPES_PASS
(539 types), ACTUAL_PUBLIC_ACE_TARGET_MONO_PASS,
ACTUAL_PUBLIC_UI_POLICY_MATCH_PASS, and MONO_EXIT=0. All were verified
on the actual installed game runtime in separate isolated processes.
The fixture simulates editor capabilities and verifies the Harmony
prefix/finalizer; real-headset UI/appearance behavior still requires
in-game validation.

## User-visible changes

- Runtime-safe capability-based UI Assist clothing editor; retained undo
  with supported indexed Harmony parameters rather than unsupported
  aggregate argument injection.
- Q3 native browser takeover is configurable by purpose; plugin dialogs
  default to native file browser. Manual cross-root search is available.
- Person preset dock supports search, library view, name/date sorting,
  refresh, and preserves manually saved favorites. Person saving defaults
  off; overwrite is explicit and backs up the old VAP/JPG.
- Thumbnail decoding remains budgeted, with byte-estimated LRU eviction
  and visible/hover/drag pinning. Hidden wardrobe resync drains no more
  than one native resync per frame; native stalls still need real
  measurements.