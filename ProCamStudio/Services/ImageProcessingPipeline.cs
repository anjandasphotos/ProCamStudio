using OpenCvSharp;
using ProCamStudio.Models;

namespace ProCamStudio.Services;

public class ImageProcessingPipeline : IDisposable
{
    private Mat? _temporalBuffer;
    private Mat? _prevGrayForMotion;
    private readonly CLAHE _clahe;
    private double _lastGamma = -1;
    private Mat? _gammaLut;

    public double LastSharpnessScore { get; private set; }
    public double LastMotionPercent { get; private set; }
    public bool MotionDetected { get; private set; }

    public ImageProcessingPipeline()
    {
        _clahe = Cv2.CreateCLAHE(2.0, new OpenCvSharp.Size(8, 8));
    }

    public void ResetBuffers()
    {
        _temporalBuffer?.Dispose();
        _temporalBuffer = null;
        _prevGrayForMotion?.Dispose();
        _prevGrayForMotion = null;
    }

    /// <summary>
    /// Applies the full real-time ISP enhancement pipeline to a raw frame.
    /// Returns a newly allocated Mat for display/recording (caller disposes).
    /// </summary>
    public Mat ProcessFrame(Mat rawFrame, IspSettings s, bool includeOverlays, bool forCapture = false)
    {
        Mat work = rawFrame.Clone();

        // 1. Geometry (Mirror, Flip, Rotate, Digital Zoom)
        ApplyGeometry(ref work, s);

        // Save raw-geometry copy if Before/After split is active in viewfinder
        Mat? beforeCopy = null;
        if (includeOverlays && s.SplitBeforeAfter)
            beforeCopy = work.Clone();

        // 2. Low-Light Temporal Frame Averaging (huge upgrade for noisy laptop sensors)
        if (s.TemporalDenoise > 0.01 && !forCapture)
        {
            double alpha = Math.Clamp(1.0 - s.TemporalDenoise, 0.12, 1.0);
            if (_temporalBuffer is null || _temporalBuffer.Size() != work.Size() || _temporalBuffer.Type() != work.Type())
            {
                _temporalBuffer?.Dispose();
                _temporalBuffer = work.Clone();
            }
            else
            {
                Cv2.AddWeighted(work, alpha, _temporalBuffer, 1.0 - alpha, 0, _temporalBuffer);
                _temporalBuffer.CopyTo(work);
            }
        }
        else if (_temporalBuffer is not null && s.TemporalDenoise <= 0.01)
        {
            _temporalBuffer.Dispose();
            _temporalBuffer = null;
        }

        // 3. Spatial Denoise (fast bilateral approximation using Gaussian-weighted blend)
        if (s.SpatialDenoise > 0.5)
        {
            int k = ((int)Math.Round(s.SpatialDenoise) | 1);
            k = Math.Clamp(k, 3, 9);
            using var smoothed = new Mat();
            Cv2.BilateralFilter(work, smoothed, k, s.SpatialDenoise * 6.0, s.SpatialDenoise * 6.0);
            smoothed.CopyTo(work);
        }

        // 4. CLAHE Local Contrast / Shadow Recovery
        if (s.ClaheEnabled)
        {
            _clahe.ClipLimit = Math.Clamp(s.ClaheClipLimit, 0.5, 6.0);
            using var lab = new Mat();
            Cv2.CvtColor(work, lab, ColorConversionCodes.BGR2Lab);
            Mat[] channels = Cv2.Split(lab);
            try
            {
                _clahe.Apply(channels[0], channels[0]);
                Cv2.Merge(channels, lab);
                Cv2.CvtColor(lab, work, ColorConversionCodes.Lab2BGR);
            }
            finally
            {
                foreach (var ch in channels) ch.Dispose();
            }
        }

        // 5. Color Preset + Manual Tone Grading
        ApplyColorGrading(ref work, s);

        // 6. Unsharp Mask Sharpening
        if (s.Sharpness > 0.05)
        {
            using var blurred = new Mat();
            Cv2.GaussianBlur(work, blurred, new OpenCvSharp.Size(0, 0), 1.4);
            double amount = s.Sharpness * 0.85;
            Cv2.AddWeighted(work, 1.0 + amount, blurred, -amount, 0, work);
        }

        // 7. Real-time Sharpness Metric (Laplacian Variance) & Motion Detection
        if (includeOverlays)
        {
            using var gray = new Mat();
            Cv2.CvtColor(work, gray, ColorConversionCodes.BGR2GRAY);

            using var lap = new Mat();
            Cv2.Laplacian(gray, lap, MatType.CV_64F);
            Cv2.MeanStdDev(lap, out _, out Scalar stdDev);
            LastSharpnessScore = stdDev.Val0 * stdDev.Val0;

            if (s.MotionDetectionEnabled)
            {
                if (_prevGrayForMotion is not null && _prevGrayForMotion.Size() == gray.Size())
                {
                    using var diff = new Mat();
                    Cv2.Absdiff(gray, _prevGrayForMotion, diff);
                    Cv2.Threshold(diff, diff, 25, 255, ThresholdTypes.Binary);
                    double changed = Cv2.CountNonZero(diff);
                    LastMotionPercent = (changed / (gray.Rows * gray.Cols)) * 100.0;
                    MotionDetected = LastMotionPercent >= s.MotionThreshold;
                }
                _prevGrayForMotion?.Dispose();
                _prevGrayForMotion = gray.Clone();
            }
            else
            {
                LastMotionPercent = 0;
                MotionDetected = false;
                _prevGrayForMotion?.Dispose();
                _prevGrayForMotion = null;
            }
        }

        // 8. Watermark / Timestamp (baked into captures too!)
        if (forCapture && (s.BurnTimestamp || !string.IsNullOrWhiteSpace(s.CustomWatermark)))
        {
            DrawWatermark(work, s);
        }

        // 9. Viewfinder-only overlays (Focus Peaking, Zebras, Before/After split, Grids, Aspect Guides)
        if (includeOverlays)
        {
            if (s.ZebraStripes)
                DrawZebraStripes(work, s.ZebraThreshold);

            if (s.FocusPeaking)
                DrawFocusPeaking(work, s.PeakingColor, s.PeakingSensitivity);

            if (s.BurnTimestamp || !string.IsNullOrWhiteSpace(s.CustomWatermark))
                DrawWatermark(work, s);

            if (beforeCopy is not null)
            {
                ApplyBeforeAfterSplit(beforeCopy, work);
                beforeCopy.Dispose();
            }

            if (s.AspectGuide != AspectRatioGuide.None)
                DrawAspectGuide(work, s.AspectGuide);

            if (s.GridMode != GridMode.None)
                DrawGrid(work, s.GridMode);
        }

        return work;
    }

