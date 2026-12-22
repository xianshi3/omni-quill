<div align="center">

<img src="docs/brand/omniquill-appicon.png" width="88" height="88" alt="OmniQuill logo" />

# OmniQuill

**一款安静、克制的 Markdown 写作工具与简历工作台，写完之后直接导出可打印的 PDF 与 HTML。**

[English](README.md) · [简体中文](README.zh-CN.md)

[![Release](https://img.shields.io/github/v/release/xianshi3/omni-quill?style=flat-square&label=release&color=2563EB)](https://github.com/xianshi3/omni-quill/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/xianshi3/omni-quill/total?style=flat-square&label=downloads&color=0B1220)](https://github.com/xianshi3/omni-quill/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/xianshi3/omni-quill/ci.yml?branch=master&style=flat-square&label=build)](https://github.com/xianshi3/omni-quill/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/xianshi3/omni-quill?style=flat-square&label=license&color=3FB984)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-11.2-6366F1?style=flat-square)](https://avaloniaui.net/)

<p>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest">
    <img src="https://img.shields.io/badge/Download-Latest%20Release-2563EB?style=for-the-badge&logo=github&logoColor=white" alt="下载最新版本" height="42" />
  </a>
</p>

<p>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-win-x64.zip"><img src="https://img.shields.io/badge/Windows-x64-0B1220?style=flat-square" alt="下载 Windows 版" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-arm64.zip"><img src="https://img.shields.io/badge/macOS-Apple%20Silicon-0B1220?style=flat-square" alt="下载 macOS Apple Silicon 版" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-x64.zip"><img src="https://img.shields.io/badge/macOS-Intel-0B1220?style=flat-square" alt="下载 macOS Intel 版" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-linux-x64.zip"><img src="https://img.shields.io/badge/Linux-x64-0B1220?style=flat-square" alt="下载 Linux 版" /></a>
</p>

</div>

<p align="center">
  <img src="docs/demo-zh.gif" width="920" alt="OmniQuill 动态演示：Markdown 编辑器、简历工作台、外观设置与深色模式" />
</p>

---

## 概览

OmniQuill 是一款基于 Avalonia UI 与 .NET 8 构建的原生跨平台桌面应用，把两种日常写作场景放进同一个安静、专注的工作区：

- **Markdown 工作区** — 快速编辑器、实时预览、查找替换、格式工具、拖放打开文件、自动备份，以及可打印的 PDF / HTML 导出。
- **简历工作台** — 结构化简历编辑器，内置九套模板、真正的所见即所得预览、直接操作（点击文字直接修改、拖动排序、移动与缩放照片）、按实际 PDF 导出校验的一页纸优化，以及面向 AI 客户端的 MCP 服务。

界面采用克制的纸墨设计语言，提供深色、浅色与石墨三种模式、十二套强调色与统一的设置窗口。默认使用浅色模式。

## 功能特性

| | |
|---|---|
| **Markdown 编辑器** | 格式工具栏、撤销重做、查找替换、行数/词数/字符统计、50%–200% 缩放、拖放 `.md` 文件与最近文件记录。 |
| **即时预览** | 基于 Markdig AST 的 GFM 渲染，支持标题、表格、任务列表、代码块、引用、脚注与定义列表。 |
| **PDF 与 HTML 导出** | 纸张大小、字体、页边距与页内边距均可调整；内置中文换行与照片嵌入的 PDF 渲染器，以及独立的打印级 HTML 导出。 |
| **简历工作台** | 九套模板，结构化编辑基本信息、专业技能、工作经验、项目经历、教育经历、发表成果与自定义模块。 |
| **可交互实时预览** | 点击文字直接编辑，拖动文字或手柄调整顺序，拖动照片移动、拖动右下角缩放，支持缩放与平移；内容超出一页 A4 时在分页处以细虚线和页码标签提示。 |
| **一键优化** | 一页纸排版（按真实 PDF 导出校验）、版式美化、格式规范与精简内容，并可一步撤销。 |
| **主题与配色** | 深色、浅色、石墨三种模式；蔚蓝、靛蓝、紫罗兰、洋红、玫瑰、珊瑚、琥珀、翡翠、松石、青空、赤陶、香槟十二套强调色，作用于所有控件。 |
| **整合设置** | 界面语言、外观、编辑器字体与字号、导出默认值、集成（简历数据目录与 MCP 接入），以及包含作者、开源地址与协议的关于页面。 |
| **MCP 集成** | 内置 stdio MCP 服务（`OmniQuill.Mcp` 或 `OmniQuill.Desktop --mcp`），提供九个读取、写入、渲染与优化简历的工具。 |

## 界面截图

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/zh/editor-light.png" alt="浅色模式下的 Markdown 编辑器" /><br/><sub><b>Markdown 编辑器</b> — 专注写作，格式工具与实时统计触手可及。</sub></td>
    <td width="50%"><img src="docs/screenshots/zh/resume-light.png" alt="浅色模式下的简历工作台" /><br/><sub><b>简历工作台</b> — 结构化编辑、实时预览与导出操作。</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/zh/settings-appearance.png" alt="外观设置与主题配色" /><br/><sub><b>外观设置</b> — 明暗模式、十二套强调色与实时效果预览。</sub></td>
    <td width="50%"><img src="docs/screenshots/zh/resume-dark.png" alt="深色模式下的简历工作台" /><br/><sub><b>深色模式</b> — 切换模式与配色后的同一工作区。</sub></td>
  </tr>
</table>

## 下载

预编译压缩包发布在 [Releases](https://github.com/xianshi3/omni-quill/releases/latest) 页面：

| 平台 | 架构 | 安装包 |
|---|---|---|
| Windows | x64 | [OmniQuill-win-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-win-x64.zip) |
| Linux | x64 | [OmniQuill-linux-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-linux-x64.zip) |
| macOS | Apple Silicon | [OmniQuill-osx-arm64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-arm64.zip) |
| macOS | Intel | [OmniQuill-osx-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-x64.zip) |

## 从源码构建

环境要求：[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)。

```bash
git clone https://github.com/xianshi3/omni-quill.git
cd omni-quill
dotnet build OmniQuill.sln -c Release
dotnet run --project OmniQuill.Desktop -c Release
```

## Markdown 工作区

- **编辑器** — 等宽写作区域，提供加粗、斜体、标题、链接、图片、行内代码、列表与引用工具；支持缩放与选中区域格式化。
- **预览** — 与编辑器联动，使用与导出相同的 Markdig 渲染管线。
- **查找替换** — 支持区分大小写、匹配计数与上一个/下一个跳转。
- **导出** — PDF 与 HTML 使用侧栏或「设置 → 导出」中选择的纸张大小、字体与页边距。
- **文件** — 可将 `.md` 文件拖入窗口，支持最近文件列表与每 60 秒自动备份。

## 简历工作台

- **九套模板** — `classic`、`modern`、`left-right`、`timeline`、`minimalist`、`elegant`、`creative`、`editorial`、`swiss`。每套模板在预览、HTML 导出与 PDF 直接渲染中都有各自的版式（双栏侧边栏、页头色带、时间线、强调条等）。
- **样式设置** — 字体、主题色、正文/模块标题/条目标题字号、行高、模块与段落间距、页边距、联系方式图标、副标题布局与日期格式，并可一键恢复模板默认样式。
- **直接操作** — 点击预览中的文字直接编辑；拖动文字或手柄调整模块与条目顺序；拖动照片移动位置，拖动右下角缩放。
- **分页提示** — 内容超过一张 A4 纸时，预览会在每张纸的分页处绘制细虚线并显示「第 2 页」等标签。
- **一键优化** — 一页纸排版、版式美化、格式规范与精简内容。一页纸排版会收紧间距与字号、精简冗余要点，并以真实 PDF 导出校验，确保打印结果只有一张纸。
- **导出** — PDF、带模板样式的独立 HTML、Markdown 与 JSON，与 Magic Resume 兼容的 JSON 可无损往返。

### 通过 MCP 接入 AI 客户端

`OmniQuill.Mcp` 是与桌面端共享简历库的轻量级 stdio MCP 服务；桌面端也可以通过 `--mcp` 直接作为 MCP 服务运行。在 **简历工作台 → MCP 接入** 或 **设置 → 集成** 中可复制现成配置。

OpenCode（`opencode.json`）：

```json
{
  "mcp": {
    "omniquill-resume": {
      "type": "local",
      "command": [
        "C:\\path\\to\\OmniQuill.Desktop.exe",
        "--mcp",
        "--data-dir",
        "C:\\Users\\you\\AppData\\Local\\OmniQuill\\resumes"
      ],
      "enabled": true
    }
  }
}
```

Claude Desktop（`claude_desktop_config.json`）：

```json
{
  "mcpServers": {
    "omniquill-resume": {
      "command": "C:\\path\\to\\OmniQuill.Desktop.exe",
      "args": ["--mcp", "--data-dir", "C:\\Users\\you\\AppData\\Local\\OmniQuill\\resumes"]
    }
  }
}
```

| MCP 工具 | 用途 |
|---|---|
| `get_resume_schema` | 字段说明、模板、写作建议与完整示例，建议首先调用 |
| `list_resumes` | 列出简历的 id、标题、姓名、更新时间与各模块数量 |
| `get_resume` | 按 id 或精确标题读取完整简历 |
| `create_resume` | 根据结构化字段创建简历（数组自动转为要点列表） |
| `update_resume` | 按 id 或标题更新，未提供的字段保持不变，`newTitle` 用于改名 |
| `delete_resume` | 按 id 或标题删除简历 |
| `render_resume_markdown` | 将简历渲染为 Markdown 供审阅 |
| `render_resume_html` | 将简历渲染为带模板样式的独立 HTML 文档 |
| `optimize_resume` | 直接优化并保存：支持 `one_page`、`beautify`、`format`、`condense`，返回优化前后的 PDF 页数 |

桌面端运行时会监听简历目录，外部修改约两秒内自动同步。

## 设置与外观

通过工具栏齿轮按钮、**文件 → 设置...** 或 `Ctrl+,` 打开设置窗口。

| 分区 | 内容 |
|---|---|
| **通用** | 界面语言（简体中文 / English），立即生效 |
| **外观** | 浅色、深色、石墨三种模式；十二套强调色与实时效果预览 |
| **编辑器** | 编辑器字体与字号 |
| **导出** | Markdown 导出的默认纸张大小、字体与页边距 |
| **集成** | 简历数据目录与打开文件夹；MCP 配置入口 |
| **关于** | 版本、作者、开源地址与开源协议 |

所有偏好保存在 `%LOCALAPPDATA%\OmniQuill\settings.json`，下次启动自动恢复。默认外观为浅色模式搭配蔚蓝强调色。

## 快捷键

| 快捷键 | 功能 |
|---|---|
| `Ctrl+N` | 新建文件 |
| `Ctrl+O` | 打开文件 |
| `Ctrl+S` | 保存文件 |
| `Ctrl+Shift+S` | 另存为 |
| `Ctrl+Z` / `Ctrl+Y` | 撤销 / 重做 |
| `Ctrl+F` | 查找 |
| `Ctrl+H` | 替换 |
| `Ctrl+B` / `Ctrl+I` | 加粗 / 斜体 |
| `Ctrl+P` | 切换预览 |
| `Ctrl+Shift+R` | 切换 Markdown 与简历工作区 |
| `Ctrl+,` | 打开设置 |
| `Ctrl+T` | 循环切换明暗模式 |
| `Ctrl+L` | 切换界面语言 |
| `Ctrl+Shift++` | 放大 |
| `Ctrl+-` | 缩小 |
| `Ctrl+0` | 重置缩放 |

## 路线图

计划中与进行中的工作，按优先级大致排列。

- [x] Markdown 编辑器、实时预览与查找替换
- [x] 可配置页面设置的打印级 PDF 与 HTML 导出
- [x] 九套模板的简历工作台与 Magic Resume 兼容 JSON
- [x] 可交互所见即所得简历预览：行内编辑、拖动排序与照片操作
- [x] 以实际 PDF 校验的一页纸优化与一步撤销
- [x] 全新界面、整合设置、三种明暗模式与十二套强调色
- [x] 包含 `optimize_resume` 在内的九个 MCP 工具
- [ ] 简历与 Markdown 文档的 DOCX 导出（[#17](https://github.com/xianshi3/omni-quill/issues/17)）
- [ ] 自定义模板导入与用户自建简历模板（[#18](https://github.com/xianshi3/omni-quill/issues/18)）
- [ ] 面向常见岗位的简历模块预设（[#22](https://github.com/xianshi3/omni-quill/issues/22)）
- [ ] 多页 PDF 预览与页面缩略图（[#20](https://github.com/xianshi3/omni-quill/issues/20)）
- [ ] 命令面板与自定义快捷键（[#19](https://github.com/xianshi3/omni-quill/issues/19)）
- [ ] 用于 PDF 导出与切换模板的更多 MCP 工具（[#21](https://github.com/xianshi3/omni-quill/issues/21)）

欢迎在 [Discussions](https://github.com/xianshi3/omni-quill/discussions) 或 [Issues](https://github.com/xianshi3/omni-quill/issues) 中提出想法与投票。

## Good First Issues

欢迎新贡献者从范围清晰的小任务开始。带有 **`good first issue`** 标签的开放 issue 可在[这里查看](https://github.com/xianshi3/omni-quill/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22)。适合入门的任务包括：

- 为主题配色新增更多预设色板（[#13](https://github.com/xianshi3/omni-quill/issues/13)）。
- 为简历样式面板补充中英文日期示例。
- 优化 Markdown 与简历工作区的空状态文案与插图。
- 为 Markdown 工作区增加「复制 Markdown」操作（[#12](https://github.com/xianshi3/omni-quill/issues/12)）。
- 支持更多 PDF 纸张尺寸并实时显示页数（[#14](https://github.com/xianshi3/omni-quill/issues/14)）。
- 为简历 JSON 导入/导出往返补充集成测试（[#15](https://github.com/xianshi3/omni-quill/issues/15)）。
- 增加更多界面语言翻译（[#16](https://github.com/xianshi3/omni-quill/issues/16)）。

提交 Pull Request 前请阅读[参与贡献](#参与贡献)，并尽量保持改动聚焦。

## 参与贡献

```bash
git clone https://github.com/xianshi3/omni-quill.git
cd omni-quill
dotnet restore
dotnet build OmniQuill.sln
dotnet run --project OmniQuill.Desktop
```

1. Fork 仓库并从 `develop` 或 `master` 创建主题分支。
2. 保持 Pull Request 小而清晰，说明面向用户的变化。
3. 界面改动请附带截图或简短录屏。
4. 提交前运行 `dotnet build OmniQuill.sln -c Release`。

问题反馈与功能建议欢迎通过 [issue 追踪器](https://github.com/xianshi3/omni-quill/issues) 提交。

## 项目结构

```text
OmniQuill/
├── OmniQuill/                 # Avalonia 桌面界面、主题、服务与渲染器
│   ├── Assets/                # 应用图标与 Sigilgen 绘制的 Logo
│   ├── Services/              # 主题、设置、本地化、PDF 与优化服务
│   ├── ViewModels/            # 主界面与简历视图模型
│   └── Views/                 # 工作区、弹窗与控件
├── OmniQuill.Resume/          # 简历模型、存储、模板、HTML/Markdown/PDF 渲染器
├── OmniQuill.Mcp/             # stdio MCP 服务
├── OmniQuill.Desktop/         # 跨平台桌面入口
├── docs/                      # 动态演示、社交预览、品牌资源与截图
└── README.md / README.zh-CN.md
```

## 技术栈

| 层 | 技术 |
|---|---|
| 界面框架 | Avalonia UI 11.2.3 |
| 架构 | MVVM + ReactiveUI |
| Markdown 解析 | Markdig 0.39.1 |
| PDF 生成 | PdfSharpCore 1.3.67 |
| HTML 解析 | HtmlAgilityPack 1.12.1 |
| 运行时 | .NET 8.0 |
| 平台 | Windows x64、Linux x64、macOS Intel 与 Apple Silicon |

## 关于

**OmniQuill** 由 **[xianshi3](https://github.com/xianshi3)** 设计与维护，是一款基于 Avalonia UI 与 .NET 8 构建的写作与简历工作台，以 MIT License 开源。

| | |
|---|---|
| 作者 | [xianshi3](https://github.com/xianshi3) |
| 开源地址 | [github.com/xianshi3/omni-quill](https://github.com/xianshi3/omni-quill) |
| 问题反馈 | [github.com/xianshi3/omni-quill/issues](https://github.com/xianshi3/omni-quill/issues) |
| 开源协议 | [MIT License](LICENSE) |
| Logo 与品牌资源 | 使用 Sigilgen 绘制，SVG 与 PNG 源文件位于 [`docs/brand`](docs/brand) |
| 社交预览图 | [`docs/social-preview.png`](docs/social-preview.png)（1280×640），可在 GitHub 仓库 **Settings → Social preview** 中上传 |
| 致谢 | Avalonia UI · Markdig · PdfSharpCore · HtmlAgilityPack · Sigilgen |

<p align="center">
  <img src="docs/social-preview.png" width="720" alt="OmniQuill 社交预览图" />
</p>

<p align="center"><sub>由 xianshi3 用心制作。</sub></p>
