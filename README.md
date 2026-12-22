<div align="center">

<img src="docs/brand/omniquill-appicon.png" width="88" height="88" alt="OmniQuill logo" />

# OmniQuill

**A calm, refined Markdown editor and resume studio — write, polish and export print-ready PDF and HTML.**

[English](README.md) · [简体中文](README.zh-CN.md)

[![Release](https://img.shields.io/github/v/release/xianshi3/omni-quill?style=flat-square&label=release&color=2563EB)](https://github.com/xianshi3/omni-quill/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/xianshi3/omni-quill/total?style=flat-square&label=downloads&color=0B1220)](https://github.com/xianshi3/omni-quill/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/xianshi3/omni-quill/ci.yml?branch=master&style=flat-square&label=build)](https://github.com/xianshi3/omni-quill/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/xianshi3/omni-quill?style=flat-square&label=license&color=3FB984)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-11.2-6366F1?style=flat-square)](https://avaloniaui.net/)

<p>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest">
    <img src="https://img.shields.io/badge/Download-Latest%20Release-2563EB?style=for-the-badge&logo=github&logoColor=white" alt="Download latest release" height="42" />
  </a>
</p>

<p>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-win-x64.zip"><img src="https://img.shields.io/badge/Windows-x64-0B1220?style=flat-square" alt="Download for Windows" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-arm64.zip"><img src="https://img.shields.io/badge/macOS-Apple%20Silicon-0B1220?style=flat-square" alt="Download for macOS Apple Silicon" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-x64.zip"><img src="https://img.shields.io/badge/macOS-Intel-0B1220?style=flat-square" alt="Download for macOS Intel" /></a>
  <a href="https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-linux-x64.zip"><img src="https://img.shields.io/badge/Linux-x64-0B1220?style=flat-square" alt="Download for Linux" /></a>
</p>

</div>

<p align="center">
  <img src="docs/demo-en.gif" width="920" alt="OmniQuill demo: Markdown editor, resume studio, appearance settings and dark mode" />
</p>

---

## Overview

OmniQuill is a native cross-platform desktop application built with Avalonia UI and .NET 8. It brings two everyday writing workflows into one quiet, focused workspace:

- **Markdown Studio** — a fast editor with live preview, find and replace, formatting shortcuts, drag-and-drop file opening, automatic backups, and print-ready PDF / HTML export.
- **Resume Studio** — a structured resume editor with nine templates, a true WYSIWYG preview, direct manipulation (edit text inline, drag to reorder, move and resize the photo), one-click optimisation to fit one A4 page, and an MCP server so AI clients can create and refine resumes through natural language.

The interface follows a warm paper-and-ink design language with three display modes (Light, Dark, Graphite), twelve accent palettes and an integrated settings window. Light mode is the default.

## Highlights

| | |
|---|---|
| **Markdown editor** | Syntax tools, undo and redo, find and replace, line/word/character counts, zoom from 50% to 200%, drag-and-drop `.md` files and recent-file history. |
| **Instant preview** | GFM rendering from the Markdig AST: headings, tables, task lists, code blocks, quotes, footnotes and definition lists. |
| **PDF and HTML export** | Configurable page size, fonts, margins and page padding; direct CJK-aware PDF renderer with embedded photos; standalone print-ready HTML. |
| **Resume Studio** | Nine templates, structured editing for basic info, skills, experience, projects, education, publications and custom sections. |
| **Interactive WYSIWYG preview** | Click text to edit inline, drag text or handles to reorder, drag the photo to reposition, drag the corner to resize, zoom and pan, and see a thin page-break line when content crosses an A4 sheet. |
| **One-click optimisation** | Fit to one page (verified against the actual PDF exporter), refine layout, clean formatting and trim content, with one-step undo. |
| **Theme and accent palette** | Light, Dark and Graphite modes; twelve accent palettes (Azure, Indigo, Violet, Magenta, Rose, Coral, Amber, Emerald, Teal, Cyan, Terracotta, Champagne) applied across every control. |
| **Integrated settings** | Language, appearance, editor font and size, export defaults and integrations (resume data folder and MCP access), plus an About panel with author, repository and license. |
| **MCP integration** | A built-in stdio MCP server (`OmniQuill.Mcp` or `OmniQuill.Desktop --mcp`) with nine tools for reading, writing, rendering and optimising resumes. |

## Screenshots

<table>
  <tr>
    <td width="50%"><img src="docs/screenshots/en/editor-light.png" alt="Markdown editor in light mode" /><br/><sub><b>Markdown editor</b> — focused writing with formatting tools and live statistics.</sub></td>
    <td width="50%"><img src="docs/screenshots/en/resume-light.png" alt="Resume Studio in light mode" /><br/><sub><b>Resume Studio</b> — structured editor, live preview and export actions.</sub></td>
  </tr>
  <tr>
    <td width="50%"><img src="docs/screenshots/en/settings-appearance.png" alt="Appearance settings with accent palettes" /><br/><sub><b>Appearance</b> — modes, twelve accent palettes and live preview.</sub></td>
    <td width="50%"><img src="docs/screenshots/en/resume-dark.png" alt="Resume Studio in dark mode" /><br/><sub><b>Dark mode</b> — the same workspace after switching mode and palette.</sub></td>
  </tr>
</table>

## Download

Prebuilt archives are published on the [Releases](https://github.com/xianshi3/omni-quill/releases/latest) page:

| Platform | Architecture | Package |
|---|---|---|
| Windows | x64 | [OmniQuill-win-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-win-x64.zip) |
| Linux | x64 | [OmniQuill-linux-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-linux-x64.zip) |
| macOS | Apple Silicon | [OmniQuill-osx-arm64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-arm64.zip) |
| macOS | Intel | [OmniQuill-osx-x64.zip](https://github.com/xianshi3/omni-quill/releases/latest/download/OmniQuill-osx-x64.zip) |

## Build from source

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).

```bash
git clone https://github.com/xianshi3/omni-quill.git
cd omni-quill
dotnet build OmniQuill.sln -c Release
dotnet run --project OmniQuill.Desktop -c Release
```

## Markdown Studio

- **Editor** — monospaced writing surface with bold, italic, heading, link, image, inline code, list and quote tools; zoom controls; selection-aware formatting.
- **Preview** — rendered side by side with the editor and rendered from the same Markdig pipeline used for export.
- **Search** — find and replace with case sensitivity, match counter and next/previous navigation.
- **Export** — PDF and HTML use the page size, font and margin chosen in the sidebar or in Settings → Export.
- **Files** — drag a `.md` file onto the window, open from the recent list, and rely on 60-second automatic backups.

## Resume Studio

- **Nine templates** — `classic`, `modern`, `left-right`, `timeline`, `minimalist`, `elegant`, `creative`, `editorial`, `swiss`. Each template has its own layout in the preview, the HTML export and the direct PDF renderer (sidebar columns, header bands, timeline gutters, accent bars and more).
- **Style settings** — font family, theme colour, body/section/entry sizes, line height, section and paragraph spacing, page padding, contact icons, subtitle alignment and date format, with one-click reset to template defaults.
- **Direct manipulation** — click any text in the preview to edit it inline; drag text or the grip handles to reorder sections and entries; drag the photo to move it and drag its corner to resize it.
- **Page-break indicator** — when the resume grows beyond one A4 sheet, a thin dashed line and a small page label mark every page boundary in the preview.
- **One-click optimisation** — Fit to One Page, Refine Layout, Clean Formatting and Trim Content. Fit to One Page tightens spacing and font sizes, condenses redundant bullets and verifies the result with the real PDF exporter so the printed document stays on a single sheet.
- **Exports** — PDF, standalone HTML, Markdown and JSON. Exporting round-trips cleanly with Magic Resume compatible JSON.

### Connect an AI client through MCP

`OmniQuill.Mcp` is a lightweight stdio MCP server that shares the resume library with the desktop app. The desktop executable can also run as the server with `--mcp`. Open **Resume Studio → MCP** or **Settings → Integrations** to copy a ready-made configuration.

OpenCode (`opencode.json`):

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

Claude Desktop (`claude_desktop_config.json`):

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

| MCP tool | Purpose |
|---|---|
| `get_resume_schema` | Field reference, templates, writing guidance and a complete example — call first |
| `list_resumes` | List resumes with ids, titles, names, timestamps and section counts |
| `get_resume` | Read a complete resume by id or exact title |
| `create_resume` | Create a resume from structured content (arrays become bullet lists) |
| `update_resume` | Update by id or title; omitted fields are preserved; `newTitle` renames |
| `delete_resume` | Delete a resume by id or exact title |
| `render_resume_markdown` | Render a resume as Markdown for review |
| `render_resume_html` | Render a resume as a standalone template HTML document |
| `optimize_resume` | Optimise in place: `one_page`, `beautify`, `format` or `condense`; returns PDF page counts before and after |

While the desktop app is open it watches the resume folder and picks up external changes within about two seconds.

## Settings and appearance

Open settings with the gear button in the toolbar, **File → Settings...**, or `Ctrl+,`.

| Section | Contents |
|---|---|
| **General** | Interface language (English / Simplified Chinese), applied immediately |
| **Appearance** | Light, Dark and Graphite modes; twelve accent palettes with live preview |
| **Editor** | Editor font family and font size |
| **Export** | Default page size, PDF font and page margin for Markdown export |
| **Integrations** | Resume data folder with a shortcut to open it; MCP configuration |
| **About** | Version, author, open-source repository and license |

Preferences are saved to `%LOCALAPPDATA%\OmniQuill\settings.json` and restored on the next launch. The default appearance is the light theme with the Azure accent.

## Keyboard shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+N` | New file |
| `Ctrl+O` | Open file |
| `Ctrl+S` | Save file |
| `Ctrl+Shift+S` | Save as |
| `Ctrl+Z` / `Ctrl+Y` | Undo / redo |
| `Ctrl+F` | Find |
| `Ctrl+H` | Replace |
| `Ctrl+B` / `Ctrl+I` | Bold / italic |
| `Ctrl+P` | Toggle preview |
| `Ctrl+Shift+R` | Switch between Markdown and Resume workspace |
| `Ctrl+,` | Open Settings |
| `Ctrl+T` | Cycle theme mode |
| `Ctrl+L` | Switch language |
| `Ctrl+Shift++` | Zoom in |
| `Ctrl+-` | Zoom out |
| `Ctrl+0` | Reset zoom |

## Roadmap

Planned and in-progress work. Items are ordered roughly by priority.

- [x] Markdown editor with live preview and find/replace
- [x] Print-ready PDF and HTML export with configurable page setup
- [x] Resume Studio with nine templates and Magic Resume compatible JSON
- [x] Interactive WYSIWYG resume preview with inline editing, drag reorder and photo manipulation
- [x] One-click resume optimisation with PDF-verified one-page fitting and undo
- [x] Redesigned interface with settings, light/dark/graphite modes and twelve accent palettes
- [x] MCP server with nine resume tools including `optimize_resume`
- [ ] DOCX export for resumes and Markdown documents ([#17](https://github.com/xianshi3/omni-quill/issues/17))
- [ ] Custom template import and user-defined resume templates ([#18](https://github.com/xianshi3/omni-quill/issues/18))
- [ ] Resume section presets for common roles ([#22](https://github.com/xianshi3/omni-quill/issues/22))
- [ ] Multi-page PDF preview with page thumbnails ([#20](https://github.com/xianshi3/omni-quill/issues/20))
- [ ] Command palette and customisable keyboard shortcuts ([#19](https://github.com/xianshi3/omni-quill/issues/19))
- [ ] Additional MCP tools for PDF export and template switching ([#21](https://github.com/xianshi3/omni-quill/issues/21))

Ideas and votes are welcome in [Discussions](https://github.com/xianshi3/omni-quill/discussions) and [Issues](https://github.com/xianshi3/omni-quill/issues).

## Good first issues

New contributors can start with a small, well-scoped task. Open issues tagged **`good first issue`** are listed [here](https://github.com/xianshi3/omni-quill/issues?q=is%3Aissue+is%3Aopen+label%3A%22good+first+issue%22). Good candidates include:

- Add more accent colour presets to Appearance settings ([#13](https://github.com/xianshi3/omni-quill/issues/13)).
- Add Simplified Chinese and English localized date examples to the resume style panel.
- Show a live PDF page count and add more paper sizes ([#14](https://github.com/xianshi3/omni-quill/issues/14)).
- Add a "Copy Markdown" action to the Markdown workspace ([#12](https://github.com/xianshi3/omni-quill/issues/12)).
- Add more PDF page sizes and a live page-count preview.
- Add integration tests for resume JSON import/export round trip ([#15](https://github.com/xianshi3/omni-quill/issues/15)).
- Add more interface language translations ([#16](https://github.com/xianshi3/omni-quill/issues/16)).

Before opening a pull request, please read [Contributing](#contributing) and keep changes focused.

## Contributing

```bash
git clone https://github.com/xianshi3/omni-quill.git
cd omni-quill
dotnet restore
dotnet build OmniQuill.sln
dotnet run --project OmniQuill.Desktop
```

1. Fork the repository and create a topic branch from `develop` or `master`.
2. Keep pull requests small and describe the user-facing result.
3. Include screenshots or a short recording for interface changes.
4. Run `dotnet build OmniQuill.sln -c Release` before submitting.

Bug reports and feature requests are welcome through the [issue tracker](https://github.com/xianshi3/omni-quill/issues).

## Project structure

```text
OmniQuill/
├── OmniQuill/                 # Avalonia desktop UI, themes, services and renderers
│   ├── Assets/                # App icon and Sigilgen-drawn logo marks
│   ├── Services/              # Theme, settings, localisation, PDF and optimisation services
│   ├── ViewModels/            # Main and resume view models
│   └── Views/                 # Workspaces, dialogs and controls
├── OmniQuill.Resume/          # Resume models, store, templates, HTML/Markdown/PDF renderers
├── OmniQuill.Mcp/             # Stdio MCP server
├── OmniQuill.Desktop/         # Cross-platform desktop entry point
├── docs/                      # Demo GIF, social preview, brand assets and screenshots
└── README.md / README.zh-CN.md
```

## Tech stack

| Layer | Technology |
|---|---|
| UI framework | Avalonia UI 11.2.3 |
| Architecture | MVVM with ReactiveUI |
| Markdown parsing | Markdig 0.39.1 |
| PDF generation | PdfSharpCore 1.3.67 |
| HTML parsing | HtmlAgilityPack 1.12.1 |
| Runtime | .NET 8.0 |
| Platforms | Windows x64, Linux x64, macOS Intel and Apple Silicon |

## About

**OmniQuill** is designed and maintained by **[xianshi3](https://github.com/xianshi3)** — a calm, refined writing and resume studio built with Avalonia UI and .NET 8, released under the MIT License.

| | |
|---|---|
| Author | [xianshi3](https://github.com/xianshi3) |
| Repository | [github.com/xianshi3/omni-quill](https://github.com/xianshi3/omni-quill) |
| Issues | [github.com/xianshi3/omni-quill/issues](https://github.com/xianshi3/omni-quill/issues) |
| License | [MIT License](LICENSE) |
| Logo and brand assets | Drawn with Sigilgen; SVG and PNG files live in [`docs/brand`](docs/brand) |
| Social preview | [`docs/social-preview.png`](docs/social-preview.png) (1280×640) — upload it under GitHub repository **Settings → Social preview** |
| Acknowledgements | Avalonia UI · Markdig · PdfSharpCore · HtmlAgilityPack · Sigilgen |

<p align="center">
  <img src="docs/social-preview.png" width="720" alt="OmniQuill social preview" />
</p>

<p align="center"><sub>Made with care by xianshi3.</sub></p>
