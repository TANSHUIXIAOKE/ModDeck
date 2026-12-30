# 从源码构建 ModDeck

[项目首页](../README.md) · [用户手册](guide.md) · [第三方组件](../THIRD_PARTY.md)

由 AI 辅助开发的个人项目。以下命令在 Windows x64 的 PowerShell 中执行，起点为仓库根目录。准备 .NET 8 SDK、WebView2 运行时和 Node.js 18 或更新版本。还原依赖需要能访问 NuGet。手册生成脚本需要 PowerShell 7.2 或更新版本。

## 构建和启动

```powershell
dotnet restore .\src\ModDeck.csproj
dotnet build .\src\ModDeck.csproj -c Release --no-restore
dotnet run --project .\src\ModDeck.csproj -c Release --no-build
```

直接启动使用当前 Windows 账户的配置，并会扫描实际 Steam 库。验证安装行为时请使用下方的测试入口。主程序使用 WPF 和 WebView2，内嵌 `src/ui` 下的前端资源。修改前端后需重新构建。

## 本地检查

```powershell
dotnet run --project .\tests\Checks.csproj -c Release
node .\tests\Trial.cjs
node .\tests\Quick.cjs
node .\tests\Flow.cjs
node .\tests\Inventory.cjs
node .\tests\ChatDownload.cjs
node .\tests\ChatInstall.cjs
dotnet run --project .\desktop-tests\Verify.csproj -c Release
```

- 核心检查使用临时测试目录，覆盖游戏识别、安装映射、冲突、撤回、下载接收、诊断和工作台等路径。安装智能体使用模拟的 DeepSeek 和 OpenAI 回复，覆盖错误反馈、选择前置与版本、拒绝越权方案、取消试装与撤回。
- JavaScript 用例覆盖 Lua 模拟、快速安装、对话下载与已下载包选择。已有内嵌脚本时无须运行 npm。
- 桌面测试需要可交互的 Windows 桌面。它使用虚构游戏库、本地回环服务和模拟回复，不需要真实游戏或模型密钥。默认不要设置 `MODDECK_TEST_ARCHIVE`。可设置 `MODDECK_FIXTURES=1` 生成测试界面截图到临时目录。
- 核心检查的 `--live` 选项会额外接触本机环境和线上服务，日常离线回归不需要它。测试结果不代表第三方模组在实际游戏中安全或兼容。

## 导出程序和手册

```powershell
dotnet publish .\src\ModDeck.csproj -c Release -r win-x64 --self-contained false -p:DebugType=None -p:DebugSymbols=false -p:IncludeSourceRevisionInInformationalVersion=false -o .\artifacts\win-x64
.\tools\Build-Help.ps1 -OutputPath .\artifacts\win-x64\帮助与使用说明书.html
Copy-Item -LiteralPath .\docs\quickstart.txt -Destination .\artifacts\win-x64\使用说明.txt
```

这会生成依赖 .NET 8 桌面运行时 x64 和 WebView2 的程序目录。2.0.1 的 ZIP 还附有 `THIRD_PARTY.md` 和 `licenses` 下的第三方许可。分发自建版本前请核对依赖许可、运行时、辅助文件和全新账户下的首次启动。重新打包后的校验值可能不同。

若需要重新生成 `src/ui/vm.js`，在 `tools` 目录下运行 `npm ci --ignore-scripts` 后执行 `node bundle.cjs`。脚本还会更新 Lua 虚拟机相关的许可文本。更新依赖时请复核虚拟机限制并重新运行全部测试。

## 目录

| 路径 | 内容 |
| --- | --- |
| `src/Catalog.cs`、`src/Steam.cs` | 游戏规则和本地发现 |
| `src/Installer.cs`、`src/Storage.cs` | 安装计划、文件操作和缓存 |
| `src/Loadouts.cs`、`src/BrowserRequest.cs` | 启用组合、文件检查与网页匹配恢复 |
| `src/ui/flow.js`、`src/ui/profiles.js`、`src/ui/art.js` | 任务入口、前置关系、切换预览与本地插画 |
| `src/Nexus.cs`、`src/Direct.cs`、`src/DownloadFolders.cs` | 搜索、下载和目录匹配 |
| `src/AgentChat.cs`、`src/InstallHelp.cs` | 对话工具和受限安装建议 |
| `src/InstallAgent.cs`、`src/ModInventory.cs` | 隔离试装与按对话授权的已安装清单 |
| `src/Workshop.cs`、`src/Rehearsal.cs`、`src/ui/trial-worker.js` | 创作项目与模拟测试 |
| `src/Journey.cs`、`src/Versions.cs`、`src/Usage.cs`、`src/ui/journey.js` | 任务恢复、操作记录、版本切换与使用说明 |
| `docs` | 图文手册、快速说明和帮助 |

只提交审核过的源文件。请勿把 `*.mdk`、用户数据目录、密钥、浏览器配置、下载缓存、游戏资源或真实存档放进仓库或发行包。
