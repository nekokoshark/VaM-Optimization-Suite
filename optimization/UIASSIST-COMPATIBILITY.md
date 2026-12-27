# Quest3TriggerUI UI Assist 兼容与依赖清单

此修订只替换原 r5 payload 的服装编辑器打开入口，并添加一个能力识别类。原始 r5 其余 3315 个方法经 IL/异常处理比较保持一致，已有浏览器兼容、加载优化、输入修复、Memory/Performance 去重规则保留。独立模拟测试通过；本次未实测所有第三方 UI Assist 版本和所有真实 VR 场景。

## 服装编辑器

- 本地核对的已提供 ACE 功能的 UI Assist Patron 90 / 93 使用相同可识别的增强服装编辑器接口。
- 运行时在同一个活跃的 UI Assist 程序集中读取 ACE 模式常量、目标人物选择器、编辑器显示对象等，并明确检查该版本是否实际提供 ACE 功能。无需任何特定 UIAP 按钮、操作编号、快速启动栏或 Lee 菜单。
- 无 UI Assist、插件未启用、免费/不提供 ACE 的版本，或接口发生不兼容变更时，回退到 VaM 原生 Clothing 页。不会解锁付费功能，不会修改第三方插件或其用户配置。
- 已安装旧 suite 请先用对应安装器执行 Restore，再安装本版；勿将两个 Quest3TriggerUI payload 并行安装。游戏需退出，目标版本仍为 VaM 1.22.0.13。

## 依赖清单

| 类别 | 依赖 | 说明 |
|---|---|---|
| 基础 | VaM 1.22.0.13；Unity/Assembly-CSharp；BepInEx / Harmony | 由原游戏、固定上游加速包提供，勿重复覆盖 |
| 联动优化 | VaM.Memory、VaM.Performance | 按套件锁定组件去重；Performance 独立可选 |
| ACE | JayJayWon.UIAssist（具有 ACE 功能的版本）及 JayJayWon.AtomStorablesCatalogue | 用户自行通过官方/其合法文件安装；解耦后不再要求任何指定 UIAP |
| 浏览器 | JayJayWon.BrowserAssist、via5.AlternateUI | 可选功能，未安装时不强制 |
| 输入/预设资源 | 四个 pinyin 字典、texconv、相应本地资源 | 原有安装器字典与依赖保持 |
| 可选操作 | AcidBubbles.Embody、Timeline；LightLinker；其他插件接口因 Quest3TriggerUI 的版本和启用功能而异 | 使用自己合法安装的对应版本，不自动安装无关插件或用户数据 |

## 为什么修改本地 UI Assist 布局有时不生效？

UI Assist 主插件通常从 Saves/PluginData/JayJayWon/UIAssist/default.1.uiap 读取默认配置；快速启动栏或子菜单按钮可以引用 VAR 内其他 .uiap 文件。例如某菜单使用 Lee.UiMenu.1:/UIAssist/Cloth.uiap，则点击时会再读取 VAR 内的布局，而不是同名本地文件。保存本地副本不自动改变该引用。

如果希望以普通本地文件维护布局，可将要使用的 .uiap 保存到 PluginData，并在 UI Assist 正常编辑器内将相关「加载 UIAP」按钮的路径改为该本地文件。不要删除仍用于其他内容的 VAR。此兼容修订不依赖 Lee 菜单，也不替用户改写用户的 UIAP。

公开安装器不打包付费 UI Assist、付费内容、个性化默认预设或个人词频数据。用户应通过其合法渠道获取对应依赖。

## 构建说明

原 r5 payload SHA-256: cf6a8572fca70e276d7708a31b9313bc764283ad21c7c387486fad8875a82c39.

组件更新仅在已通过 SHA-256 校验的原始 r5 工件解包后的暂存目录内进行；新 payload 和 SHA 单独锁定，复用上游 installer 事务备份与回滚，原官方下载缓存不改写。

`patches/quest3-uiassist/` 含本次用户自有的兼容逻辑、测试、入口源码摘录、精确合并工具与替换文件。公开底稿：https://github.com/nekokoshark/Quest3TriggerUI/tree/v4.6.302-harmonycompat1。


## 完整功能所需的具体第三方包（按需安装）

以下是 4.6.302-r5 安装器版本源码及本地可用包的交叉核对结果。**优化套件的安装成功不表示这些第三方扩展自动安装完成。若要获得下表中的完整功能，需要另行合法取得、安装并按插件要求启用对应依赖。** 版本列是明确引用或本地已核对的版本，不代表所有未来版本都已实机验证。

