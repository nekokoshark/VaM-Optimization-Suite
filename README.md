# VaM Optimization Suite · VaM 1.22.0.13 / 1.22.0.3

[English](README.en.md)

**v0.5.6：同一个安装器支持 1.22.0.13（原有完整路径）与 1.22.0.3（有限兼容版）。03 缺失的性能优化、默认关闭的独立候选和验证边界见 [03 功能兼容矩阵](03-FEATURE-MATRIX.md)。03 旧版本缺少后续官方安全修复，优先使用新版。**
Virt-A-Mate Windows x64 优化套件。**支持 VaM 1.22.0.13，另提供 1.22.0.3 有限兼容路径**，实际游戏文件哈希决定兼容性，不根据安装文件夹名。同一安装器内按版本选择优化与渲染功能；03 的可用范围以兼容矩阵为准。当前为 v0.5.6；各 VR 运行时组合、画质及性能收益仍需跨主机实测。

## 图形安装器（推荐）

[下载 Windows EXE 安装器 v0.5.6](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/download/v0.5.6/VaM-Optimization-Suite-Installer-v0.5.6.exe) / [最新发布页](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/latest)（约 165 MB）。可自行选择游戏版本和游戏根目录、VDXR／PSP SteamVR OpenXR／PICO XR／原生 SteamVR OpenVR，以及基础整合、Performance、VRS、OFXR、Native68、BC7；自动处理依赖下载、校验和缓存。安装后在游戏根目录生成对应 BAT。详见 [安装器说明](installer/README.md)及 [v0.4 功能与依赖清单](optimization/FEATURE-DEPENDENCIES.md)。

默认勾选备份并替换冲突渲染文件；先备份再覆盖并可恢复，用户可主动取消勾选。安装失败时弹出中文原因与处理建议，完整技术信息仍在运行日志。安装进度面板显示实际步骤、耗时与 BC7 候选文件完成数和估计剩余时间；恢复时对正常修改的 Performance 配置额外备份，再还原安装前状态。同一游戏目录可追加兼容的运行路线，生成各自 BAT；如果共享 VRS 模式、文件或已有备份不匹配，会在写入前停止。追加不会重复安装基础优化或重建 BC7。

## 批处理方案（高级用户，仅 13 版）

