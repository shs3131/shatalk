# ShaTalk (v0.1.1-alpha)

Hafif, modern ve **Windows 11 yerli WinUI 3 (.NET 7)** tabanlı ekran paylaşımlı yapay zeka sohbet asistanı.  
Python veya ağır Electron/WebView2 yerine doğrudan **WinUI 3 + DWM Acrylic / Mica / Liquid Glass (Deneysel)** ve `Microsoft.UI.Composition` spring animasyonlarıyla düşük RAM/CPU/GPU yükü hedefler.

> **Not:** Visual Studio kurulumu gerektirmez; yalnızca hafif **.NET SDK** CLI (`dotnet build`) ile derlenip çalışır.

---

## v0.1.1-alpha Yenilikleri

- **Temiz Kalem-Kutu Kırpma (İzsiz)**: Kalem/daire ile çizilen bölge otomatik olarak temiz bir dikdörtgen kutuya sığdırılır ve kaydedilen görselde hiçbir kalem izi bırakılmaz.
- **28 Kasım 2026 Güncel Modeller**:
  - **Google AI Studio:** `Gemini 4 Hydrogen`, `Gemini 4 Neon`, `Gemini 4 Carbon`, `Gemini 3.8 Flash`, `Gemini 3.5 Flash-Lite`, `Gemini 3.1 Pro`
  - **Anthropic Claude:** `Claude Sonnet 5.5`, `Claude Opus 5.5`, `Claude Haiku 5.5`, `Claude Fable 5.2`
  - **OpenCode / OpenAI:** `GPT-6.2 Sol`, `GPT-6.2 Astra`, `GPT-6.1 Terra`, `GPT-6 Luna`, `GPT-OSS 20B (Text)`
  - **Local AI (Ollama / LM Studio):** `Local Gemma 3 4B`, `Local Qwen3-VL 8B`, `Local GPT-OSS 20B (Text)`, `Local Qwen 2.5 Coder 7B (Text)`, `Local LLaVA Vision`
- **Tema Geçişi Düzeltmesi & Deneysel `Liquid Glass` Teması**:
  - Ayarlardan yapılan tema/efekt değişiklikleri canlı uygulanır; açılır menüler (`MenuFlyout`, `ComboBox`) ve tüm mesaj/etiket yüzeyleri anında senkronize olur; `Sistem` teması Windows 11'i canlı takip eder.
  - Yeni **Liquid Glass (Deneysel)** teması: `DesktopAcrylicKind.Thin` + üst yansıma (specular catchlight) + ince kırılımlı kenarlıklar (tray'e gizlenince DWM backdrop serbest bırakılır).
- **Ekran Paylaşımında Gizle (Stealth Mode)**: Üst bardaki göz ikonu (`WDA_EXCLUDEFROMCAPTURE`) ile Zoom/Teams/OBS paylaşımlarında pencere gizlenebilir.
- **Akıcı Artımlı Streaming, Kod Bloğu Kopyalama, Sürükle-Bırak & Çok Turlu Görsel Hafıza**:
  - Streaming sırasında tüm mesaj listesi sıfırlanmaz; kod bloklarının kendi kopyala düğmesi ve dil etiketi vardır; dosyalar doğrudan pencereye sürüklenebilir; son görseller sohbet geçmişinde korunur.
- **System Tray & Bellek Rahatlatma**:
  - Release x64 ölçümünde pencere açıkken `178.8 MB` Working Set (`105.5 MB` Private), tray'e gizlenip `EmptyWorkingSet` çalıştırıldığında **`8.2 MB` Working Set** seviyesine iner.

---

## İndirme & Test (Alpha 0.1.1)

- GitHub Releases: [v0.1.1-alpha](https://github.com/shs3131/shatalk/releases)
- Yerel paket: `releases/ShaTalk-v0.1.1-alpha-win-x64.zip`

---

## Günlük İlerleme & Ekran Görüntüleri

- **[2026-11-28 — Gün 1 & v0.1.1-alpha Ekran Görüntüleri](progress/2026-11-28/README.md)**
- **[v0.1.1-alpha RAM Ölçümleri](progress/2026-11-28/alpha-0.1.1/ram-metrics.txt)**

---

## CLI ile Derleme & Çalıştırma

```powershell
dotnet restore src/ShaTalk/ShaTalk.csproj -p:Platform=x64
dotnet build src/ShaTalk/ShaTalk.csproj -c Release -p:Platform=x64 --no-restore
.\src\ShaTalk\bin\x64\Release\net7.0-windows10.0.19041.0\ShaTalk.exe
```

---

## Varsayılan Kısayollar

| Kısayol | İşlev |
| :--- | :--- |
| `Alt + S` | Kalem/Daire ile Ekran Yakala (izsiz temiz kutu kırpma + Gemini yıldızı) |
| `Alt + R` | Dikdörtgen Seçim ile Yakala |
| `Alt + W` | Aktif Pencereyi Yakala |
| `Alt + F` | Tam Ekran Yakala |
| `Alt + Space` | Paneli Aç / Tray'e Gizle |
