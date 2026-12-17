using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;
using ProCamStudio.Models;

namespace ProCamStudio.Services;

public class FrameStats
{
    public int Width { get; init; }
    public int Height { get; init; }
    public double MeasuredFps { get; init; }
    public double Sharpness { get; init; }
    public double MotionPercent { get; init; }
    public bool MotionDetected { get; init; }
    public bool IsRecording { get; init; }
    public TimeSpan RecordingDuration { get; init; }
    public long RecordedFrames { get; init; }
}

public class CameraEngine : IDisposable
{
    private readonly ImageProcessingPipeline _isp = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private VideoCapture? _capture;
    private VideoWriter? _writer;
    private readonly object _lock = new();
    private readonly object _rawFrameLock = new();

    private Mat? _latestRawFrame;
    private bool _isRecording;
    private Stopwatch _recordWatch = new();
    private long _recordedFrames;
    private DateTime _lastMotionSnapshot = DateTime.MinValue;

    public bool IsRunning => _loopTask is not null && !_loopTask.IsCompleted;
    public bool IsRecording => _isRecording;
    public int ActualWidth { get; private set; }
    public int ActualHeight { get; private set; }
    public double ActualFps { get; private set; }
    public string ActiveBackend { get; private set; } = "DirectShow";

    public IspSettings CurrentIsp { get; set; } = new();
    public CaptureSettings CurrentCapture { get; set; } = new();

    public event Action<BitmapSource, BitmapSource?, FrameStats>? FrameReady;
    public event Action<string>? StatusChanged;
    public event Action<string>? SnapshotSaved;
    public event Action<string>? RecordingStateChanged;

    public void Start(int deviceIndex, CameraFormatInfo? format)
    {
        Stop();
        _isp.ResetBuffers();

        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _loopTask = Task.Run(() => CaptureLoop(deviceIndex, format, token), token);
    }

    public void Stop()
    {
        StopRecording();
        if (_cts is not null)
        {
            _cts.Cancel();
            try
            {
                _loopTask?.Wait(1500);
            }
            catch
            {
                // Ignored on shutdown
            }
            _cts.Dispose();
            _cts = null;
        }

        lock (_lock)
        {
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
        }

        lock (_rawFrameLock)
        {
            _latestRawFrame?.Dispose();
            _latestRawFrame = null;
        }
    }

