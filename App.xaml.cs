using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AntigravitySplash;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? captureSheetPath = null;
        bool previewMode = false;
        var passThroughArgs = new List<string>();

        for (int i = 0; i < e.Args.Length; i++)
        {
            string arg = e.Args[i];
            if (arg.Equals("--preview", StringComparison.OrdinalIgnoreCase) ||
                arg.Equals("-p", StringComparison.OrdinalIgnoreCase))
            {
                previewMode = true;
            }
            else if (arg.Equals("--capture-sheet", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
            {
                captureSheetPath = e.Args[++i];
            }
            else
            {
                passThroughArgs.Add(arg);
            }
        }

        if (!string.IsNullOrWhiteSpace(captureSheetPath))
        {
            RenderContactSheet(captureSheetPath);
            Shutdown(0);
            return;
        }

        var window = new SplashWindow(previewMode, passThroughArgs.ToArray());
        MainWindow = window;
        window.Show();
    }

    private static void RenderContactSheet(string outputPath)
    {
        const int cellW = 720;
        const int cellH = 450;
        const int cols = 3;
        const int rows = 2;

        // 6 full-story showcase panels: 1) Welcome + Antigravity intro, 2) Antigravity logo showcase, 3) 3D Pixel Black Hole + gravity streams, 4) 90-degree 3D orbit, 5) 100% spiderweb glass cracks, 6) 3D shattered glass blowout revealing chat UI
        var specs = new (double introT, double exitT, int blocks, bool showHud, double spiral)[]
        {
            (1.42, -1.00,  0, false, 0.00),
            (2.65, -1.00,  0, true,  0.00),
            (3.75, -1.00,  0, true,  0.00),
            (4.75, -1.00,  7, true,  0.45),
            (5.85,  0.14, 16, true,  1.00),
            (5.85,  0.34, 16, true,  1.00),
        };

        var dv = new DrawingVisual();
        using (DrawingContext dc = dv.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(22, 23, 27)), null, new Rect(0, 0, cellW * cols, cellH * rows));

            var win = new SplashWindow(previewMode: true, passThroughArgs: Array.Empty<string>(), headlessWidth: cellW, headlessHeight: cellH);
            var sideBrush = new SolidColorBrush(Color.FromRgb(28, 29, 34));
            var chatCardBrush = new SolidColorBrush(Color.FromRgb(36, 38, 46));
            var accentBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246));

            for (int idx = 0; idx < specs.Length; idx++)
            {
                int col = idx % cols;
                int row = idx / cols;
                double ox = col * cellW;
                double oy = row * cellH;

                // Mock Antigravity dark chat workspace behind the transparent splash window so glass gaps show realistic reveal!
                dc.DrawRectangle(sideBrush, null, new Rect(ox, oy, cellW * 0.23, cellH));
                dc.DrawRectangle(chatCardBrush, null, new Rect(ox + cellW * 0.30, oy + cellH * 0.78, cellW * 0.62, 42));
                dc.DrawRectangle(accentBrush, null, new Rect(ox + 16, oy + 54, 4, 24));
                dc.DrawRectangle(chatCardBrush, null, new Rect(ox + 26, oy + 56, cellW * 0.16, 18));
                dc.DrawRectangle(chatCardBrush, null, new Rect(ox + cellW * 0.34, oy + cellH * 0.36, cellW * 0.54, 18));
                dc.DrawRectangle(chatCardBrush, null, new Rect(ox + cellW * 0.34, oy + cellH * 0.43, cellW * 0.38, 14));

                var sp = specs[idx];
                win.ApplySnapshotState(sp.introT, sp.exitT, sp.blocks, sp.showHud, sp.spiral);

                var root = (FrameworkElement)win.Content;
                root.Measure(new Size(cellW, cellH));
                root.Arrange(new Rect(0, 0, cellW, cellH));
                root.UpdateLayout();

                var cellRtb = new RenderTargetBitmap(cellW, cellH, 96, 96, PixelFormats.Pbgra32);
                cellRtb.Render(root);

                dc.DrawImage(cellRtb, new Rect(ox, oy, cellW, cellH));
                dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(90, 148, 163, 184)), 1),
                    new Rect(ox + 0.5, oy + 0.5, cellW - 1, cellH - 1));
            }
        }

        var finalRtb = new RenderTargetBitmap(cellW * cols, cellH * rows, 96, 96, PixelFormats.Pbgra32);
        finalRtb.Render(dv);

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(finalRtb));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }
}