    public Mat BuildHistogramMat(Mat frame, int width = 220, int height = 96)
    {
        var canvas = new Mat(height, width, MatType.CV_8UC3, new Scalar(16, 18, 22));
        Mat[] bgr = Cv2.Split(frame);
        try
        {
            int histSize = 64;
            Rangef[] ranges = [new Rangef(0, 256)];
            Scalar[] colors =
            [
                new Scalar(255, 130, 80),  // Blue
                new Scalar(100, 235, 130), // Green
                new Scalar(90, 100, 255)   // Red
            ];

            for (int c = 0; c < 3; c++)
            {
                using var hist = new Mat();
                Cv2.CalcHist([bgr[c]], [0], null, hist, 1, [histSize], ranges);
                Cv2.Normalize(hist, hist, 0, height - 10, NormTypes.MinMax);

                for (int i = 1; i < histSize; i++)
                {
                    int x1 = (int)((i - 1) * (width / (double)histSize));
                    int y1 = height - 4 - (int)hist.Get<float>(i - 1);
                    int x2 = (int)(i * (width / (double)histSize));
                    int y2 = height - 4 - (int)hist.Get<float>(i);
                    Cv2.Line(canvas, new OpenCvSharp.Point(x1, y1), new OpenCvSharp.Point(x2, y2), colors[c], 1, LineTypes.AntiAlias);
                }
            }

            Cv2.Rectangle(canvas, new OpenCvSharp.Rect(0, 0, width - 1, height - 1), new Scalar(60, 68, 82), 1);
        }
        finally
        {
            foreach (var ch in bgr) ch.Dispose();
        }

        return canvas;
    }