    private void CaptureLoop(int deviceIndex, CameraFormatInfo? format, CancellationToken token)
    {
        try
        {
            StatusChanged?.Invoke("Opening camera stream...");

            VideoCapture? cap = OpenWithFallback(deviceIndex, format, out string backend);
            if (cap is null || !cap.IsOpened())
            {
                StatusChanged?.Invoke("Failed to open camera. Close other apps using it (Teams, Zoom, Camera).");
                return;
            }

            ActiveBackend = backend;
            lock (_lock) { _capture = cap; }

            ActualWidth = (int)cap.Get(VideoCaptureProperties.FrameWidth);
            ActualHeight = (int)cap.Get(VideoCaptureProperties.FrameHeight);
            ActualFps = cap.Get(VideoCaptureProperties.Fps);
            if (ActualFps <= 0 || ActualFps > 240) ActualFps = 30.0;

            StatusChanged?.Invoke($"Live via {backend}: {ActualWidth}×{ActualHeight} @ {ActualFps:0.#} FPS");

            using var raw = new Mat();
            var fpsTimer = Stopwatch.StartNew();
            int fpsFrames = 0;
            int analysisCounter = 0;
            BitmapSource? cachedHistBmp = null;
            double measuredFps = ActualFps;

            while (!token.IsCancellationRequested)
            {
                bool ok;
                lock (_lock)
                {
                    if (_capture is null || !_capture.IsOpened()) break;
                    ok = _capture.Read(raw);
                }

                if (!ok || raw.Empty())
                {
                    Thread.Sleep(5);
                    continue;
                }

                lock (_rawFrameLock)
                {
                    _latestRawFrame?.Dispose();
                    _latestRawFrame = raw.Clone();
                }

                var ispCopy = CurrentIsp.Clone();

                // Update dimensions in case driver changed them
                ActualWidth = raw.Cols;
                ActualHeight = raw.Rows;

                // Processed frame for viewfinder
                using var displayFrame = _isp.ProcessFrame(raw, ispCopy, includeOverlays: true, forCapture: false);

                // Optional clean frame for recording (no viewfinder guides)
                if (_isRecording)
                {
                    using var recFrame = _isp.ProcessFrame(raw, ispCopy, includeOverlays: false, forCapture: true);
                    lock (_lock)
                    {
                        if (_writer is not null && _writer.IsOpened())
                        {
                            _writer.Write(recFrame);
                            _recordedFrames++;
                        }
                    }
                }

                // Auto-snapshot on motion detection (cooldown: 3 seconds)
                if (ispCopy.MotionDetectionEnabled && ispCopy.MotionAutoSnapshot && _isp.MotionDetected &&
                    (DateTime.UtcNow - _lastMotionSnapshot).TotalSeconds >= 3.0)
                {
                    _lastMotionSnapshot = DateTime.UtcNow;
                    using var motionFrame = _isp.ProcessFrame(raw, ispCopy, includeOverlays: false, forCapture: true);
                    string saved = SaveMatToDisk(motionFrame, "MOTION");
                    SnapshotSaved?.Invoke(saved);
                }

                // Throttle live histogram generation to every 3rd frame to keep CPU load low & FPS high
                analysisCounter++;
                BitmapSource? histBmp = cachedHistBmp;
                if (ispCopy.ShowHistogram && (analysisCounter % 3 == 1 || cachedHistBmp is null))
                {
                    using var histMat = _isp.BuildHistogramMat(displayFrame);
                    histBmp = histMat.ToBitmapSource();
                    histBmp.Freeze();
                    cachedHistBmp = histBmp;
                }
                else if (!ispCopy.ShowHistogram)
                {
                    histBmp = null;
                    cachedHistBmp = null;
                }

                var frameBmp = displayFrame.ToBitmapSource();
                frameBmp.Freeze();

                fpsFrames++;
                if (fpsTimer.ElapsedMilliseconds >= 500)
                {
                    measuredFps = fpsFrames / (fpsTimer.ElapsedMilliseconds / 1000.0);
                    fpsFrames = 0;
                    fpsTimer.Restart();
                }

                var stats = new FrameStats
                {
                    Width = displayFrame.Cols,
                    Height = displayFrame.Rows,
                    MeasuredFps = measuredFps,
                    Sharpness = _isp.LastSharpnessScore,
                    MotionPercent = _isp.LastMotionPercent,
                    MotionDetected = _isp.MotionDetected,
                    IsRecording = _isRecording,
                    RecordingDuration = _isRecording ? _recordWatch.Elapsed : TimeSpan.Zero,
                    RecordedFrames = _recordedFrames
                };

                FrameReady?.Invoke(frameBmp, histBmp, stats);
            }
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke($"Camera error: {ex.Message}");
        }
    }

