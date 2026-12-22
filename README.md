<p align="center"><img src="docs/logo.svg" width="84" alt="SkillShelf"></p>
<h1 align="center">SkillShelf</h1>
<p align="center">在 Windows 上查找、调用和管理本地 Agent 技能。</p>
<p align="center">
  <a href="https://github.com/zhangbeilin22-sketch/SkillShelf/releases/latest/download/SkillShelf-win-x64.zip"><b>下载 Windows 版</b></a> ·
  <a href="https://github.com/zhangbeilin22-sketch/SkillShelf/releases/download/v1.0.0/SkillShelf-30s.mp4">30 秒中文演示（MP4）</a> ·
  <a href="https://github.com/zhangbeilin22-sketch/SkillShelf/releases">版本记录</a> ·
  <a href="./使用说明.md">使用说明</a>
</p>

记得有个技能能整理会议纪要，却忘了它叫什么、装在哪里？在 SkillShelf 里搜「会议纪要」，找到卡片后点击 **复制提示词**。把它粘贴到本机 Agent，补上具体任务，技能名称、目录和 `SKILL.md` 的绝对路径都已填好。

![SkillShelf 主界面，包含侧栏、用途搜索和技能卡片](docs/home.png)

> 截图和演示中的技能、路径与数量均为示例。程序只展示你电脑里已有的技能，不附带这些示例技能。

<details>
<summary>查看操作动图 · 搜索「会议纪要」并复制提示词</summary>

![输入会议纪要，找到 meeting-notes，在技能详情中点击复制提示词](docs/search-copy.webp)

[下载完整演示视频](https://github.com/zhangbeilin22-sketch/SkillShelf/releases/download/v1.0.0/SkillShelf-30s.mp4)，含中文旁白和字幕，时长 30 秒。视频使用 HyperFrames 制作。

</details>

## 开始使用

1. 下载 [SkillShelf-win-x64.zip](https://github.com/zhangbeilin22-sketch/SkillShelf/releases/latest/download/SkillShelf-win-x64.zip)，解压后双击 `SkillShelf.exe`。
2. 程序启动时自动扫描。要查看项目或非标准位置的技能，点 **添加目录**，选择技能文件夹、技能集合或项目根目录。
3. 按 **Ctrl + K** 搜索名称、用途或路径。点击卡片查看原始说明和安装位置。若有多个同名版本，先确认目录，再点 **复制提示词**。
4. 将提示词发给有权访问该目录的 Agent。安装或更新其他技能后按 **F5** 重新扫描。

运行环境为 Windows 10 / 11 x64、.NET Framework 4.8 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。无需安装 Python 或 Node.js。发布的 EXE 未做代码签名，可使用发布页的 SHA-256 校验文件核对下载内容。

## 复制后是什么样子？

```text
请使用「meeting-notes」Skill 完成我的任务。
技能目录：C:\Demo\.codex\skills\meeting-notes
请先阅读 "C:\Demo\.codex\skills\meeting-notes\SKILL.md"，按其中的说明执行。引用相对路径时，请以该技能目录为基准。
```

接着写下自己的任务，例如「把今天的讨论整理成待办清单，列出负责人和截止日期」。请先确认技能来源可信。若 Agent 运行在另一台机器上，它需要能访问相应文件。

<details>
<summary>查看技能详情和提示词预览</summary>

![技能详情和提示词示例](docs/detail.png)

</details>

## 数量是怎么算的？

| 位置 | 统计内容 |
| --- | --- |
| 已安装技能 | 个人目录、系统内置技能和插件缓存中检测到的技能目录。缓存可能包含旧版本或未启用的技能。 |
| 项目技能 | 自动发现的本地集合、项目中的技能和手动添加的目录。单独统计。 |
| 不同名称 | 同一列表按名称去重的数量。不同目录中的同名副本仍可分别使用。 |
| 扫描目录 | 每个来源的实际入口数。指向同一目录的链接在主列表合并，详情保留共享路径。 |

支持 Codex、Claude Code、Agents、Cursor、Gemini、VS Code 等常见目录。扫描范围有限，不会遍历整块硬盘。程序从 `SKILL.md` 提取名称和用途，部分常见技能配有中文简介。没有匹配到内置简介时展示文件原文。可收藏常用技能，在卡片和列表之间切换。

## 删除与恢复

**删除会移动本机文件。** 确认窗口会展示路径和影响范围。误删后立即点 **撤销**，或在应用的 **回收站** 中点 **恢复**。原位置已有内容时，程序会拒绝覆盖。

- 个人独立技能通常整目录移动。遇到共享入口会要求再次确认。仅检测到外部目录链接时，移动链接并保留外部目标。
- 插件、系统、项目和识别出的 Git 仓库只移动入口文件 `SKILL.md`。更新插件或系统时可能重新生成该入口。
- 设置、回收记录及同盘备份位于 `%LOCALAPPDATA%\SkillShelf`。跨盘备份位于相应盘根目录的 `.SkillShelf-Trash`。这是应用自己的回收站，不会自动清空。

扫描和搜索在本地进行。SkillShelf 不上传你的技能内容，也不直接执行其中的脚本。提示词会包含本机路径，对外分享前请检查。

## 从源码构建

在 64 位 Windows PowerShell 或 PowerShell 7 中进入仓库根目录，关闭正在运行的 SkillShelf，然后执行以下命令。

```powershell
.\build.ps1 -Test
```

构建脚本使用系统 .NET Framework 编译器，首次会从 NuGet 下载固定版本的 WebView2 SDK 和 YamlDotNet 并校验包摘要。测试使用 `.build` 内的临时目录。通过后在仓库根目录生成 `SkillShelf.exe`。仅构建可运行 `.\build.ps1`。

- [扫描和解析](src/Library.cs) · [回收与恢复](src/Recycle.cs) · [桌面宿主](src/Program.cs) · [界面逻辑](src/app.js)
- [自动化测试](tests/Checks.cs) · [界面检查项](tests/QA.md) · [第三方许可声明](src/THIRD-PARTY-NOTICES.txt)

如需[报告问题](https://github.com/zhangbeilin22-sketch/SkillShelf/issues)，请附上 Windows 版本、复现步骤和已隐去个人路径的截图。