    private static void ApplyGeometry(ref Mat frame, IspSettings s)
    {
        if (s.MirrorHorizontal && s.FlipVertical)
            Cv2.Flip(frame, frame, FlipMode.XY);
        else if (s.MirrorHorizontal)
            Cv2.Flip(frame, frame, FlipMode.Y);
        else if (s.FlipVertical)
            Cv2.Flip(frame, frame, FlipMode.X);

        switch (s.RotationDegrees)
        {
            case 90:
                Cv2.Rotate(frame, frame, RotateFlags.Rotate90Clockwise);
                break;
            case 180:
                Cv2.Rotate(frame, frame, RotateFlags.Rotate180);
                break;
            case 270:
                Cv2.Rotate(frame, frame, RotateFlags.Rotate90Counterclockwise);
                break;
        }

        if (s.DigitalZoom > 1.02)
        {
            double z = Math.Clamp(s.DigitalZoom, 1.0, 4.0);
            int cropW = Math.Max(32, (int)(frame.Cols / z));
            int cropH = Math.Max(32, (int)(frame.Rows / z));
            int x = (frame.Cols - cropW) / 2;
            int y = (frame.Rows - cropH) / 2;
            using var cropped = new Mat(frame, new OpenCvSharp.Rect(x, y, cropW, cropH));
            using var resized = new Mat();
            Cv2.Resize(cropped, resized, new OpenCvSharp.Size(frame.Cols, frame.Rows), 0, 0, InterpolationFlags.Cubic);
            resized.CopyTo(frame);
        }
    }

    private void ApplyColorGrading(ref Mat frame, IspSettings s)
    {
        double contrast = s.Contrast;
        double brightness = s.Brightness;
        double saturation = s.Saturation;
        double warmth = s.Warmth;
        double gamma = s.Gamma;

        switch (s.Preset)
        {
            case ColorPreset.Vivid:
                contrast *= 1.12;
                saturation *= 1.35;
                break;
            case ColorPreset.Cinematic:
                contrast *= 1.15;
                saturation *= 0.85;
                warmth += 10;
                break;
            case ColorPreset.Monochrome:
                saturation = 0.0;
                contrast *= 1.08;
                break;
            case ColorPreset.Noir:
                saturation = 0.0;
                contrast *= 1.45;
                brightness -= 12;
                break;
            case ColorPreset.WarmPortrait:
                warmth += 16;
                saturation *= 1.08;
                brightness += 6;
                break;
            case ColorPreset.CoolStudio:
                warmth -= 16;
                contrast *= 1.08;
                break;
        }

        // Brightness + Contrast
        if (Math.Abs(contrast - 1.0) > 0.01 || Math.Abs(brightness) > 0.5)
        {
            frame.ConvertTo(frame, -1, contrast, brightness);
        }

        // Gamma LUT
        if (Math.Abs(gamma - 1.0) > 0.02)
        {
            EnsureGammaLut(gamma);
            if (_gammaLut is not null)
                Cv2.LUT(frame, _gammaLut, frame);
        }

        // Saturation
        if (Math.Abs(saturation - 1.0) > 0.02)
        {
            if (saturation <= 0.01)
            {
                using var gray = new Mat();
                Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
                Cv2.CvtColor(gray, frame, ColorConversionCodes.GRAY2BGR);
            }
            else
            {
                using var hsv = new Mat();
                Cv2.CvtColor(frame, hsv, ColorConversionCodes.BGR2HSV);
                Mat[] ch = Cv2.Split(hsv);
                try
                {
                    ch[1].ConvertTo(ch[1], -1, saturation, 0);
                    Cv2.Merge(ch, hsv);
                    Cv2.CvtColor(hsv, frame, ColorConversionCodes.HSV2BGR);
                }
                finally
                {
                    foreach (var c in ch) c.Dispose();
                }
            }
        }

        // Warmth (Red/Blue channel shift)
        if (Math.Abs(warmth) > 0.5)
        {
            Mat[] ch = Cv2.Split(frame);
            try
            {
                ch[2].ConvertTo(ch[2], -1, 1.0, warmth * 0.8);  // R
                ch[0].ConvertTo(ch[0], -1, 1.0, -warmth * 0.8); // B
                Cv2.Merge(ch, frame);
            }
            finally
            {
                foreach (var c in ch) c.Dispose();
            }
        }
    }

