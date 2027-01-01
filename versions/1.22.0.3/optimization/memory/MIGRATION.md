# VaM 1.22.0.3 Memory R3 scoped release

Only project-owned plugin source and DLL are delivered. All stock game assemblies are referenced locally; no game DLL or bridge DLL is copied. R1 (3 modules) passed an actual combined 03 desktop startup; R3 is compiled against untouched official 03 and uses independent real 03 Mono semantic fixtures. Do not describe R3 as full 13 memory optimization or fully scene-accepted until such evidence exists.

Final SHA256: `A7F54A0FBDDDE66F3E433533A5E3FAFB72E2A3A820BBF622BBBD7671B453256D`.

## Enabled only on overall opt-in

Global `[Candidate] Enabled=false` is intentionally unchanged. When user opts in, eight `[Modules]` settings default true; no experimental modules exist in this release. Unsupported or failed hooks are skipped without creating fake members; startup target SHA gates and original VaM.Memory collision guard remain. All active modules are shut down in reverse order.

| Module | Evidence |
| --- | --- |
| AllocatedObjectRetirement | R1 combined actual 03 desktop startup |
| FailedAssetOperationRetirement | R1 combined actual 03 desktop startup |
| ZipEntryLookup | R1 combined actual 03 desktop startup; 960 oracle comparisons (958 cache hits), zero mismatch |
| MorphTargetStringReuse | Actual original 03 Mono 241 baseline / 432 patched checks; bridge 432; private formula identity preserved; rollback |
| DependencyErrorPropagation | Actual 03 method, 15 comparisons; dependency errors preserved, same object/lease; rollback |
| AudioEncodedStream | Actual 03 native loader, 18 checks, 0-16MiB; identical bytes/native owner released; rollback |
| TextureScratchLifetime | Actual 03 GDI decode, 48 cases, identical dimensions/format/raw bytes; rollback |
| BumpNormalRowConverter | Actual 03 GDI, 36 cases, scratch coexistence/rollback, identical raw bytes and dimensions |

## R3 release scope

Nine experimental R2 modules and their sources are physically absent. Eight tested modules only. The retained implementation and one helper source are byte-identical to R2; normalized IL comparisons cover 18 types, 110 methods, zero differences. Bootstrap changed only for module selection and messaging.

## Benefit boundaries

- Encoded audio streaming avoids the whole managed encoded file array; retains a 32KiB copy buffer and the required native allocation. Fixture covered up to 16MiB. No game FPS claim.
- Bump conversion retains only three full-width float rows instead of a full height map while preserving native math and padding. For 4096x4096 the float scratch falls theoretically from 64MiB to 48KiB; the original output allocation is unchanged. Exact result checked across 36 real 03 cases.
- Morph sharing reduces duplicate immutable strings; no claim of substantial frame-rate gain.
- ZIP lookup, retirement and error forwarding reduce repetitive lookups/incorrect object retention; no measured whole-scene gain attributed.

## Unsupported 13-specific paths (not faked)

- The original 03 queue has no QueuedImage.isPreload, DispatchPendingImages, ResolveLatestPath or PostProcessCompletedImages. Its duplicate texture-key callback still receives the newly finished texture, so transplanting the 13 reuse path would alter identity and ownership. The texture upload/decode/cache-write/completion-budget chain is excluded.
- Scene LoadCo has no GetCachedPrefab/PreloadAssetBundle anchors; the current scene preload/cancel lease and dispatcher designs target different APIs. AssetLoader lacks the 13 completion queue.
- Morph snapshot native APIs, NativeLibrary.Linked, NativeLibraryDoorstop, DAZMorphVertexFastBatch and DiorBearDrawMeshHelper do not exist in 03; their 13 core implementations cannot be shipped as plugin compatibility stubs.
- VarPackage.SyncJSONCache has only no-argument overload; CachedAddonPrefsPfx is absent. The 13-specific cache/path/scene runtime implementation is not included. No script/security or authorization logic is changed.
- Audio PCM cache is a separate project; no overlap with AudioEncodedStream.

## Rebuild

Run Build-Memory03.ps1 -GameRoot <untouched official 03 root> -BepInExCore <compatible local loader core> -Output <new path>/Aery.VaM03.MemoryCandidate.dll. It requires genuine 03 core and SharpZipLib, preserves the explicit compiler reference list and refuses overwriting output. Legacy csc produces non-deterministic assembly identifiers; use the locked SHA above for this exact delivered binary.

Only the .cs files, build script, manifest, migration report, and exact named DLL are distribution candidates. Do not copy the R2 candidate, fixture folders or any referenced stock DLLs.