| Quest3TriggerUI 功能 | 包名 / 路径 | 版本和备注 |
|---|---|---|
| ACE 服装编辑器、衣物快捷操作 | `JayJayWon.UIAssist` | Patron 90/93 的接口已对照；需要版本实际提供 ACE；Free 81（不提供 ACE）和未知不兼容版本回退原生 Clothing 页 |
| UI Assist 自身依赖 | `JayJayWon.AtomStorablesCatalogue` | UI Assist 元数据要求 latest；本机可用 1 |
| 内容浏览联动 | `JayJayWon.BrowserAssist` | 本机 91（可选） |
| Alternate UI 衣物面板联动 | `via5.AlternateUI` | 本机 1（可选） |
| EM Body / 第一人称控制 | `AcidBubbles.Embody` | 本机 61；源码用 latest，可用其他兼容版本 |
| 表情动画调用 | `AcidBubbles.Timeline.287.var` | 源码明确引用 287 |
| 灯光快捷控制 | `Lzswwx.LightLinker.latest` 或 `Custom/Scripts/LightLinker/LightLinker.cslist` | 插件中可配置 LightLinker 的实际路径 |
| 额外形变控制 | `vecterror._MorphCollection_.26.var` | 源码明确引用 26 的特定形变资源 |
| 透明度联动 | `HAL9001.GoingGoingGone.15.var` | 源码明确引用 15 |
| 额外物理功能 | `Skynet.BetterBends.15.var`、`Skynet.OrificeDynamics.30.var` | 源码明确引用的两个独立插件；仅在使用对应功能时需要 |

`Lee.UiMenu.1.var` 是个人 UI Assist 菜单预设及其资源，不是新版本打开 ACE 的必要依赖。使用自定义 Lee 菜单的人仍需合法取得相应预设资源。其他版本 Quest3TriggerUI 的扩展功能可能还有额外依赖，不能将本表视为对所有历史/未来版本的凭空保证。不要把整个个人 VAR 库当作 Quest3TriggerUI 的依赖。


## v0.2.6-preview（4.6.356 完整功能版）
现已同步本地完整人物编辑菜单，并把上述能力检测入口合入同一个打开/刷新方法，不再锁定 UIAP 或 ACE 数字模式。固定 r5 的 HotLoader、BepInEx/Harmony 与四份公共字典继续使用；Memory 桥所需 10 个方法/字段均在锁定 r5 中找到。
新增可选联动依赖：ToumeiHitsuji.DiviningRod（仅相关快捷操作）；Regguise.Shader_Stocking.3（可选服装材质兼容）。高级服装材质效果还可能需要用户自行取得的 ClothingOil.assetbundle；本次不分发来源未核定的素材。任何人物预设还需要其自身的 VAR 依赖。缺失可选依赖不会被安装器强制下载安装。
## 可选依赖检查与兼容性诊断

优化安装器会只读检查游戏 AddonPackages 中是否存在 UI Assist 和 AtomStorablesCatalogue 包，且不会替用户下载付费内容或修改第三方设置。UI Assist 需要在 VaM 的 Session Plugins → Add Plugin 中选择其 UIAssist.cslist 并启用，只有含 ACE 功能且接口兼容的版本才能打开增强服装编辑器。已找到 VAR 不代表运行中的插件已加载。

如遇界面缺失或兼容问题，在源码包 optimization 目录运行 Check-Q3Compatibility.bat，选择 VaM 根目录。它输出目标程序集版本、当前 Q3 payload 的 SHA-256、人物坞数量、本地人物预设及缩略图数量、近期日志错误/ACE 界面标记、可选依赖存在状态。不输出人物文件名、原始日志内容或第三方插件配置。近期日志只能说明历史执行情况，不能取代实机测试。
## 0.2.8 诊断细化

- Q3 cfg 中的 [Diagnostics] DiagnosticLevel = Off / Normal / Verbose（Normal 为默认）。常规诊断日志可降噪，关键错误和无响应观察仍保留。
- Q3 独立长帧看门狗在持续无主线程进展 5、15、30 秒时写入有限的记录，区分忙计算、低 CPU 等待及未知，并在恢复时记录，不自动退出游戏。日志在 BepInEx/config/Quest3TriggerUI.longframe-watch.log；低 CPU 记录并不能直接证明死锁。
- Check-Q3Compatibility.bat 显示诊断等级及有限的看门狗分类计数，不输出完整日志或预设路径。
- 若怀疑在 Q3 初始化前挂起，可手动运行 Watch-VaMStartup.bat 并指定游戏目录，再正常启动 VaM。它只观察对应进程 CPU、I/O、日志是否推进，默认观察五分钟；不注入、不终止游戏、不改写游戏或用户设置。