    private void EnsureGammaLut(double gamma)
    {
        if (_gammaLut is not null && Math.Abs(_lastGamma - gamma) < 0.01) return;
        _gammaLut?.Dispose();
        _gammaLut = new Mat(1, 256, MatType.CV_8UC1);
        double inv = 1.0 / Math.Clamp(gamma, 0.3, 3.0);
        for (int i = 0; i < 256; i++)
        {
            byte val = (byte)Math.Clamp(Math.Pow(i / 255.0, inv) * 255.0, 0, 255);
            _gammaLut.Set(0, i, val);
        }
        _lastGamma = gamma;
    }

    private static void DrawFocusPeaking(Mat frame, FocusPeakingColor color, double sensitivity)
    {
        using var gray = new Mat();
        Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
        using var edges = new Mat();
        double thresh = Math.Clamp(160.0 - sensitivity * 2.0, 25.0, 180.0);
        Cv2.Canny(gray, edges, thresh, thresh * 2.2);

        Scalar bgr = color switch
        {
            FocusPeakingColor.Cyan => new Scalar(255, 255, 0),
            FocusPeakingColor.Red => new Scalar(40, 40, 255),
            _ => new Scalar(60, 255, 80)
        };

        frame.SetTo(bgr, edges);
    }

    private static void DrawZebraStripes(Mat frame, int threshold)
    {
        using var gray = new Mat();
        Cv2.CvtColor(frame, gray, ColorConversionCodes.BGR2GRAY);
        using var overMask = new Mat();
        Cv2.Threshold(gray, overMask, Math.Clamp(threshold, 180, 254), 255, ThresholdTypes.Binary);

        if (Cv2.CountNonZero(overMask) == 0) return;

        using var stripeMask = new Mat(frame.Rows, frame.Cols, MatType.CV_8UC1, Scalar.Black);
        for (int x = -frame.Rows; x < frame.Cols; x += 12)
        {
            Cv2.Line(stripeMask, new OpenCvSharp.Point(x, 0), new OpenCvSharp.Point(x + frame.Rows, frame.Rows), Scalar.White, 3);
        }

        using var combined = new Mat();
        Cv2.BitwiseAnd(overMask, stripeMask, combined);
        frame.SetTo(new Scalar(20, 20, 255), combined);
    }

    private static void ApplyBeforeAfterSplit(Mat beforeRaw, Mat afterProcessed)
    {
        int midX = afterProcessed.Cols / 2;
        if (midX <= 0) return;

        using var srcRoi = new Mat(beforeRaw, new OpenCvSharp.Rect(0, 0, midX, afterProcessed.Rows));
        using var dstRoi = new Mat(afterProcessed, new OpenCvSharp.Rect(0, 0, midX, afterProcessed.Rows));
        srcRoi.CopyTo(dstRoi);

        Cv2.Line(afterProcessed, new OpenCvSharp.Point(midX, 0), new OpenCvSharp.Point(midX, afterProcessed.Rows), new Scalar(255, 255, 255), 2);
        Cv2.PutText(afterProcessed, "RAW", new OpenCvSharp.Point(12, 28), HersheyFonts.HersheySimplex, 0.65, Scalar.Black, 3, LineTypes.AntiAlias);
        Cv2.PutText(afterProcessed, "RAW", new OpenCvSharp.Point(12, 28), HersheyFonts.HersheySimplex, 0.65, new Scalar(230, 230, 230), 1, LineTypes.AntiAlias);
        Cv2.PutText(afterProcessed, "ISP", new OpenCvSharp.Point(midX + 12, 28), HersheyFonts.HersheySimplex, 0.65, Scalar.Black, 3, LineTypes.AntiAlias);
        Cv2.PutText(afterProcessed, "ISP", new OpenCvSharp.Point(midX + 12, 28), HersheyFonts.HersheySimplex, 0.65, new Scalar(80, 230, 255), 1, LineTypes.AntiAlias);
    }

