# 图形安装器（VaM 1.22.0.13 / 1.22.0.3）

03 是有限兼容版，详细缺失/可选/默认关闭功能见 [03 功能兼容矩阵](../03-FEATURE-MATRIX.md)。旧版安装器启动时仍会自动检测稳定版本升级（只更新安装器，不自动改动游戏）。
下载 [VaM-Optimization-Suite-Installer-v0.5.3.exe](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/download/v0.5.3/VaM-Optimization-Suite-Installer-v0.5.3.exe)（约 165 MB），校验 [v0.5.3 Release](https://github.com/nekokoshark/VaM-Optimization-Suite/releases/tag/v0.5.3) 提供的 SHA-256；该页面同时列出完整功能依赖清单。Windows x64、.NET Framework 4.5+。这是未做代码签名的正式版，可从仓库中的 `Installer.cs` 与 `Build-Installer.py` 自行构建。不要关闭系统安全保护。

## 新界面

白底粉色系控制台、顶部运行环境切换、左侧游戏目录/优化/渲染/功能说明/日志导航，卡片式模块选择及底部操作栏。功能说明内置 Quest3TriggerUI 手柄、键盘、拼音、预设浏览、收藏、拍照等详细介绍，不需联网。

![Installer](screenshots/setup.png)

![Feature guide](screenshots/features.png)

## 使用
1. 退出 VaM，打开 EXE，浏览选择包含 VaM.exe 和 VaM_Data 的游戏根目录并准确选择 **1.22.0.13 或 1.22.0.3**。
2. 选择 VDXR/OpenXR、PSP SteamVR/OpenXR、PICO XR/OpenXR 或 SteamVR 原生 OpenVR。
3. 13 版按需勾选基础优化（Load Acceleration + Memory + Quest3TriggerUI，包含关系必须作为一个原子组）、Performance（可选，依赖该基础组）、VRS（不安装 / 自动眼追或固定回退 / 仅固定）、OFXR 2× 补帧、可选耗时 BC7 转换。03 版仅开放兼容矩阵中已列明的模块，以其独立选项为准。原生 OpenVR 不使用 OFXR。13 版选择自动 VRS 时可显式勾选 Native68，并保留不补帧入口；03 版、仅固定 VRS 或不安装 VRS 暂不开放。
4. 点击“检查”可先进行只读预检；点击“开始安装”才写入目标，默认勾选备份并替换冲突的 VRS/OpenComposite 文件，原文件会校验并备份；如需保留原有 VR 补丁，可取消勾选，遇冲突则停止。失败弹窗显示中文原因和处理建议，详细技术内容保留在“运行日志”。安装中显示当前阶段、耗时；BC7 按实际候选文件数显示处理数量、百分比和预计剩余时间，百分比属于当前步骤而不是整个安装。运行时由用户在对应官方软件中选好，安装器不修改全局 runtime 设置。
5. 选择游戏根目录后会自动识别 03/13 引擎、已有路线、主加载器、VRS 文件及部分已记录共用文件状态。已有路线时，选择另一个运行环境并确认追加；兼容性预检通过就只增加该路线，不重复安装基础优化或 BC7。若不同 VRS 模式或既有共享文件冲突，会停止并保留原路线。安装后在选定游戏根目录出现 `VaM Suite (所选运行环境 - 所选功能).bat`（选择 OFXR 或 Native68 时还保留无 FG 的备用入口）。支持眼追的 SteamVR 路线还生成 `Calibrate-Suite-EyeVRS.bat`。直接双击这些 BAT 即可，不需再打开安装器。若 Windows 明确要求管理员权限，新启动脚本自动发起一次正常 UAC 授权；取消则停止，不会关闭安全保护或循环提权。关闭 VaM 后，在安装器中选择同一根目录并点“恢复原文件”以按事务反向恢复；已有个人数据、校准和非套件文件不会被删除。13 版 Performance 运行后修改的配置会额外保存到原事务的 user-config-backups 中，再还原安装前的状态；备份位置见运行日志。原生 OpenVR 本地复制数据目录包含 Junction，保留以避免误删游戏数据。

## 内置与自动依赖
EXE 内嵌三份锁定的上游优化发布 ZIP（Load r5、Performance r2、Quest3 词典白名单使用的原发行）、自定义 EyeVRS 参考、合法 OFXR VRS 同步构建、上游固定 VRS 发行、Valve OpenVR SDK loader 与两套脚本和输入桥源码；完整 SHA-256 索引在资源包内，提取前逐一校验。无游戏本体、个人场景或别人的 fit.bin。
依赖目录由安装器自行管理在 LocalAppData 下；用户不需要选择依赖目录。未内置的 OpenComposite 只从官方 x64 HTTPS 地址下载并比对固定 SHA-256；若官方文件更新不匹配则停止。若检测缺少 Microsoft VC++ x64 运行库，从微软官方地址下载，校验 Microsoft Authenticode 签名再调用安装器（需要的系统提权/许可由 Windows 正常提示，不绕过）。SteamVR/Virtual Desktop Streamer/PICO Connect 本体必须从其官方软件安装；项目不私自更换驱动或运行时。OFXR 源码和许可参见 v0.1.0-preview 发布资产。

## 验证范围
已编译 EXE、内嵌载荷 SHA-256 自测；实际 EXE 解包并执行只读路由/版本检查。选择性安装的原生 OpenVR+VRS 以及 OpenXR+仅 OFXR，隔离安装/启动静态检查/回退通过，并核实未选的组件不安装。基础优化与 Performance 共用路径去重；此前确认的全套隔离安装与回退有效。仍未在三个真实头显环境验证新组合的显示、控制和帧率。VDXR、PICO XR 直连动态眼追尚未适配，本版自动使用固定 VRS。此前安装的其他 DXGI 渲染 mod 不因为未选择 VRS 就自动删除。

## 自行构建
Windows 上取得本仓库，安装 Python 3.x，运行
```powershell
python .\installer\Build-Installer.py
```
脚本自动下载锁定官方依赖、验证哈希、压缩载荷，再使用 Windows Framework64 v4.0.30319 的 csc.exe 构建 x64 WinForms EXE，并执行 `--self-test`。可选 `--cache` / `--out` 是开发者构建参数，不是普通安装器界面选项。重编哈希可能因编译器时间戳而变化，以发布校验文件为准。

## 0.2.7 安装与恢复改进

- 渲染文件冲突预先提示，图形安装器不会在非交互 PowerShell 中等待输入；未批准替换时不会写入冲突的渲染文件。
- 预构建缓存可关闭。长时间工作时持续显示阶段与心跳；预构建报告失败时先确认原始资源路径，不把失败的缓存当成已完成。
- Performance 配置仅因 UTF-8 BOM / 换行表现变化时仍可按记录恢复；实际配置内容变更或未知 DLL 仍保留原有严格冲突防护。
- 检查模式属于静态预检，不代表真实头显或核心插件已通过运行测试。已安装检查展示事务状态；恢复按原事务处理。
## 0.2.8 安装事务提速

每次事务写入/恢复仍检查所有 VaM 相关进程是否已退出；进程枚举改为 Windows 原生 Toolhelp 快照，不再反复启动 tasklist.exe。API 异常时拒绝写入，识别 VaM.exe、VaMSteamVR.exe 与 VaMOpenXR.exe，不误拦截相似名称。实际独立测试中单次进程检查中位数约 3281 ms → 44 ms；无大型资源库、关闭预构建缓存的完整核心夹具安装约 7.7 s，恢复约 4.0 s。真实用户的资源扫描、哈希校验、预构建和磁盘写入仍需实际时间，不保证同样的总体倍数。
## 0.2.9 原生纹理缓存维护

基础优化整合自动安装纹理缓存维护组件；无需手动启动第二个程序。后台原生缓存写入保护默认启用，重复有效缓存继续走原生快速路径。自动预热仅在明确桌面模式、无 VR、输入与原生队列达到空闲条件后处理已记录且完全缺失的缓存；正常 VR 游戏不主动新增压缩任务。原 BC7 预建/转换是可选独立流程，保留现有相关设置，与原生缓存维护使用同一缓存，不同时执行离线转换和游戏内写入。新组件不清理历史缓存，不承诺首次未见纹理或其他引擎原因永远不卡。

## 0.2.10 人物收藏分组卡片

只更新人物预设收藏分组的左侧卡片交互，选择区切换组、名称重命名、小叉删组、底部加号新增。原收藏、预设文件、组数据格式和 v0.2.9 的其他安装内容保持。升级请先正常退出 VaM，按原事务执行恢复，再安装新版。

## 0.3 安装器自动更新

每次打开安装器，后台检查本仓库 GitHub 最新正式发行版；新版本才弹窗，用户确认后按发行 SHA-256 校验下载的 EXE，关闭旧安装器、原子替换并重新启动。拒绝、断网、校验失败不影响当前安装器；覆盖前保留旧文件备份。不自动安装或替换 VaM 游戏文件。Preview、草稿和旧版不会被自动选择。

## 0.3 换肤纹理同步

换肤同时应用源预设中的皮肤基底与皮肤、牙齿、舌头和口腔纹理路径；支持本地预设和 VAR 路径。跨基底时同步更新异步恢复数据，避免加载结束后回退。撤销及再次换肤经真实 VR 测试通过。


## v0.4

详见 [图文使用指南](USAGE-GUIDE.md) 与 [功能及依赖](../optimization/FEATURE-DEPENDENCIES.md)。选择 Performance 时安装最新毛发完整配套；保留清晰回滚。未选择 Performance 时维持既有核心与圆盘版本。
