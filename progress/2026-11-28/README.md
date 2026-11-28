# Gün 1 — 2026-11-28: WinUI 3 Temeli, Alpha 1 & v0.1.1-alpha (Liquid Glass + 2026 Modelleri)

Bugün **ShaTalk** uygulaması WinUI 3 (.NET 7, Visual Studio gerektirmeyen CLI yapısı) üzerinde sıfırdan kuruldu, ardından **v0.1.0-alpha.1** ve aynı gün **v0.1.1-alpha** sürümlerine yükseltildi.

## v0.1.1-alpha Yenilikleri

- **İzsiz Kalem-Kutu Kırpma (`ScreenCaptureService.cs`, `CaptureOverlayWindow.xaml.cs`)**: Kalem/daire ile çizilen bölgenin sınırları temiz kutu olarak kırpılır, görselde kalem izi bırakılmaz; hızlı `WriteableBitmap` arka plan kopyası ile yakalama katmanı anında açılır.
- **28 Kasım 2026 Güncel Modeller (`AppSettings.cs`, `SettingsService.cs`)**: Gemini 4 (Hydrogen, Neon, Carbon) & 3.x, Claude 5.5 (Sonnet, Opus, Haiku) & Fable 5.2, GPT-6.2 (Sol, Astra, Terra, Luna) & GPT-OSS 20B, Local Qwen3-VL / Gemma 3.
- **Tema Geçişi Düzeltmesi & Deneysel Liquid Glass (`LiquidGlassBackdrop.cs`, `AntigravityColors.xaml`, `SettingsView.xaml.cs`)**: Tüm UI bileşenleri ve açılır menüler (`MenuFlyout`, `ComboBox`) canlı tema senkronizasyonuna bağlandı; `DesktopAcrylicKind.Thin` + üst yansıma/specular kenarlıklı **Liquid Glass (Deneysel)** teması eklendi.
- **Ekran Paylaşımında Gizle + Artımlı Streaming + Sürükle-Bırak**: `WDA_EXCLUDEFROMCAPTURE` stealth düğmesi, takılmasız streaming, kod bloğu kopyalama başlığı ve son görselleri sohbet geçmişinde tutma eklendi.
- **Release x64 Bellek Ölçümü (`alpha-0.1.1/ram-metrics.txt`)**:
  - Pencere aktifken: `VisibleWorkingSetMB = 178.8 MB` (`VisiblePrivateMB = 105.5 MB`)
  - Tray'e gizlenip backdrop ayrıldıktan + `EmptyWorkingSet` uygulandıktan sonra: **`TrayTrimmedWorkingSetMB = 8.2 MB`**

---

## v0.1.1-alpha Ekran Görüntüleri (`alpha-0.1.1/`)

### 1. Koyu Kompakt Panel — Gemini 4 Hydrogen & Kod Bloğu Kopyalama
![Dark Compact](alpha-0.1.1/01-dark-compact.png)

### 2. Beyaz Kompakt Panel — Anlık Tema Geçişi
![Light Compact](alpha-0.1.1/02-light-compact.png)

### 3. Liquid Glass (Deneysel) Teması
![Liquid Glass Experimental](alpha-0.1.1/03-liquid-glass-experimental.png)

### 4. Spotlight Modu — Çoklu Görsel & Local GPT-OSS 20B Vision Uyarısı
![Spotlight Multi-Image](alpha-0.1.1/04-spotlight-multi-image-vision.png)

### 5. Açılır Hamburger Geçmiş Menüsü & Claude 5.5 Kota Uyarısı
![Hamburger and Quota](alpha-0.1.1/05-hamburger-history-and-quota.png)

### 6. Ayarlar — Liquid Glass, Stealth Mod, 2026 Modelleri & Otomatik Kısayol Kaydedici
![Settings Panel](alpha-0.1.1/06-settings-2026-models-and-themes.png)

### 7. Ekran Yakalama Katmanı — Beyaz Gölgeli Gemini Yıldızı
![Capture Overlay](alpha-0.1.1/07-capture-overlay-gemini-star.png)
