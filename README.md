# ShaTalk

A lightweight, native **Windows 11 WinUI 3 (.NET 10)** AI screen-sharing assistant built for instant visual troubleshooting, low background memory usage, and clean Modern Fluent UI—without Python or heavy Electron/WebView2 shells.

> **No Visual Studio Required:** Compiles and runs directly with the lightweight **.NET 10 SDK** CLI (`dotnet build`).

---

## Key Features

- **Modern Windows 11 Fluent Design**:
  - Native `DesktopAcrylicBackdrop` and `MicaBackdrop` with Dark, Light, and System themes.
  - Clean floating composer (`Enter` to send, `Shift+Enter` for a new line), drag-and-drop or `Ctrl+V` image paste, and collapsible chat history sidebar.
- **Instant Screen Capture Overlay**:
  - **Freehand / Circle Draw (`Alt+S`)**: Draws with a shadowed white Gemini-style star cursor, fits a clean padded bounding box around your strokes, and leaves zero pen ink behind in the saved image.
  - **Rectangle (`Alt+R`)**, **Active Window (`Alt+W`)**, and **Full Screen (`Alt+F`)** modes.
- **Multi-Provider AI Support**:
  - **Google AI Studio**: `Gemini 4 Hydrogen`, `Gemini 4 Neon`, `Gemini 4 Carbon`, `Gemini 3.8 Flash`, `Gemini 3.5 Flash-Lite`, `Gemini 3.1 Pro`
  - **Anthropic Claude**: `Claude Sonnet 5.5`, `Claude Opus 5.5`, `Claude Haiku 5.5`, `Claude Fable 5.2`
  - **OpenCode / OpenAI**: `GPT-6.2 Sol`, `GPT-6.2 Astra`, `GPT-6.1 Terra`, `GPT-6 Luna`, `GPT-OSS 20B (Text)`
  - **Local AI (Ollama / LM Studio)**: `Gemma 3 4B`, `Qwen3-VL 8B`, `GPT-OSS 20B`, `Qwen 2.5 Coder 7B`, `LLaVA Vision`
- **Quota & Vision Guards**: Rate-limit (`429`) and text-only model banners with one-click model switching.
- **Stealth Screen-Share Toggle**: Uses `WDA_EXCLUDEFROMCAPTURE` to hide ShaTalk from Zoom, Teams, or OBS captures.
- **System Tray & Low Idle RAM**: Minimizes cleanly to the Windows System Tray, detaches backdrop resources, clears off-screen caches, and trims working set memory.

---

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
