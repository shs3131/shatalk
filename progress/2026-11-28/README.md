# Day 1 — 2026-11-28: ShaTalk WinUI 3 Foundation, `v0.1.1-alpha`, `v0.1.2-alpha` & `v0.1.3-alpha`

**ShaTalk** was built from the ground up as a lightweight native Windows 11 **WinUI 3** AI screen-sharing assistant using pure .NET CLI tooling (no Visual Studio required).

---

## `v0.1.3-alpha` Summary (Modern Windows 11 Fluent)

- **Removed Experimental Liquid Glass Engines & Dependencies**: Uninstalled `LiquidGlassWinUI` and `WinUI.Composition.Hlsl` packages and deleted `GlassMaterialService.cs` for a clean, lightweight WinUI 3 Fluent build.
- **Enter to Send & Shift+Enter for New Line**: Switched `TxtPromptInput` to `PreviewKeyDown` so pressing `Enter` sends immediately while `Shift+Enter` inserts a new line.
- **Cleaner Modern Fluent UI**: Streamlined themes (`Dark`, `Light`, `System`) and native Windows 11 backdrops (`Acrylic`, `Mica`, `Solid`) with balanced corner radii and uncluttered header/composer spacing.
- **Release x64 RAM Measurement (`fluent/ram-metrics.txt`)**:
  - Active window: `VisibleWorkingSetMB = 188.8 MB` (`VisiblePrivateMB = 118.1 MB`)
  - After minimizing to System Tray & `EmptyWorkingSet`: **`TrayTrimmedWorkingSetMB = 20.2 MB`**

### `v0.1.3-alpha` Screenshots (`fluent/`)

- ![Dark Fluent](fluent/01-dark-fluent.png)
- ![Light Fluent](fluent/02-light-fluent.png)
- ![Spotlight Fluent](fluent/03-spotlight-fluent.png)
- ![Settings Fluent](fluent/04-settings-fluent.png)

---

## `v0.1.2-alpha` Summary

- **Upgraded to .NET 10 + Self-Contained Windows App SDK `2.2.0`**: Eliminates external Windows App Runtime mismatches and supports both native HLSL Composition shader pipelines cleanly.
- **Replaced Legacy Glass Backdrop with Dual Native HLSL Engines**:
  - Removed legacy `LiquidGlassBackdrop.cs`.
  - Integrated [`luckyelysia/LiquidGlassWinUI`](https://github.com/luckyelysia/LiquidGlassWinUI) (`LiquidGlass` theme) with chromatic dispersion, specular glare, and automatic error/fallback guard (`LuckyGlassLastError=ok`).
  - Integrated [`Millennium-Science-Technology-R-D-Inst/WinUI.Composition.Hlsl`](https://github.com/Millennium-Science-Technology-R-D-Inst/WinUI.Composition.Hlsl) (`HlslGlass` theme) with curved optical Fresnel bezel refraction.
  - Added single-engine-per-process guard in `GlassMaterialService.cs` so switching cleanly never causes `wuceffectsi.dll` revision collisions.
- **English Default Language (`en`)**: Out-of-the-box default UI, Quick Prompts, Settings toggles (`On`/`Off`), and overlay controls in English (with Turkish selectable in Settings).
- **More Rounded UI & Improved Spring Animations**: Softer `CornerRadius` across the window, header bar, floating composer, chat bubbles, code blocks, sidebar, and Settings; centered-pivot compositor springs for bottom-up open/close, sidebar slide, Settings, and message entry.
- **Release x64 RAM Measurement (`alpha-0.1.2/ram-metrics.txt`)**:
  - Active window: `VisibleWorkingSetMB = 175.5 MB` (`VisiblePrivateMB = 103.8 MB`)
  - After minimizing to System Tray & `EmptyWorkingSet`: **`TrayTrimmedWorkingSetMB = 3.5 MB`**

### `v0.1.2-alpha` Screenshots (`alpha-0.1.2/`)

#### 1. Default English Dark Mode
![Dark English Chat](alpha-0.1.2/01-dark-english-chat.png)

#### 2. Light Mode
![Light English Chat](alpha-0.1.2/02-light-english-chat.png)

#### 3. Liquid Glass (`luckyelysia/LiquidGlassWinUI`)
![LiquidGlassWinUI](alpha-0.1.2/03-liquid-glass-winui.png)

#### 4. HLSL Liquid Glass (`WinUI.Composition.Hlsl`)
![WinUI.Composition.Hlsl Liquid Glass](alpha-0.1.2/04-hlsl-liquid-glass.png)

#### 5. Spotlight Mode — Multi-Image & Vision Guard
![Spotlight Mode](alpha-0.1.2/05-spotlight-mode.png)

#### 6. English Settings Panel
![English Settings](alpha-0.1.2/06-settings-english.png)

---

## `v0.1.1-alpha` Summary

- **Clean Pen-to-Box Crop (`ScreenCaptureService.cs`, `CaptureOverlayWindow.xaml.cs`)**: Freehand circle captures automatically fit into a clean padded rectangular bounding box without leaving pen marks inside the saved image, backed by a fast `WriteableBitmap` frozen overlay.
- **November 28, 2026 Model Lineup (`AppSettings.cs`, `SettingsService.cs`)**: Gemini 4 (Hydrogen, Neon, Carbon) & 3.x, Claude 5.5 (Sonnet, Opus, Haiku) & Fable 5.2, GPT-6.2 (Sol, Astra, Terra, Luna) & GPT-OSS 20B, Local Qwen3-VL / Gemma 3.
- **Release x64 RAM Measurement (`alpha-0.1.1/ram-metrics.txt`)**:
  - Active window: `VisibleWorkingSetMB = 178.8 MB` (`VisiblePrivateMB = 105.5 MB`)
  - After minimizing to System Tray & `EmptyWorkingSet`: **`TrayTrimmedWorkingSetMB = 8.2 MB`**