    private static VideoCapture? OpenWithFallback(int deviceIndex, CameraFormatInfo? format, out string backendName)
    {
        // Prefer DirectShow first so format FourCC and UVC controls line up 1:1
        var cap = new VideoCapture(deviceIndex, VideoCaptureAPIs.DSHOW);
        backendName = "DirectShow";

        if (!cap.IsOpened())
        {
            cap.Dispose();
            cap = new VideoCapture(deviceIndex, VideoCaptureAPIs.MSMF);
            backendName = "MediaFoundation";
        }

        if (!cap.IsOpened())
        {
            cap.Dispose();
            cap = new VideoCapture(deviceIndex, VideoCaptureAPIs.ANY);
            backendName = "Default API";
        }

        if (!cap.IsOpened())
        {
            cap.Dispose();
            return null;
        }

        // Apply requested FourCC, resolution, and FPS before reading frames
        if (format is not null)
        {
            if (format.FourCC.Length == 4 && format.FourCC != "RAW")
            {
                try
                {
                    int fourCc = VideoWriter.FourCC(
                        format.FourCC[0],
                        format.FourCC[1],
                        format.FourCC[2],
                        format.FourCC[3]);
                    cap.Set(VideoCaptureProperties.FourCC, fourCc);
                }
                catch
                {
                    // Driver ignores unsupported FourCC
                }
            }

            if (format.Width > 0 && format.Height > 0)
            {
                cap.Set(VideoCaptureProperties.FrameWidth, format.Width);
                cap.Set(VideoCaptureProperties.FrameHeight, format.Height);
            }

            if (format.MaxFps > 0)
            {
                cap.Set(VideoCaptureProperties.Fps, format.MaxFps);
            }
        }

        // Reduce internal driver buffer to minimize viewfinder latency
        cap.Set(VideoCaptureProperties.BufferSize, 1);

        return cap;
    }

    public string? CaptureSnapshot(string prefix = "IMG")
    {
        Mat? rawCopy = CloneLatestRaw();
        if (rawCopy is null) return null;

        using (rawCopy)
        {
            using var processed = _isp.ProcessFrame(rawCopy, CurrentIsp.Clone(), includeOverlays: false, forCapture: true);
            string path = SaveMatToDisk(processed, prefix);
            SnapshotSaved?.Invoke(path);
            return path;
        }
    }

    public async Task<string?> CaptureBurstAsync(int count)
    {
        count = Math.Clamp(count, 2, 20);
        string dir = Path.Combine(EnsureOutputDirectory(), $"BURST_{DateTime.Now:yyyyMMdd_HHmmss}");
        Directory.CreateDirectory(dir);

        int savedCount = 0;
        for (int i = 1; i <= count; i++)
        {
            Mat? rawCopy = CloneLatestRaw();
            if (rawCopy is not null)
            {
                using (rawCopy)
                using (var processed = _isp.ProcessFrame(rawCopy, CurrentIsp.Clone(), includeOverlays: false, forCapture: true))
                {
                    string ext = GetStillExtension();
                    string file = Path.Combine(dir, $"frame_{i:D2}{ext}");
                    WriteStill(file, processed);
                    savedCount++;
                }
            }
            await Task.Delay(90);
        }

        string msg = $"{dir} ({savedCount} frames)";
        SnapshotSaved?.Invoke(msg);
        return dir;
    }

    /// <summary>
    /// Low-light multi-frame stack: averages N raw sensor frames in 32-bit float space
    /// to dramatically reduce random noise on basic laptop cameras.
    /// </summary>
    public async Task<string?> CaptureLowLightStackAsync(int frameCount)
    {
        frameCount = Math.Clamp(frameCount, 2, 24);
        StatusChanged?.Invoke($"Stacking {frameCount} raw frames for low-light noise reduction...");

        Mat? accumulator = null;
        int accumulated = 0;

        try
        {
            for (int i = 0; i < frameCount; i++)
            {
                Mat? rawCopy = CloneLatestRaw();
                if (rawCopy is not null)
                {
                    using (rawCopy)
                    {
                        using var f32 = new Mat();
                        rawCopy.ConvertTo(f32, MatType.CV_32FC3);
                        if (accumulator is null)
                        {
                            accumulator = f32.Clone();
                        }
                        else if (accumulator.Size() == f32.Size())
                        {
                            Cv2.Add(accumulator, f32, accumulator);
                        }
                        accumulated++;
                    }
                }
                await Task.Delay(55);
            }

            if (accumulator is null || accumulated == 0) return null;

            accumulator.ConvertTo(accumulator, MatType.CV_8UC3, 1.0 / accumulated);
            using var processed = _isp.ProcessFrame(accumulator, CurrentIsp.Clone(), includeOverlays: false, forCapture: true);
            string path = SaveMatToDisk(processed, $"STACK{accumulated}");
            SnapshotSaved?.Invoke(path);
            StatusChanged?.Invoke($"Low-light stack saved ({accumulated} frames averaged).");
            return path;
        }
        finally
        {
            accumulator?.Dispose();
        }
    }

