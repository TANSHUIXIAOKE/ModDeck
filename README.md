<p align="center"><img src="src/ui/mark.svg" width="64" alt="ModDeck"></p>

# ModDeck

Windows 上的游戏模组管理器。选好游戏后，可以在一个窗口里找模组、检查前置、接收下载、预览文件去向，并管理已安装的版本。

**个人兴趣项目，由 AI 辅助开发。** 当前版本为 2.0.1，面向 Windows x64。与游戏厂商、Steam、Nexus Mods 或模型服务商没有官方隶属关系。

**[下载完整版 · Windows x64（推荐，67 MB）](https://github.com/TANSHUIXIAOKE/ModDeck/releases/download/v2.0.1/ModDeck-2.0.1-win-x64-full.zip)**　·　[下载轻量版（4.6 MB）](https://github.com/TANSHUIXIAOKE/ModDeck/releases/download/v2.0.1/ModDeck-2.0.1-win-x64-net8.zip)

两个包的模组管理和 AI 功能相同，选一个即可。**完整版自带 .NET 10**，解压后直接打开 `ModDeck.exe`。仅在缺少 WebView2 时才需联网运行随包的 `可选组件\MicrosoftEdgeWebview2Setup.exe`。轻量版需要系统已安装 .NET 8 桌面运行时 x64 和 WebView2。

[版本说明和校验文件](https://github.com/TANSHUIXIAOKE/ModDeck/releases/tag/v2.0.1)　·　[从旧版升级](docs/guide.md#从旧版升级)　·　[图文使用手册](docs/guide.md)　·　[常见问题](docs/help.md)

## 视频导览

**[在 B 站观看 1080p 完整版](https://www.bilibili.com/video/BV1982MzmE2L/)**　·　[下载 720p 视频（25.3 MB）](https://raw.githubusercontent.com/TANSHUIXIAOKE/ModDeck/video-guide/docs/video/ModDeck-tour-720p.mp4)　·　[章节时间轴与中文字幕](https://github.com/TANSHUIXIAOKE/ModDeck/tree/video-guide/docs/video)

以《龙之信条 2》为例，从近 30 天热门榜、粘贴 N 站链接自动切换游戏，到向 AI 描述需求、检查前置和隔离试装。视频录制于 2.0.1 发布前，使用演示库、模拟榜单和模型回复。

[![ModDeck 完整导览，点击在 B 站观看](https://raw.githubusercontent.com/TANSHUIXIAOKE/ModDeck/video-guide/docs/video/cover.png)](https://www.bilibili.com/video/BV1982MzmE2L/)

## 2.0.1 有什么新功能

安装完成点“查看用法”，之后也能在“已安装”里随时查看启动步骤、默认按键、包内说明和作者资料。可以继续未完成的安装，补齐必需前置，按游戏保存偏好，撤回最近安装或切换已下载的关联版本。详见[使用方法](docs/guide.md#装好以后怎么用)和[任务与记录](docs/guide.md#继续安装与撤回)。

安装报错时可以点“让智能体接手”。先核对诊断，再交给模型和本机安装器配合试装。支持选择已下载的前置、整理脚本外层目录、核对附图和多版本资源包。每次最多三轮，最后由你核对清单并确认安装。[查看操作步骤与权限](docs/guide.md#让助手安装)

在“模组助手”问“我装了哪些模组？”即可[查看本机清单](docs/guide.md#模组助手)。可以按游戏查版本和启用状态，直接打开用法。需要模型分析兼容性时，先核对清单并选择是否允许当前对话参考。

![游戏库与常用操作，使用模拟游戏库](docs/library.png)

游戏库显示正在等待的网页下载和本地安装包。在下载行关联已有文件，在安装预览里展开前置关系、查看冲突文件归属。在“已安装”检查文件，按玩法保存启用组合，切换前核对差异。详见[图文手册](docs/guide.md#游戏库快捷操作)和[开发路线](docs/roadmap.md)。

## 第一次使用

1. 首次使用推荐下载 `ModDeck-2.0.1-win-x64-full.zip`。GitHub 生成的 Source code 压缩包用于自行编译。测试版未经代码签名，请先核对下方校验值。
2. 把整个 ZIP 解压到可写的空文件夹，建议选空间充足的非系统盘。双击 `ModDeck.exe`。提示缺少运行环境时请看[启动帮助](docs/help.md#启动和解锁)。
3. 在自己的 Windows 账户里设置至少 6 位的独立口令。请妥善保管，忘记后无法恢复加密配置。
4. 等待 Steam 游戏库扫描完成。缺少游戏时点“游戏库 → 添加游戏”。再到“设置 → 下载”确认下载位置和浏览器实际保存目录。
5. 想先看看效果，可以搜索模组或在创作工作台点“离线试做”。随包的 **帮助与使用说明书.html** 可以离线打开。

> **准备安装时请先退出游戏并备份存档。** “一键安装”对符合条件的简单数据包可能直接写入。只想查看文件去向时，请选“预览”。脚本、DLL 和 Wasm 可能运行代码，请先核实来源和版本。

![ModDeck 待安装列表，包含预览、助手分析与一键安装按钮](docs/queue.png)

*上图使用测试游戏库和模拟文件。*

## 我想做什么

| 需求 | 从哪里开始 |
| --- | --- |
| 手里已经有压缩包 | 在“模组中心”选对游戏，点“导入 → 待安装 → 预览”。已有下载任务时可在“更多”里关联文件。 |
| 想找一个模组并装好前置 | 在“发现模组”输入名称、编号或 Nexus Mods 详情页，点“前置与下载”，核对必需项，按提示完成网页确认。 |
| 希望一句话让助手处理 | 接入 DeepSeek 或 OpenAI，开启“按需查 N 站”，试说“帮我给龙信 2 下载安装一个显示时间的模组，不改游戏速度”。助手发起的安装会等你确认。 |
| 想自己做一个模组 | 在“创作工作台”描述效果，看候选源码、改动和测试记录。采用、导出和安装是独立步骤。 |
| 更新或移除模组 | 在“已安装”中停用、恢复或卸载。先处理使用某个前置的模组，再处理前置本身。 |

## 支持范围

- **本地安装**按游戏和文件结构判断。当前覆盖《龙之信条 2》《星露谷物语》《赛博朋克 2077》等游戏的部分类型。工坊项目由 Steam 处理。未适配或受联机保护的游戏只读。[查看逐游戏规则](docs/guide.md#主要安装规则)
- **N 站搜索**和前置查询可使用公开接口。默认展示全部分级，可切换到“仅普通”。网页首次保存由系统默认浏览器决定，ModDeck 只接收匹配当前任务的文件。登录、等待和下载资格由网站决定。[搜索和下载](docs/guide.md#搜索和分级)
- **模型可选**。本地导入、预览、安装管理和离线示例无需模型密钥。使用在线助手时，所选服务会收到对话和相关资料，并可能计费。请勿在对话、反馈或项目里写入口令和密钥。[数据与隐私](docs/guide.md#账户与隐私)
- **工作台测试**会使用模拟接口和临时目录。实际游戏中的兼容性、画面和存档行为仍需验证。[创作示例与测试范围](docs/guide.md#创作工作台)

## 核对下载

在 ZIP 所在目录打开 PowerShell，运行与你下载的版本对应的那一行。若结果与下表不一致，请停止运行并从发布页重新获取。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\ModDeck-2.0.1-win-x64-full.zip
Get-FileHash -Algorithm SHA256 -LiteralPath .\ModDeck-2.0.1-win-x64-net8.zip
```

| 校验文件 | SHA-256 |
| --- | --- |
| [完整版](https://github.com/TANSHUIXIAOKE/ModDeck/releases/download/v2.0.1/SHA256SUMS-full.txt) | `db6cc8d1eca4578a0c656c1b1bf4e0db1988460b8a26a735d51781cb9894d58d` |
| [轻量版](https://github.com/TANSHUIXIAOKE/ModDeck/releases/download/v2.0.1/SHA256SUMS.txt) | `c942e2d9554fd8dc2ca02b3b80eceb987f5344dbdc54ca0863d905584c7cae6a` |

## 文档与反馈

[完整操作手册](docs/guide.md) · [常见问题和反馈模板](docs/help.md#报告问题) · [构建与测试](docs/build.md) · [第三方组件](THIRD_PARTY.md)

[Issues](https://github.com/TANSHUIXIAOKE/ModDeck/issues) 内容公开。反馈时请保留版本、操作步骤和脱敏后的报错，删去个人路径、密钥和临时下载链接。分享给朋友时请发送发布页或原始 ZIP，保留自己的配置、下载目录和存档。
