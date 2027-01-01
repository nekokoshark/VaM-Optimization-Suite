# VaM 1.22.0.13 — VRS + OFXR 渲染套件（预览版）

独立于四项优化整合包。目标是统一 VDXR、PSP 的 SteamVR OpenXR、PICO XR 三种启动路由；每种路由生成一份不带 FG 与一份带 OFXR FG 的 BAT。不会修改全局 OpenXR runtime 或 PICO 固件，不会启动游戏来完成安装。OpenXR 版 FG 是 OpenComposite → SteamVR OpenXR → OFXR。v0.5.3 另可安装独立的 13 版原生 SteamVR/OpenVR + 自动 VRS + Native68 路线，03 版暂不开放。

## v0.2.2：原生 SteamVR 纹理重建回退
更新自定义 VRS 桥，原生 Native68 用户的尺寸切换修复详见 [源码差分与验证](patches/resize-sync/README.md)。Native68 本身现在作为可选的 13 版模块，附带对应源码、许可证与校验。三种 OpenXR 的 OFXR 路径不变。

## 安装（普通用户）
1. 从本仓库取得 release 或检出仓库。安装和配置所需的官方 PC 串流软件、SteamVR（PSP 路线）及 NVIDIA GPU 驱动。VC++ x64 运行库请使用微软官方 https://aka.ms/vs/17/release/vc_redist.x64.exe ；与 VaM 一样不随仓库分发。
2. 在游戏退出后双击 `Install-Render.bat`，输入自己的 VaM **1.22.0.13** 根目录（有 VaM.exe、VaM_Data）。它会自动从固定 HTTPS 地址下载、校验 SHA-256 并安装 VRS、OFXR 及 Valve tracker loader；已有同哈希文件跳过，若目标不同则询问并备份，拒绝时不修改目标文件。已有 OpenComposite 为已知参考版本时直接复用，否则下载经验证的官方 x64 OpenComposite，替换前询问并备份。官方动态下载地址若改变文件哈希会停止，不静默安装未知更新。下载缓存保存在本机 LocalAppData。不能联网时，可从官方发布取得锁定资产放入缓存（见 dependencies.json）。
3. 选择你的头显运行环境作为系统当前 OpenXR runtime（通过对应官方软件设置；脚本不更改）。在 VaM 根目录启动对应 BAT：
   - VaM Suite (VDXR - VRS).bat / VaM Suite (VDXR - VRS + OFXR).bat
   - VaM Suite (PSP-SteamVR - VRS).bat / VaM Suite (PSP-SteamVR - VRS + OFXR).bat
   - VaM Suite (PICOXR - VRS).bat / VaM Suite (PICOXR - VRS + OFXR).bat
   附加 -Check 仅做路径与组件检查，不启动。没有适配 GPU、runtime 不存在或未设为当前时，按提示检查，不通过绕过安全设置解决。
4. 对应 PICO 眼追数据可用时，SteamVR 版本先提示本机校准（也可运行 Calibrate-Suite-EyeVRS.bat）。fit.bin 由目标机生成，不包含任何其他人的校准数据。没有最新双眼日志、校准缺失且用户跳过、tracker 失败或使用未经验证的直连 runtime 时选择固定 VRS。可选 -FixedOnly 使用 biorabbit 的官方 VaM VRPerfKit 固定 VRS 发行版。未安装 BepInEx 时独立渲染可安装，但输入桥不会编译；可先安装 optimization 模块。若已有输入桥则不覆盖；缺失时从随附 C# 源码针对本机游戏 Managed/BepInEx 编译，失败会报告，仍不声称输入成功。
5. 如需卸载，游戏退出后运行 Restore-Render.bat 并输入原 VaM 路径。事务按 SHA-256 恢复已有文件、删除本次新增且未被修改的文件；校准、日志、其他插件保留，不递归删除目录。现场修改冲突则停止。

```powershell
# 命令行可选
.\Install-Render.ps1 -VaMRoot 'D:\Games\VaM' -Check
.\Fetch-Dependencies.ps1 -IncludeOpenComposite
.\Install-Render.ps1 -VaMRoot 'D:\Games\VaM'
# 固定 VRS（独立后备）
.\Install-Render.ps1 -VaMRoot 'D:\Games\VaM' -FixedOnly
# 只读启动检查（示例）
& 'D:\Games\VaM\VaM Suite (PSP-SteamVR - VRS + OFXR).bat' -Check
.\Restore-Render.ps1 -VaMRoot 'D:\Games\VaM'
```

## 兼容性与验证边界

