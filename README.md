# ShaTalk (`v0.1.2-alpha`)

A lightweight, native **Windows 11 WinUI 3 (.NET 10)** AI screen-sharing assistant built for instant visual troubleshooting, low background memory usage, and smooth compositor animations—without Python or heavy Electron/WebView2 shells.

> **No Visual Studio Required:** Compiles and runs directly with the lightweight **.NET 10 SDK** CLI (`dotnet build`).

---

## What's New in `v0.1.2-alpha`

- **Dual Native HLSL Liquid Glass Themes (Experimental)**:
  - **`LiquidGlass`** powered by [`luckyelysia/LiquidGlassWinUI`](https://github.com/luckyelysia/LiquidGlassWinUI) with chromatic dispersion, Fresnel rim lighting, dual-lobe glare, and safe automatic frosted fallback.
  - **`HlslGlass`** powered by [`Millennium-Science-Technology-R-D-Inst/WinUI.Composition.Hlsl`](https://github.com/Millennium-Science-Technology-R-D-Inst/WinUI.Composition.Hlsl) (`WinUI.Composition.Hlsl.LiquidGlassBrush`) with optical bezel refraction and Snell-law glass depth.
- **English Default Language (TR / EN Supported)**:
  - English (`en`) is now the out-of-the-box default UI language; switch seamlessly between **English (EN)** and **Turkish (TR)** in Settings at any time.
- **More Rounded UI Geometry**:
  - Updated window frame, header bar, floating composer, message bubbles, code blocks, sidebar cards, settings cards, and capture overlay badges with softer, more rounded corners.
- **Smoother Spring & Ease Animations**:
  - Centered-pivot `Microsoft.UI.Composition` spring curves for bottom-up/down open/close, slide-in chat history drawer, Settings transitions, and subtle entrance motion on new messages.
- **Self-Contained Windows App SDK 2.2.0**:
  - Bundled `Microsoft.WindowsAppSDK 2.2.0` runtime side-by-side (`x64`) so custom HLSL glass shaders work without requiring external Windows App Runtime pre-installation.

---

## Core Capabilities

- **Instant Screen Capture Overlay**:
  - **Freehand / Circle Draw (`Alt+S`)**: Draws with a shadowed white Gemini-style star cursor, automatically fits a clean padded bounding box around your strokes, and leaves zero pen ink behind in the saved image.
  - **Rectangle (`Alt+R`)**, **Active Window (`Alt+W`)**, and **Full Screen (`Alt+F`)** modes, plus drag-and-drop or `Ctrl+V` multi-image attachments.
- **Multi-Provider AI Support (Nov 2026 Models)**:
  - **Google AI Studio**: `Gemini 4 Hydrogen`, `Gemini 4 Neon`, `Gemini 4 Carbon`, `Gemini 3.8 Flash`, `Gemini 3.5 Flash-Lite`, `Gemini 3.1 Pro`
  - **Anthropic Claude**: `Claude Sonnet 5.5`, `Claude Opus 5.5`, `Claude Haiku 5.5`, `Claude Fable 5.2`
  - **OpenCode / OpenAI**: `GPT-6.2 Sol`, `GPT-6.2 Astra`, `GPT-6.1 Terra`, `GPT-6 Luna`, `GPT-OSS 20B (Text)`
  - **Local AI (Ollama / LM Studio)**: `Gemma 3 4B`, `Qwen3-VL 8B`, `GPT-OSS 20B`, `Qwen 2.5 Coder 7B`, `LLaVA Vision`
- **Quota & Vision Guards**: Surfacing rate-limit (`429`) banners and text-only model warnings with one-click model switching.
- **Stealth Screen-Share Toggle**: Uses `WDA_EXCLUDEFROMCAPTURE` to hide ShaTalk from Zoom, Teams, or OBS captures.
- **System Tray & Low Idle RAM**: Minimizes cleanly to the Windows System Tray, detaches heavy compositor materials/backdrops, clears off-screen UI caches, and trims working set memory.

---

## Download & Builds

- **GitHub Releases**: [ShaTalk Releases](https://github.com/shs3131/shatalk/releases)
- **Automated Visual Progress**: [`progress/2026-11-28/`](progress/2026-11-28/README.md)

## Build from Source (CLI)

```powershell
dotnet restore src/ShaTalk/ShaTalk.csproj -p:Platform=x64
dotnet build src/ShaTalk/ShaTalk.csproj -c Release -p:Platform=x64 --no-restore
.\src\ShaTalk\bin\x64\Release\net10.0-windows10.0.26100.0\ShaTalk.exe
```

## Default Global Hotkeys

| Hotkey | Action |
| :--- | :--- |
| `Alt + S` | Capture with Circle / Freehand Pen |
| `Alt + R` | Capture Rectangle Region |
| `Alt + W` | Capture Active Window |
| `Alt + F` | Capture Full Screen |
| `Alt + Space` | Toggle Bottom-Right / Spotlight Panel |
