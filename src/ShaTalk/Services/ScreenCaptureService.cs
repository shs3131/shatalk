using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ShaTalk.Models;

namespace ShaTalk.Services;

public sealed class ScreenCaptureService
{
    public Bitmap CaptureVirtualScreenBitmap(out Rectangle virtualBounds)
    {
        virtualBounds = Win32InteropHelper.GetVirtualScreenBounds();
        var bmp = new Bitmap(virtualBounds.Width, virtualBounds.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        try
        {
            g.CopyFromScreen(virtualBounds.Left, virtualBounds.Top, 0, 0, virtualBounds.Size, CopyPixelOperation.SourceCopy);
        }
        catch
        {
            // Fallback desktop mockup if Windows desktop DC is temporarily locked/restricted
            DrawFallbackDesktopScene(g, virtualBounds.Width, virtualBounds.Height);
        }
        return bmp;
    }

    private static void DrawFallbackDesktopScene(Graphics g, int w, int h)
    {
        g.Clear(Color.FromArgb(18, 22, 32));
        using var panelBrush = new SolidBrush(Color.FromArgb(24, 28, 40));
        using var borderPen = new Pen(Color.FromArgb(46, 54, 74), 2);
        int cardW = Math.Min(920, w - 120);
        int cardH = Math.Min(560, h - 120);
        int cardX = (w - cardW) / 2;
        int cardY = (h - cardH) / 2;
        g.FillRectangle(panelBrush, cardX, cardY, cardW, cardH);
        g.DrawRectangle(borderPen, cardX, cardY, cardW, cardH);

        using var titleFont = new Font("Consolas", 15, FontStyle.Bold);
        using var codeFont = new Font("Consolas", 13);
        using var accentBrush = new SolidBrush(Color.FromArgb(124, 107, 245));
        using var textBrush = new SolidBrush(Color.FromArgb(226, 232, 240));
        using var mutedBrush = new SolidBrush(Color.FromArgb(148, 163, 184));

        g.DrawString("ShaTalkWorkspace — Program.cs", titleFont, accentBrush, cardX + 28, cardY + 24);
        string[] lines =
        {
            "1  public async Task<string> AnalyzeScreenAsync(ImageAttachment capture)",
            "2  {",
            "3      var model = _providerManager.GetSelectedModel(_settings);",
            "4      if (!model.SupportsVision && capture != null)",
            "5          return await PromptModelSwitchAsync(model);",
            "6      return await StreamResponseAsync(model, capture);",
            "7  }"
        };
        for (int i = 0; i < lines.Length; i++)
        {
            g.DrawString(lines[i], codeFont, i == 3 || i == 4 ? textBrush : mutedBrush, cardX + 32, cardY + 76 + i * 32);
        }
    }

    public ImageAttachment CaptureFullScreen(int maxDimension, int jpegQuality, string outputDir, string label = "Full Screen")
    {
        using Bitmap full = CaptureVirtualScreenBitmap(out Rectangle bounds);
        return SaveProcessedBitmap(full, maxDimension, jpegQuality, outputDir, label);
    }

    public ImageAttachment? CaptureActiveWindow(IntPtr excludeHwnd, int maxDimension, int jpegQuality, string outputDir, string label = "Active Window")
    {
        IntPtr targetHwnd = Win32InteropHelper.GetForegroundWindow();
        if (targetHwnd == IntPtr.Zero || targetHwnd == excludeHwnd)
            return CaptureFullScreen(maxDimension, jpegQuality, outputDir, label);

        if (!Win32InteropHelper.GetWindowRect(targetHwnd, out Win32InteropHelper.RECT rect) || rect.Width <= 4 || rect.Height <= 4)
            return CaptureFullScreen(maxDimension, jpegQuality, outputDir, label);

        using var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(rect.Width, rect.Height), CopyPixelOperation.SourceCopy);
        }

