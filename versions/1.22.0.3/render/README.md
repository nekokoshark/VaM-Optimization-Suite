# VaM 1.22.0.3 — VRS + OFXR 独立渲染适配（v0.5 有限兼容）

本目录仅针对官方 VaM 1.22.0.3，独立于 1.22.0.13。v0.5 开放版本独立安装/恢复路径，`game.certified=true` 仅指已验证的安装、回退与对照范围，不表示真实头显功能或实景性能通过验收。实际眼追、FG、画质及不同 GPU 仍需用户实测。建议用统一安装器选中03版本；不要修改版本哈希或全局运行环境。

## 适配范围与验证边界

| 路线 | 运行目标 | VRS 候选 | FG 候选 | 当前 03 验证边界 |
|---|---|---|---|---|
| SteamVR-OpenVR | 原生 SteamVR / OpenVR | 固定；PICO 双眼日志与本机校准驱动动态候选 | 不支持 OFXR（OFXR 要求 OpenXR） | 隔离文件安装、回退及桌面 DXGI 代理加载通过；真实头显画面未认证 |
| VDXR | VirtualDesktopXR (Bundled) | 固定；直连眼追尚未认证 | OFXR V068 2× | 候选入口、路径与依赖检查，不代表头显正常 |
| PSP-SteamVR | OpenComposite → SteamVR OpenXR | PICO 双眼日志、本机校准与固定后备 | OFXR V068 2× | 候选入口、路径与依赖检查，不代表新组合的头显正常 |
| PICOXR | PICO XR Runtime | 固定；直连眼追尚未认证 | OFXR V068 2× | 候选入口、路径与依赖检查，不代表头显正常 |

03 官方基准的 Assembly-CSharp.dll、UnityPlayer.dll、VaM.exe 和 Mono 哈希均由版本独立清单锁定；不接受未知游戏文件，也不会复制 13 的游戏核心。SteamVaM 和 PicoVaM 输入桥已针对 03 官方 Managed/BepInEx 编译通过；输入实际手柄交互仍需验收。

原生 SteamVR + Native68 的历史研究不等同于上述 OFXR OpenXR 路线。Native68 不打包，原机眼追活动和性能数字也不是 03 的实测结论。

## 安装与恢复说明（认证开放后适用）

- 使用相应官方 PC 串流软件、SteamVR、NVIDIA 驱动，VC++ x64 运行库由微软官方提供：https://aka.ms/vs/17/release/vc_redist.x64.exe 。不随仓库分发游戏本体或第三方闭源驱动。
- 待对应功能通过独立认证后，通过安装器选择 1.22.0.3、合法本机游戏根目录，以及已认证的渲染选项；不直接调用未认证脚本。脚本只修改目标安装目录，不改系统 OpenXR runtime 或 PICO 固件。
- 依赖从锁定 HTTPS 地址取得并校验 SHA-256。已有匹配文件复用；需要替换时按事务记录备份。不静默安装未知更新。原生 OpenVR 路线不提供 OFXR。
- 对于已认证的动态 VRS 路线，目标机自行生成校准文件，缺少有效双眼日志或跟踪失败时使用固定后备；不包含其他用户的校准数据。不依赖 PICO 日志单独判断直连运行时的动态眼追可用性。
- 如需恢复，使用同一版本安装器的恢复入口，事务按 SHA-256 恢复原文件，删除本次新增且未被修改的文件，保留其他插件、日志与校准文件；用户修改冲突时停止。旧版和新版事务不得混用。

## 依赖来源及复现

- EyeVRS 自定义 dxgi.dll + tracker.exe 为用户授权的参考组件，完整匹配 C++ 源码未找到。Valve 1.16.8 loader 从 Valve 官方仓库取得并固定哈希。原生纹理尺寸切换修复的历史技术记录见 [源码差分与验证](patches/resize-sync/README.md)，不表示 03 上通过头显认证。
- VRS 候选配置保持已有半径 0.55/0.65/0.80，upscaling 与 hidden mask 关闭；固定后备使用 biorabbit 的 VaM VRPerfKit。具体画质仍需在对应 03 运行环境验证。
- OFXR V068 从 [VaM-OFXR](https://github.com/nekokoshark/VaM-OFXR) v0.68.1-test.1 源码构建，使用 XRFG_SERIALIZE_NVAPI_VRS=ON、XRFG_BUILD_STANDALONE=OFF。历史独立回归及构建成功不等同于该版本真实游戏补帧通过。构建脚本 Build-OFXR.bat 需要 Visual Studio 2022 C++ Desktop、Windows SDK（fxc）及 CMake ≥3.24。
- 不分发私人场景、用户设置、fit.bin、眼动日志、游戏核心或 Native68 私有 DLL。第三方依赖来源及许可见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## 待完成实际验收

在同一 03 场景、分辨率、刷新率下先验证无 FG，再验证对应 FG 组合。确认运行时实际加载、VRS 和 EyeVRS activeFrames、OFXR 会话与生成帧活动、无频繁错误或伪影；并实测手柄输入及画质。仅通过独立夹具、桌面代理加载、命令行检查、构建或启动入口，不足以认定头显真实运行与性能收益。未完成认证的功能保持关闭。
