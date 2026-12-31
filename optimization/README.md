# VaM 1.22.0.13 四项目优化整合（候选版）

本目录是 VaM-Optimization-Suite 的独立优化模块：**不包含 VRS、眼追或帧生成**。三种 VR 路线共用同一套游戏核心优化；安装器不会切换系统 OpenXR 注册表、改显卡驱动、关闭安全软件或启动游戏。只在获得许可的目标 VaM 安装中使用。

## 安装与启动

1. 完全退出 VaM（包括 VaMSteamVR）。先双击 `Check-Optimization.bat`，输入目标 VaM 根目录（应含 VaM.exe）。也可拖拽 VaM 根目录或在命令行传路径。不要把目录名称中「1.22.0.12」当成实际版本依据：程序以 SHA-256 校验游戏、UnityPlayer、Mono 和 Skin 的真实字节。
2. 根据头显路径双击下列一个安装 BAT，经实时官网下载并验证固定版本，或者先把三份官方 ZIP 放入本目录 `packages/` 以离线安装。三种安装 BAT **同一核心只装一次**。
   - `Install-VDXR.bat`：VDXR 路线
   - `Install-PSP-SteamVR.bat`：PICO Space Pro 经 SteamVR 原生 OpenVR 路线
   - `Install-PICOXR.bat`：PICO XR 路线
3. 看到 `SUITE_INSTALL_PASS` 后使用所选 `Launch-*.bat`；输入同一 VaM 根目录。首次启动 PSP 若原游戏使用 OpenComposite，将利用已安装 SteamVR 的 Valve 签名 loader 在目标本机生成独立的 VaMSteamVR.exe / VaMSteamVR_Data；不会分发或覆盖游戏本体。若已有副本版本不一致，停止并要求用户备份后重新构建；不要直接删除带 Junction 的目录。
4. `Restore-Optimization.bat` 按 Performance → 加载整合的逆序恢复本次套件事务，保留原安装及原始备份。恢复不修改用户已有 VR 运行时或其独立克隆；后续启动时如 SteamVR 副本核心过时，应单独重新构建。
5. 默认不做 BC7 全量转换；缓存预建与上游已知、SHA-256 匹配的 Naturalis 源补丁仍属于加载优化安装流程。首次可能耗时耗磁盘；建议不要在游戏进行中运行。明确选择 BC7 时：

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Install-Optimization.ps1 -Action Install -Profile VDXR -GameRoot 'D:\Games\VaM' -BC7
```

默认拒绝外部缓存目录；若原游戏 prefs.json 设定了独立缓存位置且用户确认该目录允许被安装器修改，可带 `-AllowExternalCache`。目标根/关键文件重解析点和非预期原文件哈希会被拒绝。已有不同 BepInEx 或优化 DLL 时，应先使用原安装器恢复或创建干净可回退的兼容副本；**不要手工绕过检查**。

## 为什么不是四个插件各装一遍？

| 用户要求 | 实际采用 | 来源 |
|---|---|---|
| 场景与人物加载优化 | Load Acceleration 1.8.26-r5 | [固定官方 Release](https://github.com/nekokoshark/VaM-Load-Acceleration/releases/tag/v1.8.26-r5) |
| 内存优化 | 已整合在上述包中的 VaM.Memory 1.8.26 | [原项目](https://github.com/nekokoshark/VaM-Memory) |
| VR 控制、预设浏览、交互 | 已锁定上述包的 HotLoader；payload 替换为 Quest3TriggerUI 4.6.356 完整兼容版 | [原项目](https://github.com/nekokoshark/Quest3TriggerUI) |
| VR 性能优化 | VaM.Performance 0.7.70-r2 独立插件 | [固定官方 Release](https://github.com/nekokoshark/VaM.Performance/releases/tag/v0.7.70-r2) |

前 3 项在官方 Load Acceleration 1.8.26 中已经冻结合并，Memory 又与 Quest3TriggerUI 共享源码；不得把独立旧版 Memory 1.5.0、独立 Q3 loader/payload 再叠上来。四项优化套件实际只有两条核心上游安装事务。Quest3TriggerUI 仍使用 `Quest3TriggerUI.payload.dll.disabled` 由 HotLoader 加载，避免普通 DLL 重复加载。输入法词典不在 Acc 冻结包中，因此额外自动下载和验证官方完整 Quest3TriggerUI v4.6.302 ZIP，只白名单提取四个公开拼音词典（不提取 DLL、不覆盖已有字典或个人词频）。

实际比较两份官方包清单：16 个共用目标（12 个 BepInEx/core DLL、WinHTTP、Mono、Skin、Assembly-CSharp）SHA-256 **逐个完全相同**，安装第二层性能包时跳过这些相同文件，而配置按上游规则保留。主仓库当前还有 Acc 1.8.26-r8-bep5421 预发布版，包含 BepInEx 5.4.21/HarmonyX 2.9；它与 Performance 当前 legacy BepInEx 5.1/Harmony 2.0 发行包有 9 个共享文件冲突（8 个 DLL + WinHTTP）。暂不把该 r8 混入默认整合，不降级用户已有的 5.4.21，也不宣称 Performance 在 2.9 ABI 实机验证通过。后续必须先重新编译/实测性能插件与新引导的兼容性才能升级 pin。

## 三种 VR 路线的边界

核心优化不是另三份引擎 DLL；三个 BAT 使用相同且去重的组件。各路线的区别只在启动方式和本机依赖：

- VDXR：从官方 Virtual Desktop Streamer 设置选中 VDXR OpenXR runtime；需要用户合法安装兼容的 OpenComposite 游戏 loader。Launch 检查 ActiveRuntime 的真实 manifest 及 library path，并按进程设定 runtime，不允许 SteamVR 意外加载。
- PSP SteamVR：需要官方 SteamVR 和 PICO Connect/PSP 驱动正常工作；原生 OpenVR 路线校验 Valve 签名。使用本套件自动从源码编译的 SteamVaM 输入适配器；不同现存插件保留，不自动启用。仍需实际头显按键测试。
- PICO XR：需官方 PICO Connect 内置 PICO XR runtime manifest 与库、合法兼容 OpenComposite。使用本套件自动编译的 PicoVaM 输入适配器；不同现存插件保留，不自动启用，不宣称手追/专用按键已验证。
- VDXR 与 PICO XR 的当前已知 OpenComposite 参考 SHA-256 在 lock 中。由于本地安装的具体编译版本没有足够可公开分发来源证明，本模块不会下载来源不明的 loader、覆盖原 loader 或把未核验的不同版本当成等价适配。如果缺少相应 runtime/loader，将明确报出缺少依赖；用户先按官方渠道安装和验证。SteamVR/PICO/Virtual Desktop 软件必须由其官方供给。本模块的自动下载只针对两份优化核心 Release 及一份只取公开词典数据的 Q3 Release。

只检查路线：

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Launch-Optimization.ps1 -Profile VDXR -GameRoot 'D:\Games\VaM' -Check
```

