# VaM 1.22.0.3 BC7 migration candidate

## Implemented
- `Aery.VaM03.Bc7Load.dll`: independently compiled against official03 game assemblies and public BepInEx core; guard accepts only the clean official03 or exact locally built minimal BFEC core. It preserves BC7 compressed cached textures and leaves other formats using their native Compress call. Harmony requires exactly 3 compression anchors; another transpiler present => no installation. No game binary is packaged.
- `Bc7Compat03.exe`: independently recompiled existing suite conversion policy and stream I/O (source alongside). Existing POT, complete chain, opaque color checks retained. Uses external pinned texconv dependency, no external original asset bundled.
- `Convert-BC7-03.py`: Python 3.11+ offline conversion and write-ahead transaction, explicit 03 root only, no external or shared caches, refuses all VaM processes, rejects reparse points, scans native flat Textures only. Files are backup/restore exact, conflicts block restoration. Existing raw source image packages untouched. Guard must be installed separately before convert. The exact guard/CLI/tool hashes are pinned in script.

## Testing
- Official03 and BFEC core both expose exactly 252 Finish instructions, 3 `Texture2D.Compress(bool)` call sites; native `ReadMetaJson` uses Enum.Parse and native Process reads metadata/raw and sets preprocessed; `UnityEngine.TextureFormat.BC7` enum = 25. Native `CreateTexture` takes width, height, format, mip flag and linear flag.
- GuardFixture uses managed boundary doubles, 14 PASS: all tested formats, both flags, labels/exception bounds, anchor mismatch unchanged. This is not actual Unity/Harmony or GPU execution.
- OfflineFixture: actual pinned texconv CPU on synthetic 512x512 RGB24 one-mip input 786432 -> BC7 262144 bytes; exact two raw+metadata hashes restored, normal-semantic and alpha textures rejected. No real cache or game launch. Synthetic fixture substitutes process gate solely to exercise temporary file transactions.

## Integration
1. Explicit user opt-in BC7 (conversion is lossy; native cache warm and memory are separate).
2. Stage `BepInEx/plugins/Aery.VaM03.Bc7Load.dll` on exact 03; leave enabled. Copy `Bc7Compat03.exe` and script to same directory. Pin existing lawful texconv executable or retrieve from official source; sha256 listed in script. Run `python Convert-BC7-03.py check --game <03 root> --texconv <texconv>`; then `convert` with same args only when game stopped. Use the transaction folder printed by convert. No shared cache folders, no 13 path.
3. On restore, `python Convert-BC7-03.py restore --game <03 root> --transaction <folder>` before removing guard. Do not remove guard while BC7 cache pairs remain. Partial failed transaction can be restored using state.json.
4. Rebuild via Build-BC703.ps1 when needed; rebuild source identical but Windows compiler may emit a different hash, so new artifact requires new lock. Current exact candidate pinned.

## Not implemented
13 TextureCacheWarm depended on `_pendingQueue`, `_processedQueue`, locks, task array, IsTextureCached, PreloadImage, isPreload and async Finish closure. Stock03 has a single worker, linked list, synchronous `Finish` with direct File.WriteAllText and WriteAllBytes. Compile fails on absent public APIs; an idle preload port would have to alter 03 queue lifecycle. Keeping this module disabled avoids introducing an unsafe preload or rewriting its exact cache ownership. No runtime BC7 conversion, texture-residency GPU reduction or full upstream prebuild is implied by the offline converter. Native PackageJSON and upstream prebuild need their own exact 03 worker ABI assessment.

No claims of actual 03 desktop/VR appearance, automatic conversion, full texture residency or full prior package. Existing protected source bytes and third-party binaries not included in this candidate.
