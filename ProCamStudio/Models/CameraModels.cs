using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ProCamStudio.Models;

public enum HardwareControlGroup
{
    VideoProcAmp,
    CameraControl
}

public enum ColorPreset
{
    Natural,
    Vivid,
    Cinematic,
    Monochrome,
    Noir,
    WarmPortrait,
    CoolStudio
}

public enum GridMode
{
    None,
    RuleOfThirds,
    GoldenRatio,
    Crosshair,
    Diagonal
}

public enum AspectRatioGuide
{
    None,
    Ratio16x9,
    Ratio4x3,
    Ratio1x1,
    Ratio9x16,
    Ratio239x1
}

public enum FocusPeakingColor
{
    Green,
    Cyan,
    Red
}

public enum StillFormat
{
    Png,
    Bmp,
    Jpeg
}

public enum VideoContainer
{
    Mp4,
    AviMjpg
}

public class CameraFormatInfo
{
    public string FourCC { get; set; } = "DEFAULT";
    public int Width { get; set; }
    public int Height { get; set; }
    public double MaxFps { get; set; }
    public double MinFps { get; set; }
    public int BitCount { get; set; }
    public Guid SubType { get; set; }

    public string DisplayName =>
        $"{Width}×{Height}  •  {FourCC}  •  {(MaxFps > 0 ? $"{MaxFps:0.#} FPS" : "Auto FPS")}";

    public string Key => $"{FourCC}_{Width}x{Height}_{MaxFps:0}";

    public override string ToString() => DisplayName;
}

public class CameraDeviceInfo
{
    public int Index { get; set; }
    public string Name { get; set; } = "Unknown Camera";
    public string DevicePath { get; set; } = string.Empty;
    public List<CameraFormatInfo> Formats { get; set; } = new();

    public override string ToString() => Name;
}

public class HardwareControlItem : INotifyPropertyChanged
{
    private int _value;
    private bool _isAuto;

    public HardwareControlGroup Group { get; init; }
    public int PropertyId { get; init; }
    public string Name { get; init; } = string.Empty;
    public bool IsSupported { get; init; }
    public int Min { get; init; }
    public int Max { get; init; }
    public int Step { get; init; } = 1;
    public int DefaultValue { get; init; }
    public bool SupportsAuto { get; init; }
    public bool SupportsManual { get; init; }

    public Action<HardwareControlItem>? OnUserChanged { get; set; }

    public int Value
    {
        get => _value;
        set
        {
            if (_value == value) return;
            _value = Math.Clamp(value, Min, Max);
            OnPropertyChanged();
            OnUserChanged?.Invoke(this);
        }
    }

    public bool IsAuto
    {
        get => _isAuto;
        set
        {
            if (_isAuto == value) return;
            _isAuto = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsSliderEnabled));
            OnUserChanged?.Invoke(this);
        }
    }

    public bool IsSliderEnabled => IsSupported && SupportsManual && !_isAuto;

    public string RangeLabel => IsSupported ? $"{Min} .. {Max} (def {DefaultValue})" : "Not exposed by driver";

    public void SetSilent(int value, bool isAuto)
    {
        _value = IsSupported ? Math.Clamp(value, Min, Max) : value;
        _isAuto = isAuto;
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(IsAuto));
        OnPropertyChanged(nameof(IsSliderEnabled));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public class IspSettings
{
    // Geometry
    public bool MirrorHorizontal { get; set; } = true;
    public bool FlipVertical { get; set; }
    public int RotationDegrees { get; set; } // 0, 90, 180, 270
    public double DigitalZoom { get; set; } = 1.0;

    // Color & Tone
    public ColorPreset Preset { get; set; } = ColorPreset.Natural;
    public double Brightness { get; set; } // -100 to +100
    public double Contrast { get; set; } = 1.0; // 0.5 to 2.0
    public double Saturation { get; set; } = 1.0; // 0.0 to 2.5
    public double Warmth { get; set; } // -50 to +50
    public double Gamma { get; set; } = 1.0; // 0.4 to 2.5

    // Enhancement / Restoration
    public double TemporalDenoise { get; set; } // 0.0 (off) to 0.85 (strong low-light blend)
    public double SpatialDenoise { get; set; } // 0 to 10
    public double Sharpness { get; set; } // 0.0 to 2.0
    public bool ClaheEnabled { get; set; }
    public double ClaheClipLimit { get; set; } = 2.0;

    // Overlays & Viewfinder Tools
    public GridMode GridMode { get; set; } = GridMode.None;
    public AspectRatioGuide AspectGuide { get; set; } = AspectRatioGuide.None;
    public bool ShowHistogram { get; set; } = true;
    public bool FocusPeaking { get; set; }
    public FocusPeakingColor PeakingColor { get; set; } = FocusPeakingColor.Green;
    public double PeakingSensitivity { get; set; } = 40.0;
    public bool ZebraStripes { get; set; }
    public int ZebraThreshold { get; set; } = 240;
    public bool SplitBeforeAfter { get; set; }

    // Motion Detection
    public bool MotionDetectionEnabled { get; set; }
    public bool MotionAutoSnapshot { get; set; }
    public double MotionThreshold { get; set; } = 3.5; // % of pixels changed

    // Watermark
    public bool BurnTimestamp { get; set; }
    public string CustomWatermark { get; set; } = string.Empty;

    public IspSettings Clone() => (IspSettings)MemberwiseClone();
}

public class CaptureSettings
{
    public StillFormat StillFormat { get; set; } = StillFormat.Png;
    public int JpegQuality { get; set; } = 95;
    public int BurstCount { get; set; } = 5;
    public int StackFrameCount { get; set; } = 8;
    public int SelfTimerSeconds { get; set; } = 3;
    public int TimeLapseIntervalSeconds { get; set; } = 5;
    public VideoContainer VideoContainer { get; set; } = VideoContainer.Mp4;
    public double VideoTargetFps { get; set; } = 30.0;
    public string OutputDirectory { get; set; } =
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ProCamStudio");
}

public class AppSettings
{
    public string LastCameraName { get; set; } = string.Empty;
    public string LastFormatKey { get; set; } = string.Empty;
    public IspSettings Isp { get; set; } = new();
    public CaptureSettings Capture { get; set; } = new();
    public Dictionary<string, IspSettings> Presets { get; set; } = new();
}
