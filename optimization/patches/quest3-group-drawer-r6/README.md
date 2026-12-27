# Quest3TriggerUI 4.6.356 r6 — 人物收藏分组卡片

仅替换公开 r5 的人物分组菜单代码，不改变原有收藏、人物预设、索引、排序、虚拟化或兼容层。点击「所有分组」或当前分组按钮，在人物预设栏左侧展开子分组卡片；点击选择区切换，名称区进入重命名，小叉删除该分组及组内关联，不删除人物预设或收藏；底部「＋」创建新分组并进入命名。分组过多时支持分页，保留成员编辑操作。数据继续使用原 person-library.tsv 格式。

## 构建依据
- r5 公开负载 SHA-256 `e88329532ba77dd58a96273480d46419580f17724fa3cffa163145ca886adbe5`。
- r6 公开负载 SHA-256 `87fb15578019642320c935647d94b369e9905d29a1620ad8c2491074a79b6677`。
- 将 PersonGroupDrawer.patch 应用到上一版 r5 donor 源码，再用相同游戏 .NET2/3.5 引用构建 donor。编译 GroupDrawerOverlay.cs（引用 Mono.Cecil），用 `<exact-r5-public.dll> <compiled-donor.dll> <output.dll> <VaM_Data/Managed> <BepInEx/core>` 参数运行精确覆盖，只替换分组相关方法和新增分离点击闭包。
- 公开基线 4,352 个方法全部保留；只修改 7 个已有方法并新增 16 个方法。CompatibilityGate IL/reference 检查、实际 VaM Mono 9 项元数据/布局测试和 r5 watchdog 回归通过。实际头显下的显示、射线点击仍需用户确认。
- 不包含任何渲染、显存、纹理采集、眼追或个人配置修改；不提供额外第三方依赖。