    public bool StartRecording()
    {
        if (_isRecording || !IsRunning) return false;

        Mat? sample = CloneLatestRaw();
        if (sample is null) return false;

        int w, h;
        using (sample)
        using (var check = _isp.ProcessFrame(sample, CurrentIsp.Clone(), includeOverlays: false, forCapture: true))
        {
            w = check.Cols;
            h = check.Rows;
        }

        string dir = EnsureOutputDirectory();
        bool isMp4 = CurrentCapture.VideoContainer == VideoContainer.Mp4;
        string ext = isMp4 ? ".mp4" : ".avi";
        int fourCc = isMp4
            ? VideoWriter.FourCC('m', 'p', '4', 'v')
            : VideoWriter.FourCC('M', 'J', 'P', 'G');

        string filePath = Path.Combine(dir, $"VID_{DateTime.Now:yyyyMMdd_HHmmss}{ext}");
        double fps = Math.Clamp(CurrentCapture.VideoTargetFps > 0 ? CurrentCapture.VideoTargetFps : ActualFps, 10, 60);

        lock (_lock)
        {
            _writer = new VideoWriter(filePath, fourCc, fps, new OpenCvSharp.Size(w, h));
            if (!_writer.IsOpened())
            {
                _writer.Dispose();
                _writer = null;
                StatusChanged?.Invoke("Failed to initialize video encoder.");
                return false;
            }
        }

        _recordedFrames = 0;
        _recordWatch.Restart();
        _isRecording = true;
        RecordingStateChanged?.Invoke($"REC {Path.GetFileName(filePath)}");
        StatusChanged?.Invoke($"Recording video to {Path.GetFileName(filePath)}...");
        return true;
    }

    public void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        _recordWatch.Stop();

        lock (_lock)
        {
            _writer?.Release();
            _writer?.Dispose();
            _writer = null;
        }

        RecordingStateChanged?.Invoke(string.Empty);
        StatusChanged?.Invoke($"Recording saved ({_recordedFrames} frames).");
    }

    private Mat? CloneLatestRaw()
    {
        lock (_rawFrameLock)
        {
            return _latestRawFrame?.Clone();
        }
    }

    private string EnsureOutputDirectory()
    {
        string dir = string.IsNullOrWhiteSpace(CurrentCapture.OutputDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ProCamStudio")
            : CurrentCapture.OutputDirectory;
        Directory.CreateDirectory(dir);
        return dir;
    }

    private string GetStillExtension() => CurrentCapture.StillFormat switch
    {
        StillFormat.Bmp => ".bmp",
        StillFormat.Jpeg => ".jpg",
        _ => ".png"
    };

    private string SaveMatToDisk(Mat frame, string prefix)
    {
        string dir = EnsureOutputDirectory();
        string file = Path.Combine(dir, $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}{GetStillExtension()}");
        WriteStill(file, frame);
        return file;
    }

    private void WriteStill(string path, Mat frame)
    {
        if (CurrentCapture.StillFormat == StillFormat.Jpeg)
        {
            var prms = new ImageEncodingParam(ImwriteFlags.JpegQuality, Math.Clamp(CurrentCapture.JpegQuality, 50, 100));
            Cv2.ImWrite(path, frame, prms);
        }
        else if (CurrentCapture.StillFormat == StillFormat.Png)
        {
            var prms = new ImageEncodingParam(ImwriteFlags.PngCompression, 3);
            Cv2.ImWrite(path, frame, prms);
        }
        else
        {
            Cv2.ImWrite(path, frame);
        }
    }

    public void Dispose()
    {
        Stop();
        _isp.Dispose();
    }
}