    private static void DrawGrid(Mat frame, GridMode mode)
    {
        int w = frame.Cols;
        int h = frame.Rows;
        var col = new Scalar(255, 255, 255);

        switch (mode)
        {
            case GridMode.RuleOfThirds:
                Cv2.Line(frame, new OpenCvSharp.Point(w / 3, 0), new OpenCvSharp.Point(w / 3, h), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(2 * w / 3, 0), new OpenCvSharp.Point(2 * w / 3, h), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(0, h / 3), new OpenCvSharp.Point(w, h / 3), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(0, 2 * h / 3), new OpenCvSharp.Point(w, 2 * h / 3), col, 1, LineTypes.AntiAlias);
                break;

            case GridMode.GoldenRatio:
                int x1 = (int)(w * 0.382), x2 = (int)(w * 0.618);
                int y1 = (int)(h * 0.382), y2 = (int)(h * 0.618);
                Cv2.Line(frame, new OpenCvSharp.Point(x1, 0), new OpenCvSharp.Point(x1, h), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(x2, 0), new OpenCvSharp.Point(x2, h), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(0, y1), new OpenCvSharp.Point(w, y1), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(0, y2), new OpenCvSharp.Point(w, y2), col, 1, LineTypes.AntiAlias);
                break;

            case GridMode.Crosshair:
                Cv2.Line(frame, new OpenCvSharp.Point(w / 2 - 24, h / 2), new OpenCvSharp.Point(w / 2 + 24, h / 2), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(w / 2, h / 2 - 24), new OpenCvSharp.Point(w / 2, h / 2 + 24), col, 1, LineTypes.AntiAlias);
                Cv2.Circle(frame, new OpenCvSharp.Point(w / 2, h / 2), 10, col, 1, LineTypes.AntiAlias);
                break;

            case GridMode.Diagonal:
                Cv2.Line(frame, new OpenCvSharp.Point(0, 0), new OpenCvSharp.Point(w, h), col, 1, LineTypes.AntiAlias);
                Cv2.Line(frame, new OpenCvSharp.Point(w, 0), new OpenCvSharp.Point(0, h), col, 1, LineTypes.AntiAlias);
                break;
        }
    }

    private static void DrawAspectGuide(Mat frame, AspectRatioGuide guide)
    {
        double targetRatio = guide switch
        {
            AspectRatioGuide.Ratio16x9 => 16.0 / 9.0,
            AspectRatioGuide.Ratio4x3 => 4.0 / 3.0,
            AspectRatioGuide.Ratio1x1 => 1.0,
            AspectRatioGuide.Ratio9x16 => 9.0 / 16.0,
            AspectRatioGuide.Ratio239x1 => 2.39,
            _ => 0
        };
        if (targetRatio <= 0) return;

        int w = frame.Cols;
        int h = frame.Rows;
        double currentRatio = (double)w / h;
        int boxW = w, boxH = h;

        if (currentRatio > targetRatio)
            boxW = (int)(h * targetRatio);
        else
            boxH = (int)(w / targetRatio);

        int x = (w - boxW) / 2;
        int y = (h - boxH) / 2;
        Cv2.Rectangle(frame, new OpenCvSharp.Rect(x, y, boxW, boxH), new Scalar(80, 220, 255), 2, LineTypes.AntiAlias);
    }

    private static void DrawWatermark(Mat frame, IspSettings s)
    {
        string text = s.BurnTimestamp && !string.IsNullOrWhiteSpace(s.CustomWatermark)
            ? $"{s.CustomWatermark}  |  {DateTime.Now:yyyy-MM-dd HH:mm:ss}"
            : s.BurnTimestamp
                ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                : s.CustomWatermark;

        var pos = new OpenCvSharp.Point(14, frame.Rows - 14);
        double scale = Math.Max(0.45, frame.Cols / 1280.0 * 0.65);
        Cv2.PutText(frame, text, pos, HersheyFonts.HersheySimplex, scale, Scalar.Black, 3, LineTypes.AntiAlias);
        Cv2.PutText(frame, text, pos, HersheyFonts.HersheySimplex, scale, new Scalar(240, 240, 240), 1, LineTypes.AntiAlias);
    }

    public void Dispose()
    {
        ResetBuffers();
        _clahe.Dispose();
        _gammaLut?.Dispose();
    }
}
