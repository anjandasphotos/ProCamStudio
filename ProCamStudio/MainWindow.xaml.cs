using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using ProCamStudio.Models;
using ProCamStudio.Native;
using ProCamStudio.Services;

namespace ProCamStudio;

public partial class MainWindow : Window
{
    private readonly DirectShowCameraService _dshow = new();
    private readonly CameraEngine _engine = new();
    private AppSettings _settings = new();
    private List<CameraDeviceInfo> _devices = new();
    private List<HardwareControlItem> _allHardwareControls = new();
    private ObservableCollection<HardwareControlItem> _hardwareControls = new();

    private bool _isInitializing = true;
    private bool _isFullscreen;
    private WindowStyle _prevWindowStyle;
    private WindowState _prevWindowState;

    private DispatcherTimer? _timeLapseTimer;
    private int _timeLapseCount;

    public MainWindow()
    {
        InitializeComponent();
        HardwareControlsList.ItemsSource = _hardwareControls;
        PopulateStaticCombos();

        _engine.FrameReady += OnFrameReady;
        _engine.StatusChanged += msg => Dispatcher.BeginInvoke(() => StatusText.Text = msg);
        _engine.SnapshotSaved += path => Dispatcher.BeginInvoke(() => StatusText.Text = $"Saved: {Path.GetFileName(path)}");
        _engine.RecordingStateChanged += text => Dispatcher.BeginInvoke(() =>
        {
            RecBadge.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        });
    }

    private void PopulateStaticCombos()
    {
        PresetComboBox.ItemsSource = Enum.GetValues<ColorPreset>();
        GridComboBox.ItemsSource = Enum.GetValues<GridMode>();
        AspectComboBox.ItemsSource = Enum.GetValues<AspectRatioGuide>();
        PeakingColorComboBox.ItemsSource = Enum.GetValues<FocusPeakingColor>();
        StillFormatComboBox.ItemsSource = Enum.GetValues<StillFormat>();
        VideoFormatComboBox.ItemsSource = Enum.GetValues<VideoContainer>();
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _settings = SettingsService.Load();
        HideLockedBtn.IsChecked = _settings.HideUnsupportedControls;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
        RefreshSavedPresetsList();
        _isInitializing = false;

        LoadCameras();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        StopTimeLapse();
        _engine.Dispose();
        SettingsService.Save(_settings);
    }

    private void LoadCameras()
    {
        _engine.Stop();
        _devices = _dshow.EnumerateDevices();

        _isInitializing = true;
        CameraComboBox.ItemsSource = _devices;
        if (_devices.Count == 0)
        {
            NoCameraText.Text = "No cameras found. Connect a webcam or check Windows Privacy > Camera.";
            NoCameraText.Visibility = Visibility.Visible;
            HardwareSummaryText.Text = "0 cameras detected";
            StatusText.Text = "No camera detected.";
            _isInitializing = false;
            return;
        }

        int preferredIdx = _devices.FindIndex(d =>
            string.Equals(d.Name, _settings.LastCameraName, StringComparison.OrdinalIgnoreCase));
        CameraComboBox.SelectedIndex = preferredIdx >= 0 ? preferredIdx : 0;
        _isInitializing = false;

        SelectActiveCamera(_devices[CameraComboBox.SelectedIndex]);
    }

    private void SelectActiveCamera(CameraDeviceInfo device)
    {
        _settings.LastCameraName = device.Name;
        NoCameraText.Visibility = Visibility.Collapsed;

        // Populate formats
        _isInitializing = true;
        FormatComboBox.ItemsSource = device.Formats;
        if (device.Formats.Count > 0)
        {
            int prefFmt = device.Formats.FindIndex(f => f.Key == _settings.LastFormatKey);
            FormatComboBox.SelectedIndex = prefFmt >= 0 ? prefFmt : 0;
        }
        _isInitializing = false;

        // Query exact UVC hardware controls
        LoadHardwareControls(device.Index);

        // Start stream
        var selectedFormat = FormatComboBox.SelectedItem as CameraFormatInfo;
        _engine.CurrentIsp = _settings.Isp;
        _engine.CurrentCapture = _settings.Capture;
        _engine.Start(device.Index, selectedFormat);
    }

