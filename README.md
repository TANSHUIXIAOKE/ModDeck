<p align="center"><img src="src/ui/mark.svg" width="64" alt="ModDeck"></p>

# ModDeck

Windows 上的游戏模组管理器。选好游戏后，可以在一个窗口里找模组、检查前置、接收下载、预览文件去向，并管理已安装的版本。

**个人兴趣项目，由 AI 辅助开发。** 当前为 1.8.0 测试版，面向 Windows x64。与游戏厂商、Steam、Nexus Mods 或模型服务商没有官方隶属关系。

**[下载 Windows x64 版](https://github.com/TANSHUIXIAOKE/ModDeck/releases/download/v1.8.0/ModDeck-1.8.0-win-x64.zip)**　·　[版本说明和校验文件](https://github.com/TANSHUIXIAOKE/ModDeck/releases/tag/v1.8.0)　·　[图文使用手册](docs/guide.md)　·　[常见问题](docs/help.md)

## 视频导览

**[在 B 站观看 1080p 完整版](https://www.bilibili.com/video/BV1982MzmE2L/)**　·　**[下载完整导览（2 分 36 秒，720p，25.3 MB）](https://raw.githubusercontent.com/TANSHUIXIAOKE/ModDeck/video-guide/docs/video/ModDeck-tour-720p.mp4)**　·　[章节时间轴与中文字幕](https://github.com/TANSHUIXIAOKE/ModDeck/tree/video-guide/docs/video)

以《龙之信条 2》为例，演示逛热门榜、粘贴 N 站链接自动切换游戏、向 AI 描述需求、检查前置和隔离试装。视频为 **2.0.1 功能预览**，使用演示库、模拟榜单与模型回复。当前公开测试版 1.8.0 的部分功能和界面与视频不同。

[![ModDeck 完整导览，点击在 B 站观看](https://raw.githubusercontent.com/TANSHUIXIAOKE/ModDeck/video-guide/docs/video/cover.png)](https://www.bilibili.com/video/BV1982MzmE2L/)

## 第一次使用

1. 下载 `ModDeck-1.8.0-win-x64.zip`。GitHub 生成的 Source code 压缩包用于自行编译。测试版未经代码签名，请先核对下方校验值。
2. 把整个 ZIP 解压到可写的文件夹，建议选空间充足的非系统盘。双击 `ModDeck.exe`。包内已带 .NET 运行环境，缺少 WebView2 时请看[启动帮助](docs/help.md#启动和解锁)。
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

在 ZIP 所在目录打开 PowerShell，运行以下命令并核对结果。若不一致，请停止运行并从发布页重新获取。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\ModDeck-1.8.0-win-x64.zip
```

本次公开测试包的 SHA-256 为 `7584568302ebd207fce61211c6f0140cb28beb1a7f66a6252bda0d9d90834d80`。

## 文档与反馈

[完整操作手册](docs/guide.md) · [常见问题和反馈模板](docs/help.md#报告问题) · [构建与测试](docs/build.md) · [第三方组件](THIRD_PARTY.md)

[Issues](https://github.com/TANSHUIXIAOKE/ModDeck/issues) 内容公开。反馈时请保留版本、操作步骤和脱敏后的报错，删去个人路径、密钥和临时下载链接。分享给朋友时请发送发布页或原始 ZIP，保留自己的配置、下载目录和存档。