前往 [Releases](https://github.com/nekokoshark/VaM-Optimization-Suite/releases) 下载 **VaM-Optimization-Suite-0.5.3.zip**，解压并退出 VaM。不要把 ZIP 里的脚本直接放到旧游戏再覆盖全部文件。

### A. 四项优化整合（可独立使用）

进入 `optimization/`：运行对应 `Install-VDXR.bat`、`Install-PSP-SteamVR.bat` 或 `Install-PICOXR.bat`，指定 VaM 1.22.0.13 路径。官方依赖自动下载，锁定版本及 SHA-256，安装/回退有事务记录。

- [VaM-Load-Acceleration](https://github.com/nekokoshark/VaM-Load-Acceleration)、[VaM-Memory](https://github.com/nekokoshark/VaM-Memory)、[Quest3TriggerUI](https://github.com/nekokoshark/Quest3TriggerUI) 存在包含关系。选用与 Performance 匹配的稳定整合发行包，不把三个独立 DLL/安装器叠加；Quest3TriggerUI 的独立发行仅白名单提取缺少的公开拼音词典数据，不再安装其 DLL。
- [VaM.Performance](https://github.com/nekokoshark/VaM.Performance) 独立增加 3 个非重叠文件，16 个共用目标文件哈希一致，跳过共用文件；暂不混装与之引导版本冲突的 Load Acceleration r8 预发布。
- SteamVR 和 PICO XR 输入桥由目标本机的游戏引用编译，不分发游戏 DLL。优化核心与渲染环境区分，三种路由分别配置；启动时校验本机对应 runtime，不改变全局设置。

详见 [优化安装、版本锁与恢复说明](optimization/README.md)。

### B. VRS + OFXR 渲染（可独立使用）

进入 `render/` 双击 `Install-Render.bat`，自动获取精确的 VRS、OFXR 和 Valve loader，必要时从 OpenComposite 官方地址下载并在批准后替换、保留备份。在游戏根目录生成六个启动文件：

| Runtime | VRS 不带 FG | VRS + OFXR |
|---|---|---|
| VDXR | VaM Suite (VDXR - VRS).bat | VaM Suite (VDXR - VRS + OFXR).bat |
| PSP SteamVR OpenXR | VaM Suite (PSP-SteamVR - VRS).bat | VaM Suite (PSP-SteamVR - VRS + OFXR).bat |
| PICO XR | VaM Suite (PICOXR - VRS).bat | VaM Suite (PICOXR - VRS + OFXR).bat |

检测 PICO 双眼数据和本机校准：现场 SteamVR 路线可尝试自动启用已有 tracker，无实时眼追、无校准或 tracker 失败则固定 VRS。VDXR/PICO XR 直接 OpenXR 的动态眼追适配尚未验证，本版本安全选择固定 VRS，而不是强行启动 SteamVR。**OFXR 新开关 NVAPI VRS 同步 ON** 源码构建并通过目标回归测试；与 Native68 原生补帧独立。v0.5.4 另支持 13 版原生 SteamVR/OpenVR + 自动 VRS 的 Native68（可选，保留无补帧 BAT），03 版不开放，不覆盖其他 OpenXR 路线。已有本机高分辨率验证记录；新安装器通过隔离安装及启动静态检查，尚未面向其他头显复验。独立安装时没有 BepInEx 仍可安装渲染，输入桥可先装优化模块。GPU 必须具备对应 NVAPI/OFXR 能力。

详见 [渲染安装与实测要求](render/README.md)。

## 已做 / 待做
- [x] 锁定官方依赖、哈希、重叠优化文件去重、实际隔离安装与回退。
- [x] 两套输入桥源码编译、公开词典数据白名单提取/事务检查。
- [x] OFXR VRS 同步版源码编译及 5 项回归，三条运行时路径静态验证。
- [x] 渲染隔离安装/6 个启动检查/回退；无数据固定 VRS 后备安装检查和回退；合成眼追状态测试。
- [ ] 三种新组合真实 VaM 头显运行和控制验证（含 VDXR/PICOXR 直连动态注视点桥的进一步适配）；帧率、画质与不同 GPU 兼容性。
- [ ] 验证较新的引导版本/发行组件能与 Performance 共同使用之前，不切换稳定组合。

不含 VaM 本体、私有用户配置、场景内容、个人眼动校准、日志或第三方闭源驱动。源代码与可官方下载依赖均区分来源；用户授权的自定义 EyeVRS 构建与合法 OFXR 构建/对应源码作为 Release 资产，保留许可。请按上游项目许可证使用。


**v0.2.6-preview：** 完整同步 Quest3TriggerUI 4.6.356 的人物编辑菜单（11 项），保留 [场景原始外观重置与换头修复](optimization/SCENE-MEMORY-AND-HEAD.md) 和 [UI Assist 跨版本兼容及依赖清单](optimization/UIASSIST-COMPATIBILITY.md)。

**v0.2.7-preview：** 基于第三方 0.2.6 实测反馈修复旧版 Mono/Harmony 兼容、渲染安装非交互冲突、配置 BOM/换行恢复和中断事务。增加人物预设搜索、自动刷新、覆盖保存保护、跨目录文件查找、可选依赖自检、缩略图 LRU 与有限 GC 交互避让。详见 [人物坞与浏览器功能](optimization/QUEST3-PRESET-BROWSER.md)、[Q3 兼容构建及回归](optimization/patches/quest3-full-4356-r4/README.md)和 [Memory GC 说明](optimization/patches/memory-idle-gc/README.md)。实际 VR 全流程与大型资源库长时性能仍需要用户实测，不保证消除所有原生卡顿。
**v0.2.8-preview：** 安装事务改用 Windows 原生进程快照；人物坞新增自定义多分组、最近提交排序、后台文件索引与可见格子复用；新增诊断等级、独立长帧看门狗与可选启动观察工具。原有场景/换头/输入功能和 0.2.7 Memory 规则保留。原生单次纹理提交仍需进一步定位，未在本版做未经实机验证的同步改写。
**v0.2.9-preview：** 原生纹理缓存自动维护。保留之前已有的有效 DXT5/BC7 缓存，真实人物/场景纹理请求自动记入本机有界记录，原生写入阶段采用同目录临时文件与原子发布（不重复覆盖有效缓存）；仅在明确桌面空闲时自动补齐缺失且已知的精确请求，一次启动最多两项。没有新的一套纹理缓存、没有强制压缩格式或分辨率转换；已有可选 BC7 转换仍独立。详见 [纹理缓存维护与限制](optimization/patches/texture-cache-warm/README.md)。

**v0.2.10-preview：** 仅更新人物收藏分组卡片：在预设栏左侧展开，可点击选择区切换、名称重命名、小叉删除分组及底部加号新建；不删除人物预设或原收藏。保留 0.2.9 所有其他组件，不含新增渲染或采集改动。详见 [分组菜单说明](optimization/patches/quest3-group-drawer-r6/README.md)。

**v0.3：** 安装器启动时自动检测 GitHub 的更新正式版，确认后下载、校验、覆盖安装器并重启；修复换肤不带皮肤纹理，以及跨皮肤基底异步加载或撤销后再次换肤时贴图回退的问题。已完成真实 VR 换肤、撤销及再次换肤验收。详见 [皮肤纹理同步说明](optimization/patches/quest3-skin-texture-r7/README.md)。


## v0.4 图文指南及毛发优化

- [图文使用指南：圆盘、键盘、绑定快捷键](installer/USAGE-GUIDE.md)；安装器左侧可离线查看和放大。
- [功能与依赖对照表](optimization/FEATURE-DEPENDENCIES.md)。
- 内置自研按灯光特征自动选择的毛发近似补光与高分辨率多灯融合、OnePassHair 与 HairMagic 两种可选互斥模式。默认自研 A9；保留 4× AA，不启用紧凑 MRS。

- [性能优化原理与实测收益](installer/PERFORMANCE-GUIDE.md)，含五页因果图和测试边界。

**依赖检查（v0.5.4）：** 选择游戏目录和版本，点击右下角安装按钮下面的「依赖检查」。绿色表示已安装或已知版本匹配；黄色表示安装器可自动准备；红色表示须自行获取、版本不符或冲突；灰色表示待运行确认或不适用。每项说明对应功能与下一步操作，检查本身不下载、不修改游戏。脱衣功能需要合法安装并启用带 ACE 服装编辑器的 UIAssist（已验证示例：Patron 90、Patron 93；Free 81 不含 ACE），可另外核对 AtomCatalogue。

### 通用功能兼容模式
03 与 13 检测到现有 Assembly-CSharp.dll 或 mono.dll 不同于已知版本时，优先提供通用功能兼容模式。通过检查现有 Mono 导出接口（806 项）和核心 API 引用（420 项），保留现有核心且无需原版备份；安装圆盘、键盘及已适配的日常交互功能。个别功能不兼容时单独停用，不以一键换头作为整体安装条件。完整模式中的原生性能补丁、GC、VRS、FG 不在此模式安装范围内；已知版本的常规安装不变。隔离 03/13 使用真实自定义 Mono 与模拟修改的核心启动成功，UI 初始化、游戏资源管理器就绪、安装与恢复均已检查；不保证任意修改版或未验收的 VR 交互。已有加载器冲突或必需接口缺失仍会明确提示，不强制覆盖。

如需完整优化，仍可在具备可信同版本原版文件时，经同意、备份后恢复核心再使用常规安装。

### 安装前环境检查
选择游戏目录、版本和运行路线，点击“环境检查”。安装前如尚未检查，也会先执行此只读步骤；检查结果以已安装、可安装、不可安装显示，已安装和不可安装的模块置灰。使用通用兼容模式时仅开放通过检查的基础功能。已有事务、冲突文件、缺失接口及不支持的选项会列明原因和处理办法；改变目录、游戏版本或运行路线后需要重新检查。只读检查可能在安装器自己的缓存中准备依赖，不会写入游戏文件、恢复或启游戏。

## 核心文件经过修改时怎么办（v0.5.6）

安装器会列出具体不匹配的 Assembly-CSharp.dll 或 mono.dll。需要完整功能时，请先备份修改并通过官方工具恢复对应版本文件，再检查安装；需要保留已有修改时，可在兼容检查通过后直接使用通用功能兼容模式。不兼容的原生性能模块、GC、VRS、补帧、BC7 与预构建会自动禁用，不强行覆盖核心文件。

已安装 v0.5.5 通用兼容版或基础版时，环境检查可提示追加本版 Keybindings / ZIP64 独立兼容修复；已有完整 13 的用户如需新版 Memory、圆盘和 Performance 修复，请先通过新版安装器恢复原文件，再重新安装。详细变更见 [v0.5.6 发布说明](RELEASE-NOTES-v0.5.6-zh.md)。
