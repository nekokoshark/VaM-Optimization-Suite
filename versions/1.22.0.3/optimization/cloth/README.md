# Cloth03 candidate — local shader generation only

The runtime DLL contains no embedded resources or stock shader bytes.
The generator is self-owned algorithm source and requires a locally installed
official VaM 1.22.0.3 game, Python 3.9+, UnityPy 1.25.4 (separately obtained)
and Windows D3DCompiler_47. It checks exact stock resources.assets and
StreamingAssets/z_sha SHA values, reads the original two ComputeShader
trees, applies the existing conservative block-culling DXBC transformation,
compiles the owned bounds HLSL and creates a new bundle containing precisely
three compute objects and their one container record. It discards every
unrelated stock/template object and dependency. No DiorBear or other third-party
template is necessary.

Run Build-Cloth03Local.ps1 with GameRoot and a new Output path outside the
original game. Exact output SHA is
3958ffd53cb65eb9b1ba8a152d2b93a0e266eea1e13f9c9f6cb2acd7279a65ea.
The installer may move the resulting local-only artifact to
BepInEx/plugins/Aery.Cloth03/ClothBlocks03.local.assetbundle.
Do not distribute that generated file. The plugin is disabled by default;
when explicitly enabled, it checks original engine/core/resources identity
and the locally generated bundle hash. It retains the established first-world
original/candidate GPU output check and original-shader restoration logic.

Original03 and original13 collision ComputeShader trees are exactly equal.
The local generator produced identical SHA on repeated runs, and its three
compute trees equal the prior candidate used in the 306-case independent GPU
parity test (all output bytes equal), 1158 rule checks and 80 managed 03
ownership/restore checks. The final distributable runtime was checked to
contain zero embedded resources. No actual 03 gameplay startup/scene
performance was claimed. No stock shader binaries or third-party objects
are included in this directory.