PSP 需构建新的独立原生副本时，添加 `-PrepareSteamCopy`；此选项即使带 Check 也会创建该副本（不启用游戏）。实际启动验证进程载入目标 runtime 后报告 ROUTE_LOADED；请进一步用 BepInEx 日志核查所有插件和头显内 UI/键位，实际操作场景、GC、加载耗时与 FPS。静态检查不等同于实机验收。

## 精确依赖和分发

`dependencies.lock.json` 包含披露的固定官方资产 URL/SHA-256、实际目标游戏和载荷哈希，以及 r8 冲突记录。官方 ZIP 由用户机器下载、哈希检查、在不接触游戏路径的独立 staging 解压，并按原上游事务执行。若网络失败，可把下列完整官方 ZIP 手动放入 `packages/`，不需要下载源码 ZIP：
- `VaM_Load_Acceleration_1.8.26-r5.zip`
- `VaM.Performance-v0.7.70-r2.zip`
- `Quest3TriggerUI_v4.6.302.zip`（只取得公共词典，不安装独立 DLL）

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Install-Optimization.ps1 -GameRoot 'D:\Games\VaM' -Profile PSP-SteamVR -Action Check -Offline
```

该仓库只分发新的安装/适配源脚本、说明及哈希；不上传 VaM 游戏 DLL/exe/素材、PICO/Virtual Desktop 专有软件、用户场景或本机个人配置、缓存、下载 ZIP。上游 Release 各自包含其声明的第三方许可证，请遵守其许可证。

## 验收范围

- 已实际下载官方 r5 和 Performance r2 发行 ZIP；SHA-256 与官方 GitHub Assets 完全一致。
- 对比清单确认 16 个共享目标 SHA 一致；r8/Performance 的引导冲突被排除。
- 在单独的 fixture，用本机游戏托管引用和已许可的精确核心目标创建 **无场景/无个人资源** 的最小测试布局，真实调用上游 Worker 的只读 Check，返回 WORKER_DEPENDENCIES_PASS、PORTABLE_INIT_PASS、WORKER_PREFLIGHT_PASS、CHECK_PASS。
- 当前开发机实际 reference VaM installation 的 Mono 和 Performance 已被后续其他实验修改，不属于此固定发行组合，未覆盖当前游戏，也不因文件夹名称相同而宣称兼容它。
- 本地三种 VR 路线实际头显渲染、控制器交互、UI 和性能尚未完整跨机实测。这是候选版，不把源码与包验证描述成全部头显已支持，也不承诺固定 FPS 提升。

## 输入适配源码与构建

`src/steam`、`src/pico` 各保存原机已有项目的 Bridge.cs / Input.cs / Signals.cs；没有游戏引用 DLL 或预编译插件。每次套件安装后，`Build-InputBridge.ps1` 使用目标 VaM_Data/Managed + 本次共同的 BepInEx/core 进行本机 C# 编译（Windows .NET Framework64 C# compiler）。两个插件放到不同 BepInEx/plugins 目录，但仅对应的运行路线启用其 OVRInput 桥；VDXR 路线不启用这两个桥。编译已在隔离 fixture 通过；这证明联合依赖的静态编译可用，不能替代具体头显按键/交互实测。已有不同版本输入桥不会自动覆盖或启用，明确保留并提示。还原会删除本次新增且 SHA-256 未变化的输入桥；若被用户后来修改，则停止并保留该文件。

源代码只负责游戏输入映射；无 PICO 固件、运行时或眼动数据复制。独立构建（只输出到指定目录，不安装）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Build-InputBridge.ps1 -GameRoot 'D:\Games\VaM' -OutputDir 'D:\Temp\BuiltAdapters'
```
## 目标游戏版本与验收记录

