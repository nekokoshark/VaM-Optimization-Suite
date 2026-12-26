# Quest3TriggerUI 4.6.356 完整功能兼容版（v0.2.6-preview）

本版以用户授权公开的新版本程序 payload 为基准（4.6.356，原始 SHA-256 见 dependencies.lock.json）；保留实际人物编辑入口的 11 项分项操作、撤销、收藏、场景原始基线、保存开关、已修复的换头与 Embody 控制等。不是给旧版添加一条孤立按钮。

原固定 r5 HotLoader 和 BepInEx/Harmony 与最新本地组件哈希完全相同；Memory 桥的 Attach/Detach 及实际调用方法、字段在固定 r5 中核对存在。单一 payload 替换，旧版事务回退规则不变。

移植兼容层：
- AceDonor.cs 是入口方法的 donor，仅移植 bool 参数的打开/刷新逻辑，不复制其他 stub。UiAssistAceCompatibility.cs 按现有可用的 ACE 功能及活跃插件解析真实模式，保留刷新、上一版缓存及面板记忆。无可用 ACE 时回退原版服装页，不解除第三方付费限制，不读取用户指定 UIAP。
- MergeAceFull.cs 合入唯一入口及兼容类；PortabilityAudit.cs 替换调试用绝对目录为游戏根相对路径，移除三个无实际类型引用的历史构建引用。
- VerifyFull.cs 检查候选对比原始程序：4144 个原方法全部保留、4136 个不变，8 个修改（ACE 入口及诊断路径），16 个新增兼容方法；验证 11 项标签和实际 UI 调用、关键场景/撤销/控制类型、合法 IL 分支。UiAssistAceCompatibilityTests.cs 与 AceTestRunner.cs 为独立能力测试。

不包含个人场景、人物资料、缓存、配置或第三方付费插件、素材。用自己的合法依赖；其他材质功能的可选素材见依赖文档。本版需要按 Release 说明先恢复旧版再安装，真实 VR 中各操作和依赖版本仍需用户实测。

重建兼容层：用 C# .NET Framework 编译 AceDonor.cs + UiAssistAceCompatibility.cs（引用目标 VaM 1.22.0.13 的游戏与 Unity 程序集），分别编译 MergeAceFull.cs、PortabilityAudit.cs、VerifyFull.cs（引用 Mono.Cecil）。MergeAceFull 接收原始 4.6.356 payload、donor DLL、输出 DLL、Managed 路径和 BepInEx/core 路径；PortabilityAudit 接收合并后 DLL、输出 DLL、Managed 路径、BepInEx/core 路径、原始构建游戏根目录；VerifyFull 接收原始与最终 payload。发布的完整候选二进制由 SHA-256 锁定。此目录提供本兼容修订源码，不宣称重建全部历史 payload。
