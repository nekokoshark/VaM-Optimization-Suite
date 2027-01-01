# External data StockSP 03 candidate
No compiler is required on the user's PC. This package contains the authored
managed DLL (with only our own native DLL as resource), authored generator
and public MinHook 1.3.4 source/license. It does not contain original or
rewritten game shader bytecode. The Runtime D3D11 shader functions are ours.
The genuine03 local generator writes StockSP.data (27456 bytes, SHA256
7D4AEC2711D7D69059009FBCE69C22221C0C8A1464380D55E4A39087A031CC67).
The native DLL accepts only that exact file length and BCrypt SHA256,
parses 7 stage records and 2 sanitizer records, then authenticates actual
runtime shader creation by exact bytecode memcmp and the 2 five-stage tuples.
Missing or different file fails before Native Initialize.
Dependency: Python 3.12 x64 and UnityPy 1.25.4 + its dependencies installed
or separately provided via -UnityPyDependencies. Official unmodified local
03 Assembly-CSharp and exact local stock shader assets required for generation.
Use a new isolated folder:
  powershell -File .\Generate-StockSP03.ps1 -GameRoot <genuine03> -OutputDirectory <new-local-build>
Generated files contain local game shader data: do not distribute them.
For a separate authorized 03 test copy only, original core local bridge
BFEC3721587603814F277BABCA2D49E2674A65A6940D44E58C711B318020D89D is required;
do not ship a game DLL. Install our Aery.VaM03.StockSP.External.dll into
BepInEx/plugins and local generated StockSP.data at
BepInEx/cache/Aery.StockSP03/StockSP.data. No other HairAA/Performance
owner concurrently. Config aery.vam03.stocksp.clean.cfg [Candidate] Enabled
defaults false. Remove plugin and generated cache/data to restore, original
core restoration follows separate local bridge procedure. No user game/HMD
launched. Actual fixture confirmed 2 exact stock SinglePass stereo tuples,
ordinary/reverseZ, mixed/unknown fallback, state restored, and OFF native.
AA compatibility only, not measured speedup and not full multi-light OnePass.
R1 conservatively composes per draw; R2 coalescing test failed (preserved
under StockOnlySplit/RTX-run3.log). Do not replace with R2 or default-enable.
Hair/HairOpt raw Add, unknown shaders, unsupported state/target native.