**VaM 1.22.0.13 / Windows x64 / Unity Mono**。不以目录名判断版本。稳定 Acc r5 上游 manifest 仍保留旧的 1.22.0.12 标签，但其 Assembly-CSharp、Mono、Skin 的 base/target SHA-256 清单与标注 1.22.0.13 的 Acc r8 一致；Performance 官方 .13 UnityPlayer 校验同时适用。精确支持的 Assembly-CSharp 原始 base 为 b368d7a6bf3c2a51861741d26c13a0e92e687db55c99c6285320717d7e4978db / e48a6639a2d07a1bfceddf05164a66ada9cefac837fee0f1d65df9ca4e2063bc / 6f049438c4515cf0539d3044ffb04d5412d76aa9955d71bfaa17bd287e18f286，目标为 2440172dcd4fc5bf71b677fc464cc26d7ea0e8d5289209c37217f7870df6875c。拒绝未知核心或 UnityPlayer 字节构建。

2026-12-24 隔离测试记录（不涉及当前运行的用户游戏）：
- 真实上游两层核心安装：WORKER_PREFLIGHT_PASS、CHECK_PASS、Acc INSTALL_PASS、Performance COMPATIBILITY_PASS hashes=5 dependenciesPresent=2、Performance INSTALL_PASS changed=3、SUITE_INSTALL_PASS；反向恢复 Performance 3 个文件、Acc 20 个文件、SUITE_RESTORE_PASS。
- 共享的 16 个文件在第二包完全跳过。两种 C# 输入桥以同套 BepInEx/Harmony 和游戏 Managed 实际编译，SteamVaM 与 PicoVaM 均通过。
- 完整 Q3 官方 v4.6.302 ZIP 只解压四个公开拼音词典数据；原有词典不覆盖，夹具验证新增 3 个、保留 1 个、精确撤销新建 3 个，未解压任何 Q3 DLL。
- VDXR 使用本机真实 Virtual Desktop Streamer  manifest/库的静态路由校验通过；PICO XR 识别到本机目标库，但当前是 elevated 工具进程且 ActiveRuntime 为 VDXR，按设计阻止不正确启动，无注册表修改。用户可正常非提权启动或通过 PICO Connect 选择 PICO XR Runtime 后重新 Check。两者都没有启动游戏或进行头显验收。

- 最终组合带两条本机编译输入桥再次运行真实安装与恢复：两种 BRIDGE_BUILD_PASS，SUITE_INSTALL_PASS，PSP-SteamVR 使用本机真实签名 Valve OpenVR loader/client 的静态 ROUTE_CHECK_PASS；随后 Performance 恢复 3 个文件、Acc 恢复 20 个文件，SUITE_RESTORE_PASS，SteamVaM.dll 与 PicoVaM.dll 均精确撤销。Q3 数据提取/备份/恢复另行隔离测试通过。仍未执行三种头显内实际游戏验收。


## v0.2.3 安装兼容性修复
全新游戏缺少 `PerformancePatches/SkinMeshPartDLL.dll` 时，套件仅从已通过 SHA-256 验证的 VaM.Performance 官方依赖中暂存同哈希的完整目标文件，由原安装事务管理安装及卸载恢复。现有不匹配 DLL 仍拒绝，不降低 VaM 版本校验。

### UI Assist compatibility (v0.2.4-preview)
See [UI Assist compatibility and dependency notes](UIASSIST-COMPATIBILITY.md). The installer ships the preset-independent Quest3TriggerUI revision; no third-party paid plugin or personal UIAP is bundled.


### v0.2.5-preview：场景保存与换头
参见 [场景原始外观重置、保存开关及通用换头](SCENE-MEMORY-AND-HEAD.md)。

### v0.2.6-preview：完整人物编辑菜单

单一 Quest3TriggerUI payload 升级至 4.6.356 完整功能兼容版，保留本地 11 项人物编辑、撤销、场景原始基线和保存开关；仍通过固定 r5 的原事务安装和恢复。详见 [构建与校验说明](patches/quest3-full-4356/README.md)。

## v0.4

详见 [图文使用指南](../installer/USAGE-GUIDE.md) 与 [功能及依赖](FEATURE-DEPENDENCIES.md)。选择 Performance 时安装最新毛发完整配套；保留清晰回滚。未选择 Performance 时维持既有核心与圆盘版本。