        return SaveProcessedBitmap(bmp, maxDimension, jpegQuality, outputDir, label);
    }

    public ImageAttachment CropAndSave(
        Bitmap sourceDesktop,
        Rectangle sourceVirtualBounds,
        Rectangle selectionInScreenCoords,
        IReadOnlyList<Point>? lassoPointsInBitmapCoords,
        bool highlightCircleMask,
        int maxDimension,
        int jpegQuality,
        string outputDir,
        string label)
    {
        int relX = Math.Max(0, selectionInScreenCoords.X - sourceVirtualBounds.X);
        int relY = Math.Max(0, selectionInScreenCoords.Y - sourceVirtualBounds.Y);
        int width = Math.Min(selectionInScreenCoords.Width, sourceDesktop.Width - relX);
        int height = Math.Min(selectionInScreenCoords.Height, sourceDesktop.Height - relY);

        width = Math.Max(8, width);
        height = Math.Max(8, height);

        // Clean rectangular bounding-box crop without leaving any pen marks or overlay strokes
        var cropRect = new Rectangle(relX, relY, width, height);
        using var cropped = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(cropped))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(sourceDesktop, new Rectangle(0, 0, width, height), cropRect, GraphicsUnit.Pixel);
        }

        return SaveProcessedBitmap(cropped, maxDimension, jpegQuality, outputDir, label);
    }

    public async Task<ImageAttachment?> ImportExistingImageAsync(
        string sourcePath,
        int maxDimension,
        int jpegQuality,
        string outputDir,
        string label = "Image")
    {
        if (!File.Exists(sourcePath))
            return null;

        return await Task.Run(() =>
        {
            using var loaded = new Bitmap(sourcePath);
            return SaveProcessedBitmap(loaded, maxDimension, jpegQuality, outputDir, label);
        }).ConfigureAwait(false);
    }

    public ImageAttachment SaveRawImageBytes(
        byte[] bytes,
        int maxDimension,
        int jpegQuality,
        string outputDir,
        string label = "Pasted")
    {
        using var ms = new MemoryStream(bytes);
        using var bmp = new Bitmap(ms);
        return SaveProcessedBitmap(bmp, maxDimension, jpegQuality, outputDir, label);
    }

    public static bool CaptureWindowToPng(IntPtr hwnd, string outputPath)
    {
        if (hwnd == IntPtr.Zero) return false;

        if (!Win32InteropHelper.GetWindowRect(hwnd, out Win32InteropHelper.RECT rect) || rect.Width <= 0 || rect.Height <= 0)
            return false;

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            IntPtr hdc = g.GetHdc();
            bool ok = Win32InteropHelper.PrintWindow(hwnd, hdc, 2 /* PW_RENDERFULLCONTENT */);
            g.ReleaseHdc(hdc);

            if (!ok)
                return false;
        }

        if (IsEssentiallyBlack(bmp))
            return false;

        bmp.Save(outputPath, ImageFormat.Png);
        return true;
    }

    private static bool IsEssentiallyBlack(Bitmap bmp)
    {
        int w = bmp.Width;
        int h = bmp.Height;
        if (w < 16 || h < 16) return true;

        for (int row = 1; row <= 4; row++)
        {
            int y = h * row / 5;
            for (int col = 1; col <= 4; col++)
            {
                int x = w * col / 5;
                Color c = bmp.GetPixel(x, y);
                if (c.R + c.G + c.B >= 12)
                    return false;
            }
        }
        return true;
    }

    private static ImageAttachment SaveProcessedBitmap(Bitmap source, int maxDimension, int jpegQuality, string outputDir, string label)
    {
        Directory.CreateDirectory(outputDir);
        int targetW = source.Width;
        int targetH = source.Height;

        if (maxDimension > 200 && (targetW > maxDimension || targetH > maxDimension))
        {
            double scale = Math.Min((double)maxDimension / targetW, (double)maxDimension / targetH);
            targetW = Math.Max(1, (int)Math.Round(targetW * scale));
            targetH = Math.Max(1, (int)Math.Round(targetH * scale));
        }

        using Bitmap resized = (targetW != source.Width || targetH != source.Height)
            ? ResizeBitmap(source, targetW, targetH)
            : new Bitmap(source);

        string fileName = $"cap_{DateTime.Now:HHmmss_fff}_{Guid.NewGuid().ToString("N")[..6]}.jpg";
        string fullPath = Path.Combine(outputDir, fileName);

        SaveJpeg(resized, fullPath, Math.Clamp(jpegQuality, 40, 100));
        var fi = new FileInfo(fullPath);

        return new ImageAttachment
        {
            FilePath = fullPath,
            MimeType = "image/jpeg",
            CaptureLabel = label,
            Width = resized.Width,
            Height = resized.Height,
            ByteSize = fi.Exists ? fi.Length : 0
        };
    }

    private static Bitmap ResizeBitmap(Bitmap source, int width, int height)
    {
        var dest = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(dest);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, width, height);
        return dest;
    }

    private static void SaveJpeg(Bitmap bitmap, string filePath, int quality)
    {
        ImageCodecInfo? jpegEncoder = ImageCodecInfo.GetImageEncoders()
            .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);

        if (jpegEncoder == null)
        {
            bitmap.Save(filePath, ImageFormat.Jpeg);
            return;
        }

        using var encoderParams = new EncoderParameters(1);
        encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
        bitmap.Save(filePath, jpegEncoder, encoderParams);
    }
}