| 路线 | 运行目标 | VRS | FG | 验证 |
|---|---|---|---|---|
| VDXR | VirtualDesktopXR (Bundled) | 固定；直连眼追桥尚未验证 | OFXR V068 VRS 同步候选 2× | 静态安装/运行时路径/入口检查；未实机 |
| PSP-SteamVR | SteamVR OpenXR（与原生 Native68 区别） | 自动检测 PICO 双眼日志＋本机校准，启动已有 tracker；无数据固定 | OFXR V068 VRS 同步候选 2× | 静态入口/检测/回退；未验证本新 OFXR 组合的头显画面 |
| PICOXR | PICO XR Runtime | 固定；直连眼追桥尚未验证 | OFXR V068 VRS 同步候选 2× | 静态安装/运行时路径/入口检查；未实机 |

眼追原生组件仅在原机 SteamVR + Native68 开发路线看到有效 EyeVRS 活动。自定义 tracker 依赖 SteamVR OpenVR 接口，不能凭一份 PICO 日志就假定其适用于绕过 SteamVR 的 VDXR/PICOXR。本次实现真正的自动检测和固定后备，但直连两条路线的动态眼追适配是后续工作。PSP 路线本次改为 OFXR OpenXR；即使 tracker 启动成功，也要实际检查新日志，不能仅凭进程或文件存在认定眼追已生效。此套件不包装或冒称 Native68 即 OFXR。

## 数据与复现
- EyeVRS 自定义用户授权参考 dxgi.dll + tracker.exe（来自原机，完整匹配 C++ 源码未找到）；Valve 1.16.8 loader 从 Valve 自己的 GitHub 获取，已核实与原机字节一致。
- VRPerfKit_RSF.yml 保留原机自定义 VRS 设置：upscaling 关、fixedFoveated 开、VRS、inner/mid/outer 0.55/0.65/0.80、hiddenMask 关。当 -FixedOnly 时从官方发行取得固定 VRS，禁用额外 upscaling/hidden mask/hotkeys，保留适配配置其余字段。
- OFXR V068 层从用户公开 [VaM-OFXR](https://github.com/nekokoshark/VaM-OFXR) 源码发行 v0.68.1-test.1 构建，设置 XRFG_SERIALIZE_NVAPI_VRS=ON、XRFG_BUILD_STANDALONE=OFF。原项目标准版该开关为 OFF，不能混用。新构建为兼容候选，SHA-256 与原机修改版不同，源包与许可随 release 提供。五个独立回归通过，不表示三头显会话实测成功。
- 用 Build-OFXR.bat 可从固定源码包本机重新构建，需 Visual Studio 2022 C++ Desktop、Windows SDK（fxc）、CMake ≥3.24；原始核心/overlay/optical flow/device threading 和 cover policy 测试通过。编译版本/时间戳会影响 DLL 哈希；若自行重编，先在独立副本验证，不跳过固定版本校验。
- 公开 repository 无游戏本体、个人场景、配置记录、fit.bin、眼动日志、外部闭源驱动或游戏本体（Native68 对应源码与许可证随独立可选包提供）。OpenComposite、Valve、上游 VRPerfKit 从相应官方地址下载。自定义用户作品保留上游 MIT/依赖许可，OFXR 对应源码/许可发布为单独 release 资产。
- 依赖清单记录版本、HTTPS 地址、完整摘要；不会从不明下载站自动获取。

## 实际验收
先无 FG 再带 FG，用同一场景、分辨率、刷新率对照。查看 VaM 进程实际加载的对应 runtime DLL，以及新会话 vrperfkit_RSF.log 中 VRS 与 EyeVRS activeFrames；有 FG 版需包含同一 PID 的 OFXR session、生成帧活动、无频繁错误/伪影。固定 VRS 是回退而非动态眼追。90Hz/其他刷新率、其他 NVIDIA/AMD GPU 及控制输入必须实测。不能因为 -Check 成功就宣称头显正常。停用其他重复补帧或 FFR 功能时由用户通过官方软件明确操作。

## 本地测试记录
- 三个实际安装的 runtime manifest 与 DLL 路径已只读检查。
- 合成日志 4 个用例、眼追路由 8 个用例 PASS。
- 从目标基准 loader 的隔离 fixture 安装、六入口 -Check、事务恢复 PASS；固定后备版安装、三入口检查、恢复 PASS。没有在现用游戏 F 盘执行安装或启动。
- OFXR core、FPS overlay、optical flow、device threading（4/4 CTest）；dynamic cover policy 独立测试 PASS。
- 未运行此组合的真实 VDXR、PSP SteamVR 或 PICO XR 游戏会话；发行版本为 preview。
