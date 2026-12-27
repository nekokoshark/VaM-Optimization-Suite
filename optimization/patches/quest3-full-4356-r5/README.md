# Quest3TriggerUI 4.6.356 full compatibility r5

This payload updates the maintained 0.2.7 r4 assembly rather than
replacing it with an older original source build. It retains all
4,218 r4 methods, adds 134 methods (4,352 in total), and modifies only
52 existing method bodies. Strict target assembly/member resolution and
IL stack-depth checks passed for both local and public candidates.

Public payload SHA-256:
`E88329532BA77DD58A96273480D46419580F17724FA3CFFA163145CA886ADBE5`.

Required exact public r4 baseline SHA-256:
`CB64D6C23C663A7755193720E882F039E6D23299A376A7C131D3638A8A94C20B`.
The earlier public r4 artifact is available in this repository. The
corresponding maintained full original source is required for a donor
build; this patch is not a standalone full upstream implementation.
Use your own licensed VaM 1.22.0.13 runtime assemblies. No game binaries,
third-party paid plugins, private presets, personal logs or resource
libraries are required or redistributed here.

## Build

1. Apply PersonLibrary-and-virtualization.patch to the corresponding r4
   staged source. Build it with its canonical payload compiler, target
   namespace tag `v1224EmbodyOwner`, actual game mscorlib 2.0.0.0,
   System.Core 3.5.0.0 and BepInEx/Harmony 2.0 references. Use the compiler's
   /noconfig /nostdlib+ flags; don't reference the host's .NET 4.x runtime.
2. Compile UiVirtualOverlay.cs against Mono.Cecil from the user's own
   BepInEx/core. Run:
   ```
   UiVirtualOverlay.exe r4-public.dll updated-source-donor.dll ui-virtual.dll GAME/VaM_Data/Managed GAME/BepInEx/core
   ```
   The merger preserves unrelated original methods and uniquely renames
   cloned generated closures to avoid binding to pre-r5 callbacks.
3. Add Q3Diagnostics.cs to the matching maintained r4 source and build
   a second target-framework donor using the same namespace tag. Compile
   DiagnosticOverlay.cs against Mono.Cecil and run:
   ```
   DiagnosticOverlay.exe ui-virtual.dll diagnostic-donor.dll r5-public.dll GAME/VaM_Data/Managed GAME/BepInEx/core
   ```
   It inserts only explicitly named method-entry, call and field-store
   hooks; it doesn't replace the whole plugin Awake/Update or the
   existing scene/head/Embody/ACE methods. It removes only unused old
   payload references. New source contains no absolute private paths.
4. Compile CompatibilityGate.cs against Mono.Cecil and run:
   ```
   CompatibilityGate.exe r4-public.dll r5-public.dll GAME/VaM_Data/Managed GAME/BepInEx/core
   ```
   Any nonzero exit is a release blocker. Strict gate previously passed
   with 186 changed/new methods and zero errors.

## Person dock and performance

Person-library metadata (separate from favorites and original presets)
persists recent submitted selections, groups and membership. Column
cells on the person tab are now virtualized with a bounded visible +
prefetch pool; non-person tabs retain the old behavior. Local indexing
and disk stat work run in a background worker, with changed-path
coalescing and an occasional reconciliatory full scan. Search/sort/filter
do not alter original saved favorites. Group editing changes membership
only, not the underlying VAR or preset.

## Diagnostics

The config key [Diagnostics] DiagnosticLevel defaults to Normal
(case-insensitive Off / Normal / Verbose). Off quiets optional periodic
memory/panel output; Normal retains ordinary diagnosis; Verbose enables
legacy character/item tracing (legacy trace flags also apply), and
Q3FavDiag. Explicit one-shot checks, warnings, errors, and all
installer/transaction protections remain intact.

A separate bounded append-only log at
BepInEx/config/Quest3TriggerUI.longframe-watch.log uses monotonic
Stopwatch heartbeat and process CPU deltas. The worker starts at Q3
Awake entry, samples independently, and does not use Unity or the
BepInEx logger. At 5, 15 and 30 seconds of a gap, it records
[watchdog-live] elapsed=... classification=busy|low_cpu_wait|unknown;
on recovery, [watchdog-recovered] reports measured freeze duration.
Explicit standby enter/exit suppresses/reset observations, without
classifying low CPU as proven standby. The worker never terminates
VaM or changes game state. Before Q3 Awake there is no Q3 watchdog;
use the separate manual read-only startup watcher if needed.

Main-thread [panel-request] id=... phase=open|ready|failed panel=ace|browser
markers illuminate ACE and browser open paths. Current panel ID and
main-published bracket label also appear in the independent watchdog
records when relevant.

## Target runtime tests

Compile tests/MonoHost.cs as a host x64 executable. Compile R5Fixture.cs
as a target-runtime executable with /noconfig /nostdlib+, game mscorlib,
System, System.Core and BepInEx.dll. Set Q3_TEST_PAYLOAD to the candidate
file path, Q3_TEST_WORKER=1 for a live 5-second timeout + recovery +
standby test, then:
```
MonoHost.exe GAME R5Fixture.exe
```
Actual game Mono tested both candidates: 556 types resolved; exact
5/15/30 thresholds, low/busy/unknown, reset and panel correlation,
and diagnostic-level parsing passed. On public payload the live worker
produced the 5-second marker, recovered and suppressed all warnings
across 5.6 seconds of explicit standby. Each process returned exit 0.

PersonLibraryFixture.cs tests the pure metadata/index source;
GridUnderTest.cs and VirtualTests.cs are isolated virtual-grid model
fixtures. See corresponding patch source for the production methods.
Actual VR gestures, visual presentation, cold indexing and performance
improvement must still be verified on real devices. No claim is made
that this patch eliminates native Unity texture/JIT stalls.