    private void LoadHardwareControls(int deviceIndex)
    {
        _allHardwareControls = _dshow.QueryHardwareControls(deviceIndex, item =>
        {
            bool ok = _dshow.ApplyHardwareControl(deviceIndex, item);
            if (!ok)
            {
                Dispatcher.BeginInvoke(() => StatusText.Text = $"Driver rejected {item.Name} update.");
            }
        });

        RefreshHardwareControlsView();
    }

    private void RefreshHardwareControlsView()
    {
        _hardwareControls.Clear();
        bool hideLocked = HideLockedBtn?.IsChecked == true;
        int supportedCount = 0;
        foreach (var item in _allHardwareControls)
        {
            if (item.IsSupported) supportedCount++;
            if (!hideLocked || item.IsSupported)
                _hardwareControls.Add(item);
        }
        HardwareSummaryText.Text = $"{supportedCount} of {_allHardwareControls.Count} UVC controls unlocked";
    }

    private void OnFrameReady(System.Windows.Media.Imaging.BitmapSource frame, System.Windows.Media.Imaging.BitmapSource? hist, FrameStats stats)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
        {
            PreviewImage.Source = frame;
            SpecBadgeText.Text = $"{stats.Width}×{stats.Height}  •  {stats.MeasuredFps:0.0} FPS";
            SharpnessBadgeText.Text = $"Sharp: {stats.Sharpness:0.0}";

            if (_settings.Isp.ShowHistogram && hist is not null)
            {
                HistogramBorder.Visibility = Visibility.Visible;
                HistogramImage.Source = hist;
            }
            else
            {
                HistogramBorder.Visibility = Visibility.Collapsed;
            }

            if (_settings.Isp.MotionDetectionEnabled && stats.MotionDetected)
            {
                MotionBadge.Visibility = Visibility.Visible;
                MotionBadgeText.Text = $"MOTION {stats.MotionPercent:0.0}%";
            }
            else
            {
                MotionBadge.Visibility = Visibility.Collapsed;
            }

            if (stats.IsRecording)
            {
                RecBadge.Visibility = Visibility.Visible;
                RecBadgeText.Text = $"● REC {stats.RecordingDuration:mm\\:ss} ({stats.RecordedFrames}f)";
            }
        });
    }

    private void ApplySettingsToUi(IspSettings isp, CaptureSettings cap)
    {
        bool prev = _isInitializing;
        _isInitializing = true;

        PresetComboBox.SelectedItem = isp.Preset;
        TemporalDenoiseSlider.Value = isp.TemporalDenoise;
        SpatialDenoiseSlider.Value = isp.SpatialDenoise;
        SharpnessSlider.Value = isp.Sharpness;
        ClaheCheck.IsChecked = isp.ClaheEnabled;
        ClaheSlider.Value = isp.ClaheClipLimit;

        BrightnessSlider.Value = isp.Brightness;
        ContrastSlider.Value = isp.Contrast;
        SaturationSlider.Value = isp.Saturation;
        WarmthSlider.Value = isp.Warmth;
        GammaSlider.Value = isp.Gamma;
        ZoomSlider.Value = isp.DigitalZoom;
        MirrorCheck.IsChecked = isp.MirrorHorizontal;
        FlipVCheck.IsChecked = isp.FlipVertical;
        RotationComboBox.SelectedIndex = (isp.RotationDegrees / 90) % 4;

        GridComboBox.SelectedItem = isp.GridMode;
        AspectComboBox.SelectedItem = isp.AspectGuide;
        HistogramCheck.IsChecked = isp.ShowHistogram;
        FocusPeakingCheck.IsChecked = isp.FocusPeaking;
        PeakingColorComboBox.SelectedItem = isp.PeakingColor;
        PeakingSensitivitySlider.Value = isp.PeakingSensitivity;
        ZebraCheck.IsChecked = isp.ZebraStripes;
        ZebraSlider.Value = isp.ZebraThreshold;
        SplitToggleBtn.IsChecked = isp.SplitBeforeAfter;
        MotionCheck.IsChecked = isp.MotionDetectionEnabled;
        MotionAutoSnapCheck.IsChecked = isp.MotionAutoSnapshot;
        MotionThreshSlider.Value = isp.MotionThreshold;
        TimestampCheck.IsChecked = isp.BurnTimestamp;
        WatermarkTextBox.Text = isp.CustomWatermark;

        StillFormatComboBox.SelectedItem = cap.StillFormat;
        JpegQualitySlider.Value = cap.JpegQuality;
        TimerSlider.Value = cap.SelfTimerSeconds;
        BurstSlider.Value = cap.BurstCount;
        StackSlider.Value = cap.StackFrameCount;
        LapseSlider.Value = cap.TimeLapseIntervalSeconds;
        VideoFormatComboBox.SelectedItem = cap.VideoContainer;
        VideoFpsSlider.Value = cap.VideoTargetFps;
        OutputDirTextBox.Text = cap.OutputDirectory;

        UpdateValueLabels();
        _isInitializing = prev;
    }

    private void SyncUiToSettings()
    {
        if (_isInitializing) return;

        var isp = _settings.Isp;
        if (PresetComboBox.SelectedItem is ColorPreset preset) isp.Preset = preset;
        isp.TemporalDenoise = TemporalDenoiseSlider.Value;
        isp.SpatialDenoise = SpatialDenoiseSlider.Value;
        isp.Sharpness = SharpnessSlider.Value;
        isp.ClaheEnabled = ClaheCheck.IsChecked == true;
        isp.ClaheClipLimit = ClaheSlider.Value;

        isp.Brightness = BrightnessSlider.Value;
        isp.Contrast = ContrastSlider.Value;
        isp.Saturation = SaturationSlider.Value;
        isp.Warmth = WarmthSlider.Value;
        isp.Gamma = GammaSlider.Value;
        isp.DigitalZoom = ZoomSlider.Value;
        isp.MirrorHorizontal = MirrorCheck.IsChecked == true;
        isp.FlipVertical = FlipVCheck.IsChecked == true;
        isp.RotationDegrees = Math.Max(0, RotationComboBox.SelectedIndex) * 90;

        if (GridComboBox.SelectedItem is GridMode gm) isp.GridMode = gm;
        if (AspectComboBox.SelectedItem is AspectRatioGuide ag) isp.AspectGuide = ag;
        isp.ShowHistogram = HistogramCheck.IsChecked == true;
        isp.FocusPeaking = FocusPeakingCheck.IsChecked == true;
        if (PeakingColorComboBox.SelectedItem is FocusPeakingColor pc) isp.PeakingColor = pc;
        isp.PeakingSensitivity = PeakingSensitivitySlider.Value;
        isp.ZebraStripes = ZebraCheck.IsChecked == true;
        isp.ZebraThreshold = (int)Math.Round(ZebraSlider.Value);
        isp.SplitBeforeAfter = SplitToggleBtn.IsChecked == true;
        isp.MotionDetectionEnabled = MotionCheck.IsChecked == true;
        isp.MotionAutoSnapshot = MotionAutoSnapCheck.IsChecked == true;
        isp.MotionThreshold = MotionThreshSlider.Value;
        isp.BurnTimestamp = TimestampCheck.IsChecked == true;
        isp.CustomWatermark = WatermarkTextBox.Text;

        var cap = _settings.Capture;
        if (StillFormatComboBox.SelectedItem is StillFormat sf) cap.StillFormat = sf;
        cap.JpegQuality = (int)Math.Round(JpegQualitySlider.Value);
        cap.SelfTimerSeconds = (int)Math.Round(TimerSlider.Value);
        cap.BurstCount = (int)Math.Round(BurstSlider.Value);
        cap.StackFrameCount = (int)Math.Round(StackSlider.Value);
        cap.TimeLapseIntervalSeconds = (int)Math.Round(LapseSlider.Value);
        if (VideoFormatComboBox.SelectedItem is VideoContainer vc) cap.VideoContainer = vc;
        cap.VideoTargetFps = VideoFpsSlider.Value;

        _engine.CurrentIsp = isp;
        _engine.CurrentCapture = cap;
        UpdateValueLabels();
    }

    private void UpdateValueLabels()
    {
        if (ValTemporal is null) return;
        ValTemporal.Text = $"{TemporalDenoiseSlider.Value:0.00}";
        ValSpatial.Text = $"{SpatialDenoiseSlider.Value:0}";
        ValSharpness.Text = $"{SharpnessSlider.Value:0.0}";
        ValClahe.Text = $"{ClaheSlider.Value:0.0}";
        ValBrightness.Text = $"{BrightnessSlider.Value:+0;-0;0}";
        ValContrast.Text = $"{ContrastSlider.Value:0.00}";
        ValSaturation.Text = $"{SaturationSlider.Value:0.00}";
        ValWarmth.Text = $"{WarmthSlider.Value:+0;-0;0}";
        ValGamma.Text = $"{GammaSlider.Value:0.00}";
        ValZoom.Text = $"{ZoomSlider.Value:0.0}x";
        ValPeaking.Text = $"{PeakingSensitivitySlider.Value:0}";
        ValZebra.Text = $"{ZebraSlider.Value:0}";
        ValMotionThresh.Text = $"{MotionThreshSlider.Value:0.0}%";
        ValJpegQ.Text = $"{JpegQualitySlider.Value:0}%";
        ValTimer.Text = $"{TimerSlider.Value:0}s";
        ValBurst.Text = $"{BurstSlider.Value:0}";
        ValStack.Text = $"{StackSlider.Value:0}";
        ValLapse.Text = $"{LapseSlider.Value:0}s";
        ValVideoFps.Text = $"{VideoFpsSlider.Value:0} FPS";
    }

    #region Event Handlers

    private void CameraComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (CameraComboBox.SelectedItem is CameraDeviceInfo device)
            SelectActiveCamera(device);
    }

    private void FormatComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (CameraComboBox.SelectedItem is CameraDeviceInfo device && FormatComboBox.SelectedItem is CameraFormatInfo fmt)
        {
            _settings.LastFormatKey = fmt.Key;
            _engine.Start(device.Index, fmt);
        }
    }

    private void RefreshCameras_Click(object sender, RoutedEventArgs e) => LoadCameras();

    private void ResetHardware_Click(object sender, RoutedEventArgs e)
    {
        if (CameraComboBox.SelectedItem is CameraDeviceInfo device)
        {
            _dshow.ResetAllHardwareControls(device.Index, _allHardwareControls);
            StatusText.Text = "Hardware controls reset to firmware defaults.";
        }
    }


    private void HideLocked_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.HideUnsupportedControls = HideLockedBtn.IsChecked == true;
        RefreshHardwareControlsView();
    }

    private void SetHardwareValue(string name, int value, bool isAuto = false)
    {
        var item = _allHardwareControls.FirstOrDefault(c => c.IsSupported && c.Name == name);
        if (item is null) return;
        item.IsAuto = isAuto;
        if (!isAuto) item.Value = value;
    }

    private void QuickProfileIndoor_Click(object sender, RoutedEventArgs e)
    {
        SetHardwareValue("Exposure", -5, isAuto: false); // 1/32s -> prevents 8 FPS indoor drop!
        SetHardwareValue("White Balance", 4500, isAuto: true);
        _settings.Isp.Preset = ColorPreset.Natural;
        _settings.Isp.Gamma = 1.30;
        _settings.Isp.TemporalDenoise = 0.35;
        _settings.Isp.SpatialDenoise = 0;
        _settings.Isp.Sharpness = 0.4;
        _settings.Isp.ClaheEnabled = true;
        _settings.Isp.ClaheClipLimit = 1.5;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
        _engine.CurrentIsp = _settings.Isp;
        StatusText.Text = "Applied 'Indoor 30 FPS' profile (Exposure locked to 1/32s).";
    }

    private void QuickProfileStudio_Click(object sender, RoutedEventArgs e)
    {
        SetHardwareValue("Exposure", -5, isAuto: true);
        SetHardwareValue("White Balance", 4800, isAuto: false);
        _settings.Isp.Preset = ColorPreset.Natural;
        _settings.Isp.Brightness = 4;
        _settings.Isp.Contrast = 1.08;
        _settings.Isp.Saturation = 1.08;
        _settings.Isp.Gamma = 1.12;
        _settings.Isp.TemporalDenoise = 0.20;
        _settings.Isp.Sharpness = 0.6;
        _settings.Isp.ClaheEnabled = false;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
        _engine.CurrentIsp = _settings.Isp;
        StatusText.Text = "Applied 'Studio Call' profile (4800 K, crisp sharpness).";
    }

    private void QuickProfileLowLight_Click(object sender, RoutedEventArgs e)
    {
        SetHardwareValue("Exposure", -4, isAuto: false); // 1/16s bright exposure
        _settings.Isp.Preset = ColorPreset.Natural;
        _settings.Isp.Brightness = 10;
        _settings.Isp.Gamma = 1.40;
        _settings.Isp.TemporalDenoise = 0.55;
        _settings.Isp.SpatialDenoise = 0;
        _settings.Isp.Sharpness = 0.3;
        _settings.Isp.ClaheEnabled = true;
        _settings.Isp.ClaheClipLimit = 2.0;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
        _engine.CurrentIsp = _settings.Isp;
        StatusText.Text = "Applied 'Low-Light' profile (1/16s + heavy temporal denoise).";
    }

    private void ResetIsp_Click(object sender, RoutedEventArgs e)
    {
        _settings.Isp = new IspSettings();
        HideLockedBtn.IsChecked = _settings.HideUnsupportedControls;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
        _engine.CurrentIsp = _settings.Isp;
        StatusText.Text = "ISP adjustments reset.";
    }

    private void HardwareReport_Click(object sender, RoutedEventArgs e)
    {
        if (CameraComboBox.SelectedItem is not CameraDeviceInfo device)
        {
            StatusText.Text = "No camera selected.";
            return;
        }
        string report = _dshow.BuildHardwareReport(device, _allHardwareControls);
        var win = new DiagnosticsWindow(report) { Owner = this };
        win.ShowDialog();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        string dir = _settings.Capture.OutputDirectory;
        Directory.CreateDirectory(dir);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "Choose Capture Output Folder",
            InitialDirectory = Directory.Exists(_settings.Capture.OutputDirectory)
                ? _settings.Capture.OutputDirectory
                : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        if (dlg.ShowDialog(this) == true)
        {
            _settings.Capture.OutputDirectory = dlg.FolderName;
            OutputDirTextBox.Text = dlg.FolderName;
            SettingsService.Save(_settings);
        }
    }

    private void InspectorToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (InspectorColumn is null) return;
        InspectorColumn.Width = InspectorToggleBtn.IsChecked == true ? new GridLength(360) : new GridLength(0);
    }

    private void SplitToggle_Changed(object sender, RoutedEventArgs e) => SyncUiToSettings();
    private void IspSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => SyncUiToSettings();
    private void IspToggle_Changed(object sender, RoutedEventArgs e) => SyncUiToSettings();
    private void PresetComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => SyncUiToSettings();
    private void RotationComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e) => SyncUiToSettings();
    private void OverlayCombo_Changed(object sender, SelectionChangedEventArgs e) => SyncUiToSettings();
    private void WatermarkTextBox_TextChanged(object sender, TextChangedEventArgs e) => SyncUiToSettings();
    private void CaptureSetting_Changed(object sender, SelectionChangedEventArgs e) => SyncUiToSettings();
    private void CaptureSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => SyncUiToSettings();

    private void Shutter_Click(object sender, RoutedEventArgs e) => _engine.CaptureSnapshot();

    private async void TimerShot_Click(object sender, RoutedEventArgs e)
    {
        TimerShotBtn.IsEnabled = false;
        CountdownOverlay.Visibility = Visibility.Visible;
        try
        {
            for (int sec = _settings.Capture.SelfTimerSeconds; sec >= 1; sec--)
            {
                CountdownText.Text = sec.ToString();
                await Task.Delay(1000);
            }
            CountdownOverlay.Visibility = Visibility.Collapsed;
            _engine.CaptureSnapshot("TIMER");
        }
        finally
        {
            CountdownOverlay.Visibility = Visibility.Collapsed;
            TimerShotBtn.IsEnabled = true;
        }
    }

    private async void BurstShot_Click(object sender, RoutedEventArgs e)
    {
        BurstShotBtn.IsEnabled = false;
        try
        {
            await _engine.CaptureBurstAsync(_settings.Capture.BurstCount);
        }
        finally
        {
            BurstShotBtn.IsEnabled = true;
        }
    }

    private async void StackShot_Click(object sender, RoutedEventArgs e)
    {
        StackShotBtn.IsEnabled = false;
        try
        {
            await _engine.CaptureLowLightStackAsync(_settings.Capture.StackFrameCount);
        }
        finally
        {
            StackShotBtn.IsEnabled = true;
        }
    }

    private void Record_Click(object sender, RoutedEventArgs e)
    {
        if (_engine.IsRecording)
            _engine.StopRecording();
        else
            _engine.StartRecording();
    }

    private void TimeLapse_Toggled(object sender, RoutedEventArgs e)
    {
        if (TimeLapseBtn.IsChecked == true)
        {
            _timeLapseCount = 0;
            _timeLapseTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(Math.Max(1, _settings.Capture.TimeLapseIntervalSeconds))
            };
            _timeLapseTimer.Tick += (_, _) =>
            {
                _engine.CaptureSnapshot("LAPSE");
                _timeLapseCount++;
                TimeLapseStatusText.Text = $"Time-Lapse: {_timeLapseCount} shots";
            };
            _timeLapseTimer.Start();
            _engine.CaptureSnapshot("LAPSE");
            _timeLapseCount = 1;
            TimeLapseStatusText.Text = $"Time-Lapse: {_timeLapseCount} shot";
        }
        else
        {
            StopTimeLapse();
        }
    }

    private void StopTimeLapse()
    {
        if (_timeLapseTimer is not null)
        {
            _timeLapseTimer.Stop();
            _timeLapseTimer = null;
            TimeLapseStatusText.Text = string.Empty;
        }
    }

    private void SavePreset_Click(object sender, RoutedEventArgs e)
    {
        string name = PresetNameTextBox.Text.Trim();
        if (string.IsNullOrEmpty(name))
        {
            StatusText.Text = "Enter a preset name first.";
            return;
        }
        _settings.Presets[name] = _settings.Isp.Clone();
        SettingsService.Save(_settings);
        RefreshSavedPresetsList();
        SavedPresetsComboBox.SelectedItem = name;
        StatusText.Text = $"Saved preset '{name}'.";
    }

    private void LoadPreset_Click(object sender, RoutedEventArgs e)
    {
        if (SavedPresetsComboBox.SelectedItem is string name && _settings.Presets.TryGetValue(name, out var preset))
        {
            _settings.Isp = preset.Clone();
            HideLockedBtn.IsChecked = _settings.HideUnsupportedControls;
        ApplySettingsToUi(_settings.Isp, _settings.Capture);
            _engine.CurrentIsp = _settings.Isp;
            StatusText.Text = $"Loaded preset '{name}'.";
        }
    }

    private void RefreshSavedPresetsList()
    {
        var keys = _settings.Presets.Keys.OrderBy(k => k).ToList();
        SavedPresetsComboBox.ItemsSource = keys;
        if (keys.Count > 0 && SavedPresetsComboBox.SelectedIndex < 0)
            SavedPresetsComboBox.SelectedIndex = 0;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;

        switch (e.Key)
        {
            case Key.Space:
                _engine.CaptureSnapshot();
                e.Handled = true;
                break;
            case Key.R:
                Record_Click(sender, e);
                e.Handled = true;
                break;
            case Key.M:
                MirrorCheck.IsChecked = !(MirrorCheck.IsChecked == true);
                e.Handled = true;
                break;
            case Key.G:
                int nextGrid = (GridComboBox.SelectedIndex + 1) % GridComboBox.Items.Count;
                GridComboBox.SelectedIndex = nextGrid;
                e.Handled = true;
                break;
            case Key.H:
                HistogramCheck.IsChecked = !(HistogramCheck.IsChecked == true);
                e.Handled = true;
                break;
            case Key.F:
                FocusPeakingCheck.IsChecked = !(FocusPeakingCheck.IsChecked == true);
                e.Handled = true;
                break;
            case Key.Z:
                ZebraCheck.IsChecked = !(ZebraCheck.IsChecked == true);
                e.Handled = true;
                break;
            case Key.B:
                SplitToggleBtn.IsChecked = !(SplitToggleBtn.IsChecked == true);
                e.Handled = true;
                break;
            case Key.F11:
                ToggleFullscreen();
                e.Handled = true;
                break;
        }
    }

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _prevWindowStyle = WindowStyle;
            _prevWindowState = WindowState;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
        }
        else
        {
            WindowStyle = _prevWindowStyle;
            WindowState = _prevWindowState;
            _isFullscreen = false;
        }
    }

    #endregion
}
