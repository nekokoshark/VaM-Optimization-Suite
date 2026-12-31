# 功能与依赖（v0.4）

先安装 VaM 1.22.0.13；根据需要选择 Performance、渲染运行环境及其他功能。安装器不会分发游戏本体、付费插件或个人预设。

| 功能 | 依赖 / 版本 | 安装方式 |
|---|---|---|
| 自研毛发 A9、附加光照削减/多灯融合、4× AA | VaM.Performance v0.4 production overlay | 内置；选择 Performance，默认使用自研模式。 |
| 头发 → OnePassHair | Sally.OnePassHair.4.var，Sally，CC0 | 原包内置，默认阴影采样 9；选择对应模式即可使用。 |
| 头发 → HairMagic | DreamVAM HairMagic 2，CC BY-SA 4.0 | 内置适配 SharedHost、作者原始资源、源码包和署名；不另装独立 HairMagic VAR。 |
| 圆盘、键盘和临时快捷键 | Quest3TriggerUI 4.6.356 兼容 payload、BepInEx / Harmony | 内置；最新三级头发菜单仅在安装 Performance 时提供。 |
| 人物 / 服装编辑 | 支持 ACE 的 JayJayWon.UIAssist 及 AtomStorablesCatalogue | 用户自行合法安装并启用；未支持时回退 VaM 原生服装页。 |
| 浏览器快捷操作 | JayJayWon.BrowserAssist、via5.AlternateUI（对应扩展） | 用户自行安装；缺失时不启用相应扩展。 |
| Embody | AcidBubbles.Embody | 用户按场景需要安装、启用。 |
| 播放 / 表情 | Timeline 等对应场景插件；UJVAM 仅在支持的场景中可用 | 用户按场景依赖安装。 |
| 灯光 | LightLinker | 用户自行安装支持的版本。 |
| 男性对齐 / 透明 | DiviningRod / GoingGoingGone | 用户自行合法安装；缺失时对应操作不可用。 |
| 物理插件、一键 Apply、附加形变 | 对应场景/物理插件、Morph 资源 | 用户按需求安装；详见已有兼容清单。 |
| DLSS / AI 滤镜 | 相应支持的渲染插件和运行环境 | 仅在可识别的兼容运行环境启用；其余不强制安装。 |
| 头显 VRS / OFXR | 已验证渲染依赖和支持的 VR 运行环境 | 现有安装流程负责下载或内置已固定版本。 |

完整既有第三方及可选依赖表：[UIAssist 兼容性与依赖清单](UIASSIST-COMPATIBILITY.md)。

HairMagic 改编遵循 [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/)，原作者 DreamVAM，[来源](https://hub.virtamate.com/resources/hairmagic.72147/)；对应源码及署名见 [源码包](patches/hair-production-v04/HairMagic-CC-BY-SA-Source.zip) 和 [版权说明](patches/hair-production-v04/HairMagic-CC-BY-SA-NOTICE.txt)。Sally.OnePassHair.4.var 的原始 meta.json 载明 CC0。两者互斥，关闭后恢复自研模式；HairMagic 平滑档暂不开放。紧凑 MRS 实验未发布，不启用九分区。
