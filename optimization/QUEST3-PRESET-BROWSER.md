# Quest3TriggerUI 人物坞、浏览器与性能设置

适用于 VaM 1.22.0.13。本版继续使用原有的一份 Q3 热加载组件，不覆盖个人人物预设、第三方 VAR、UI Assist 布局或词频文件。

## 浏览器
- Q3 浏览器路径栏输入至少两个字符，点「全局查」：通过 VaM 已注册的文件索引查询 Custom、Saves、VAR 包内的受支持文件类型。不是递归扫描计算机所有磁盘。
- 原生插件添加对话框默认不被接管，避免 UI Assist / cslist 无法选中。普通人物预设等浏览器仍可用 Q3。
- 在 local.vam.quest3-trigger-ui.cfg 的 [Browser] 区段中，TakeoverNative 仍是总开关；TakeoverPluginDialogs 默认 false，TakeoverOtherDialogs 默认 true。若明确需要 Q3 接管插件浏览，可开启前者。

## 人物坞
- 「人名/拼音」匹配人物名称、中文、英文和拼音/首字母；「全部/收藏」在本地人物库和手动收藏引用之间切换。
- 「排序」循环收藏顺序、名称升序、名称降序、最近修改；只改变显示顺序，不重排或覆盖原来的收藏文件。
- 「刷新」手动重新扫描本地人物预设目录；坞打开时定期检测变化。手动收藏仍与自动库独立。
- [PresetDock] ShowLocalPersonLibrary 默认 true。EnablePersonPresetSave 和 AllowPresetOverwrite 默认 false；前者控制人物预设保存，后者控制覆盖已有预设。显式允许后，覆盖需要二次确认并备份原 VAP 与 JPG 文件。第三方 VAR 不会被改写。

## 性能
- 只给可见区域排缩略图解码，按帧预算处理并以 LRU 回收闲置纹理；可见、拖动和悬浮预览所用纹理不主动回收。大库滚动不再无限累积全部已访问纹理。
- 延迟的原生面板更新按帧逐项补做。原生单次纹理解码、形变库重建、繁重第三方插件仍可能造成停顿。尚未确认的偶发启动挂起不应被描述为已修复。
- 如有启动或 UI 兼容问题，运行 Check-Q3Compatibility.bat，按提示选择游戏目录。不会输出私人预设名称、个人词频、场景或完整原始日志。
