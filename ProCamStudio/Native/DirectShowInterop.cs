using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using ProCamStudio.Models;

namespace ProCamStudio.Native;

#region DirectShow Enums & Structs

public enum VideoProcAmpProperty
{
    Brightness = 0,
    Contrast = 1,
    Hue = 2,
    Saturation = 3,
    Sharpness = 4,
    Gamma = 5,
    ColorEnable = 6,
    WhiteBalance = 7,
    BacklightCompensation = 8,
    Gain = 9
}

[Flags]
public enum VideoProcAmpFlags
{
    None = 0x0,
    Auto = 0x1,
    Manual = 0x2
}

public enum CameraControlProperty
{
    Pan = 0,
    Tilt = 1,
    Roll = 2,
    Zoom = 3,
    Exposure = 4,
    Iris = 5,
    Focus = 6
}

[Flags]
public enum CameraControlFlags
{
    None = 0x0,
    Auto = 0x1,
    Manual = 0x2
}

[StructLayout(LayoutKind.Sequential)]
internal struct AMMediaType
{
    public Guid majorType;
    public Guid subType;
    [MarshalAs(UnmanagedType.Bool)] public bool fixedSizeSamples;
    [MarshalAs(UnmanagedType.Bool)] public bool temporalCompression;
    public int sampleSize;
    public Guid formatType;
    public IntPtr unkPtr;
    public int formatSize;
    public IntPtr formatPtr;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DsRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
internal struct DsSize
{
    public int cx;
    public int cy;
}

[StructLayout(LayoutKind.Sequential)]
internal struct BitmapInfoHeader
{
    public int Size;
    public int Width;
    public int Height;
    public short Planes;
    public short BitCount;
    public uint Compression;
    public int ImageSize;
    public int XPelsPerMeter;
    public int YPelsPerMeter;
    public int ClrUsed;
    public int ClrImportant;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VideoInfoHeader
{
    public DsRect SrcRect;
    public DsRect TargetRect;
    public int BitRate;
    public int BitErrorRate;
    public long AvgTimePerFrame;
    public BitmapInfoHeader BmiHeader;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VideoInfoHeader2
{
    public DsRect SrcRect;
    public DsRect TargetRect;
    public int BitRate;
    public int BitErrorRate;
    public long AvgTimePerFrame;
    public int InterlaceFlags;
    public int CopyProtectFlags;
    public int PictAspectRatioX;
    public int PictAspectRatioY;
    public int ControlFlags;
    public int Reserved2;
    public BitmapInfoHeader BmiHeader;
}

[StructLayout(LayoutKind.Sequential)]
internal struct VideoStreamConfigCaps
{
    public Guid Guid;
    public uint VideoStandard;
    public DsSize InputSize;
    public DsSize MinCroppingSize;
    public DsSize MaxCroppingSize;
    public int CropGranularityX;
    public int CropGranularityY;
    public int CropAlignX;
    public int CropAlignY;
    public DsSize MinOutputSize;
    public DsSize MaxOutputSize;
    public int OutputGranularityX;
    public int OutputGranularityY;
    public int StretchTapsX;
    public int StretchTapsY;
    public int ShrinkTapsX;
    public int ShrinkTapsY;
    public long MinFrameInterval;
    public long MaxFrameInterval;
    public int MinBitsPerSecond;
    public int MaxBitsPerSecond;
}

#endregion

#region DirectShow COM Interfaces

[ComImport, Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICreateDevEnum
{
    [PreserveSig]
    int CreateClassEnumerator([In] ref Guid pType, [Out] out IEnumMoniker? ppEnumMoniker, [In] int dwFlags);
}

[ComImport, Guid("55272A00-42CB-11CE-8135-00AA004BB851"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPropertyBag
{
    [PreserveSig]
    int Read([In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName, [In, Out, MarshalAs(UnmanagedType.Struct)] ref object pVar, [In] IntPtr pErrorLog);

    [PreserveSig]
    int Write([In, MarshalAs(UnmanagedType.LPWStr)] string pszPropName, [In, MarshalAs(UnmanagedType.Struct)] ref object pVar);
}

[ComImport, Guid("C6E13360-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAMVideoProcAmp
{
    [PreserveSig]
    int GetRange(
        [In] VideoProcAmpProperty Property,
        [Out] out int pMin,
        [Out] out int pMax,
        [Out] out int pSteppingDelta,
        [Out] out int pDefault,
        [Out] out VideoProcAmpFlags pCapsFlags);

    [PreserveSig]
    int Set(
        [In] VideoProcAmpProperty Property,
        [In] int lValue,
        [In] VideoProcAmpFlags Flags);

    [PreserveSig]
    int Get(
        [In] VideoProcAmpProperty Property,
        [Out] out int lValue,
        [Out] out VideoProcAmpFlags Flags);
}

[ComImport, Guid("C6E13370-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAMCameraControl
{
    [PreserveSig]
    int GetRange(
        [In] CameraControlProperty Property,
        [Out] out int pMin,
        [Out] out int pMax,
        [Out] out int pSteppingDelta,
        [Out] out int pDefault,
        [Out] out CameraControlFlags pCapsFlags);

    [PreserveSig]
    int Set(
        [In] CameraControlProperty Property,
        [In] int lValue,
        [In] CameraControlFlags Flags);

    [PreserveSig]
    int Get(
        [In] CameraControlProperty Property,
        [Out] out int lValue,
        [Out] out CameraControlFlags Flags);
}

[ComImport, Guid("C6E13340-30AC-11D0-A18C-00A0C9118956"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAMStreamConfig
{
    [PreserveSig]
    int SetFormat([In] IntPtr pmt);

    [PreserveSig]
    int GetFormat([Out] out IntPtr ppamt);

    [PreserveSig]
    int GetNumberOfCapabilities([Out] out int piCount, [Out] out int piSize);

    [PreserveSig]
    int GetStreamCaps([In] int iIndex, [Out] out IntPtr ppmt, [In, Out] IntPtr pSCC);
}

[ComImport, Guid("56A86892-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumPins
{
    [PreserveSig]
    int Next([In] int cPins, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] IPin[] ppPins, [Out] out int pcFetched);

    [PreserveSig]
    int Skip([In] int cPins);

    [PreserveSig]
    int Reset();

    [PreserveSig]
    int Clone([Out] out IEnumPins ppEnum);
}

[ComImport, Guid("56A86891-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IPin
{
    [PreserveSig] int Connect(IPin pReceivePin, IntPtr pmt);
    [PreserveSig] int ReceiveConnection(IPin pConnector, IntPtr pmt);
    [PreserveSig] int Disconnect();
    [PreserveSig] int ConnectedTo(out IPin pPin);
    [PreserveSig] int ConnectionMediaType(IntPtr pmt);
    [PreserveSig] int QueryPinInfo(IntPtr pInfo);
    [PreserveSig] int QueryDirection(out int pPinDir);
}

[ComImport, Guid("56A86895-0AD4-11CE-B03A-0020AF0BA770"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IBaseFilter
{
    [PreserveSig] int GetClassID(out Guid pClassID);
    [PreserveSig] int Stop();
    [PreserveSig] int Pause();
    [PreserveSig] int Run(long tStart);
    [PreserveSig] int GetState(int dwMilliSecsTimeout, out int State);
    [PreserveSig] int SetSyncSource(IntPtr pClock);
    [PreserveSig] int GetSyncSource(out IntPtr pClock);
    [PreserveSig] int EnumPins(out IEnumPins ppEnum);
}

#endregion

public class DirectShowCameraService
{
    private static readonly Guid ClsidSystemDeviceEnum = new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86");
    private static readonly Guid ClsidVideoInputDeviceCategory = new("860BB310-5D01-11D0-BD3B-00A0C911CE86");
    private static readonly Guid IidPropertyBag = typeof(IPropertyBag).GUID;
    private static readonly Guid IidBaseFilter = typeof(IBaseFilter).GUID;
    private static readonly Guid FormatVideoInfo = new("05589F80-C356-11CE-BF01-00AA0055595A");
    private static readonly Guid FormatVideoInfo2 = new("F72A76A0-EB0A-11D0-ACE4-0000C0CC16BA");

    private static readonly (VideoProcAmpProperty Prop, string Label)[] ProcAmpItems =
    [
        (VideoProcAmpProperty.Brightness, "Brightness"),
        (VideoProcAmpProperty.Contrast, "Contrast"),
        (VideoProcAmpProperty.Hue, "Hue"),
        (VideoProcAmpProperty.Saturation, "Saturation"),
        (VideoProcAmpProperty.Sharpness, "Sharpness"),
        (VideoProcAmpProperty.Gamma, "Gamma"),
        (VideoProcAmpProperty.WhiteBalance, "White Balance"),
        (VideoProcAmpProperty.BacklightCompensation, "Backlight Comp."),
        (VideoProcAmpProperty.Gain, "Gain"),
        (VideoProcAmpProperty.ColorEnable, "Color Enable")
    ];

    private static readonly (CameraControlProperty Prop, string Label)[] CameraControlItems =
    [
        (CameraControlProperty.Exposure, "Exposure"),
        (CameraControlProperty.Focus, "Focus"),
        (CameraControlProperty.Zoom, "Optical Zoom"),
        (CameraControlProperty.Iris, "Iris"),
        (CameraControlProperty.Pan, "Pan"),
        (CameraControlProperty.Tilt, "Tilt"),
        (CameraControlProperty.Roll, "Roll")
    ];

    public List<CameraDeviceInfo> EnumerateDevices()
    {
        var devices = new List<CameraDeviceInfo>();
        try
        {
            var comType = Type.GetTypeFromCLSID(ClsidSystemDeviceEnum);
            if (comType is null) return devices;
            var devEnum = (ICreateDevEnum?)Activator.CreateInstance(comType);
            if (devEnum is null) return devices;

            try
            {
                Guid category = ClsidVideoInputDeviceCategory;
                int hr = devEnum.CreateClassEnumerator(ref category, out IEnumMoniker? enumMoniker, 0);
                if (hr != 0 || enumMoniker is null) return devices;

                try
                {
                    var monikers = new IMoniker[1];
                    int index = 0;
                    while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0 && monikers[0] is not null)
                    {
                        var moniker = monikers[0];
                        try
                        {
                            string name = ReadBagString(moniker, "FriendlyName") ?? $"Camera {index}";
                            string path = ReadBagString(moniker, "DevicePath") ?? string.Empty;
                            var formats = EnumerateFormats(moniker);

                            devices.Add(new CameraDeviceInfo
                            {
                                Index = index,
                                Name = name,
                                DevicePath = path,
                                Formats = formats
                            });
                            index++;
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(moniker);
                        }
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(enumMoniker);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(devEnum);
            }
        }
        catch
        {
            // Return whatever was discovered
        }

        return devices;
    }

    public List<HardwareControlItem> QueryHardwareControls(int deviceIndex, Action<HardwareControlItem> onChanged)
    {
        var items = new List<HardwareControlItem>();
        object? filterObj = BindFilterByIndex(deviceIndex);

        if (filterObj is null)
        {
            foreach (var (_, label) in ProcAmpItems)
                items.Add(CreateUnsupported(HardwareControlGroup.VideoProcAmp, 0, label));
            foreach (var (_, label) in CameraControlItems)
                items.Add(CreateUnsupported(HardwareControlGroup.CameraControl, 0, label));
            return items;
        }

        try
        {
            var procAmp = filterObj as IAMVideoProcAmp;
            foreach (var (prop, label) in ProcAmpItems)
            {
                if (procAmp is not null &&
                    procAmp.GetRange(prop, out int min, out int max, out int step, out int def, out var caps) == 0)
                {
                    int cur = def;
                    VideoProcAmpFlags curFlags = caps;
                    procAmp.Get(prop, out cur, out curFlags);
                    bool supportsAuto = caps.HasFlag(VideoProcAmpFlags.Auto);
                    bool supportsManual = caps.HasFlag(VideoProcAmpFlags.Manual) || !supportsAuto;
                    bool isAuto = curFlags.HasFlag(VideoProcAmpFlags.Auto) && supportsAuto;

                    var item = new HardwareControlItem
                    {
                        Group = HardwareControlGroup.VideoProcAmp,
                        PropertyId = (int)prop,
                        Name = label,
                        IsSupported = true,
                        Min = min,
                        Max = max > min ? max : min + 1,
                        Step = Math.Max(1, step),
                        DefaultValue = def,
                        SupportsAuto = supportsAuto,
                        SupportsManual = supportsManual
                    };
                    item.SetSilent(cur, isAuto);
                    item.OnUserChanged = onChanged;
                    items.Add(item);
                }
                else
                {
                    items.Add(CreateUnsupported(HardwareControlGroup.VideoProcAmp, (int)prop, label));
                }
            }

            var camCtrl = filterObj as IAMCameraControl;
            foreach (var (prop, label) in CameraControlItems)
            {
                if (camCtrl is not null &&
                    camCtrl.GetRange(prop, out int min, out int max, out int step, out int def, out var caps) == 0)
                {
                    int cur = def;
                    CameraControlFlags curFlags = caps;
                    camCtrl.Get(prop, out cur, out curFlags);
                    bool supportsAuto = caps.HasFlag(CameraControlFlags.Auto);
                    bool supportsManual = caps.HasFlag(CameraControlFlags.Manual) || !supportsAuto;
                    bool isAuto = curFlags.HasFlag(CameraControlFlags.Auto) && supportsAuto;

                    var item = new HardwareControlItem
                    {
                        Group = HardwareControlGroup.CameraControl,
                        PropertyId = (int)prop,
                        Name = label,
                        IsSupported = true,
                        Min = min,
                        Max = max > min ? max : min + 1,
                        Step = Math.Max(1, step),
                        DefaultValue = def,
                        SupportsAuto = supportsAuto,
                        SupportsManual = supportsManual
                    };
                    item.SetSilent(cur, isAuto);
                    item.OnUserChanged = onChanged;
                    items.Add(item);
                }
                else
                {
                    items.Add(CreateUnsupported(HardwareControlGroup.CameraControl, (int)prop, label));
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(filterObj);
        }

        return items;
    }

    public bool ApplyHardwareControl(int deviceIndex, HardwareControlItem item)
    {
        if (!item.IsSupported) return false;
        object? filterObj = BindFilterByIndex(deviceIndex);
        if (filterObj is null) return false;

        try
        {
            if (item.Group == HardwareControlGroup.VideoProcAmp && filterObj is IAMVideoProcAmp procAmp)
            {
                var flag = item.IsAuto ? VideoProcAmpFlags.Auto : VideoProcAmpFlags.Manual;
                int hr = procAmp.Set((VideoProcAmpProperty)item.PropertyId, item.Value, flag);
                return hr == 0;
            }

            if (item.Group == HardwareControlGroup.CameraControl && filterObj is IAMCameraControl camCtrl)
            {
                var flag = item.IsAuto ? CameraControlFlags.Auto : CameraControlFlags.Manual;
                int hr = camCtrl.Set((CameraControlProperty)item.PropertyId, item.Value, flag);
                return hr == 0;
            }
        }
        catch
        {
            return false;
        }
        finally
        {
            Marshal.ReleaseComObject(filterObj);
        }

        return false;
    }

    public void ResetAllHardwareControls(int deviceIndex, IEnumerable<HardwareControlItem> items)
    {
        object? filterObj = BindFilterByIndex(deviceIndex);
        if (filterObj is null) return;

        try
        {
            var procAmp = filterObj as IAMVideoProcAmp;
            var camCtrl = filterObj as IAMCameraControl;

            foreach (var item in items.Where(i => i.IsSupported))
            {
                bool autoDefault = item.SupportsAuto;
                if (item.Group == HardwareControlGroup.VideoProcAmp && procAmp is not null)
                {
                    var flag = autoDefault ? VideoProcAmpFlags.Auto : VideoProcAmpFlags.Manual;
                    procAmp.Set((VideoProcAmpProperty)item.PropertyId, item.DefaultValue, flag);
                    item.SetSilent(item.DefaultValue, autoDefault);
                }
                else if (item.Group == HardwareControlGroup.CameraControl && camCtrl is not null)
                {
                    var flag = autoDefault ? CameraControlFlags.Auto : CameraControlFlags.Manual;
                    camCtrl.Set((CameraControlProperty)item.PropertyId, item.DefaultValue, flag);
                    item.SetSilent(item.DefaultValue, autoDefault);
                }
            }
        }
        finally
        {
            Marshal.ReleaseComObject(filterObj);
        }
    }

    public string BuildHardwareReport(CameraDeviceInfo device, IEnumerable<HardwareControlItem> controls)
    {
        var sb = new StringBuilder();
        sb.AppendLine("══════════════════════════════════════════════════════════════");
        sb.AppendLine("  ProCam Studio — Hardware Capability Diagnostic Report");
        sb.AppendLine($"  Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine("══════════════════════════════════════════════════════════════");
        sb.AppendLine();
        sb.AppendLine($"Device Index : {device.Index}");
        sb.AppendLine($"Friendly Name: {device.Name}");
        sb.AppendLine($"Device Path  : {(string.IsNullOrWhiteSpace(device.DevicePath) ? "(not exposed)" : device.DevicePath)}");
        sb.AppendLine();

        sb.AppendLine($"--- Supported Stream Formats ({device.Formats.Count}) ---");
        if (device.Formats.Count == 0)
        {
            sb.AppendLine("  (No stream caps exposed via DirectShow IAMStreamConfig)");
        }
        else
        {
            foreach (var fmt in device.Formats)
            {
                sb.AppendLine($"  {fmt.Width,4} × {fmt.Height,-4} | {fmt.FourCC,-6} | {fmt.BitCount,2}-bit | {fmt.MinFps:0.#}–{fmt.MaxFps:0.#} FPS | SubType: {fmt.SubType}");
            }
        }

        sb.AppendLine();
        sb.AppendLine("--- UVC Hardware Controls (IAMVideoProcAmp + IAMCameraControl) ---");
        foreach (var c in controls)
        {
            string groupTag = c.Group == HardwareControlGroup.VideoProcAmp ? "ProcAmp" : "CamCtrl";
            if (c.IsSupported)
            {
                string modes = (c.SupportsAuto, c.SupportsManual) switch
                {
                    (true, true) => "Auto/Manual",
                    (true, false) => "Auto Only",
                    _ => "Manual Only"
                };
                sb.AppendLine($"  [SUPPORTED]   [{groupTag}] {c.Name,-18} Val={c.Value,5}  Range=[{c.Min}..{c.Max}] Step={c.Step} Default={c.DefaultValue}  ({modes})");
            }
            else
            {
                sb.AppendLine($"  [UNSUPPORTED] [{groupTag}] {c.Name,-18} (Locked or absent in camera firmware/driver)");
            }
        }

        sb.AppendLine();
        sb.AppendLine("Tip: Paste or share this report when testing a new webcam to tune presets.");
        return sb.ToString();
    }

    private static HardwareControlItem CreateUnsupported(HardwareControlGroup group, int id, string label) => new()
    {
        Group = group,
        PropertyId = id,
        Name = label,
        IsSupported = false,
        Min = 0,
        Max = 1,
        Step = 1,
        DefaultValue = 0,
        SupportsAuto = false,
        SupportsManual = false
    };

    private static string? ReadBagString(IMoniker moniker, string propName)
    {
        try
        {
            Guid iid = IidPropertyBag;
            moniker.BindToStorage(null!, null!, ref iid, out object bagObj);
            if (bagObj is not IPropertyBag bag) return null;
            try
            {
                object val = string.Empty;
                int hr = bag.Read(propName, ref val, IntPtr.Zero);
                return hr == 0 ? val?.ToString() : null;
            }
            finally
            {
                Marshal.ReleaseComObject(bag);
            }
        }
        catch
        {
            return null;
        }
    }

    private static object? BindFilterByIndex(int targetIndex)
    {
        try
        {
            var comType = Type.GetTypeFromCLSID(ClsidSystemDeviceEnum);
            if (comType is null) return null;
            var devEnum = (ICreateDevEnum?)Activator.CreateInstance(comType);
            if (devEnum is null) return null;

            try
            {
                Guid category = ClsidVideoInputDeviceCategory;
                if (devEnum.CreateClassEnumerator(ref category, out IEnumMoniker? enumMoniker, 0) != 0 || enumMoniker is null)
                    return null;

                try
                {
                    var monikers = new IMoniker[1];
                    int index = 0;
                    while (enumMoniker.Next(1, monikers, IntPtr.Zero) == 0 && monikers[0] is not null)
                    {
                        var moniker = monikers[0];
                        try
                        {
                            if (index == targetIndex)
                            {
                                Guid iid = IidBaseFilter;
                                moniker.BindToObject(null!, null!, ref iid, out object filterObj);
                                return filterObj;
                            }
                            index++;
                        }
                        finally
                        {
                            Marshal.ReleaseComObject(moniker);
                        }
                    }
                }
                finally
                {
                    Marshal.ReleaseComObject(enumMoniker);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(devEnum);
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static List<CameraFormatInfo> EnumerateFormats(IMoniker moniker)
    {
        var results = new List<CameraFormatInfo>();
        var seen = new HashSet<string>();

        object? filterObj = null;
        try
        {
            Guid iid = IidBaseFilter;
            moniker.BindToObject(null!, null!, ref iid, out filterObj);
            if (filterObj is not IBaseFilter baseFilter) return results;

            if (baseFilter.EnumPins(out IEnumPins enumPins) != 0 || enumPins is null) return results;
            try
            {
                var pins = new IPin[1];
                while (enumPins.Next(1, pins, out int fetched) == 0 && fetched == 1 && pins[0] is not null)
                {
                    var pin = pins[0];
                    try
                    {
                        if (pin.QueryDirection(out int dir) == 0 && dir == 1 && pin is IAMStreamConfig streamConfig)
                        {
                            if (streamConfig.GetNumberOfCapabilities(out int count, out int size) == 0 && size > 0)
                            {
                                IntPtr sccPtr = Marshal.AllocCoTaskMem(Math.Max(size, Marshal.SizeOf<VideoStreamConfigCaps>()));
                                try
                                {
                                    for (int i = 0; i < count; i++)
                                    {
                                        if (streamConfig.GetStreamCaps(i, out IntPtr mtPtr, sccPtr) != 0 || mtPtr == IntPtr.Zero)
                                            continue;

                                        try
                                        {
                                            var mt = Marshal.PtrToStructure<AMMediaType>(mtPtr);
                                            int width = 0, height = 0, bitCount = 0;
                                            long avgTime = 0;
                                            uint compression = 0;

                                            if (mt.formatType == FormatVideoInfo && mt.formatPtr != IntPtr.Zero && mt.formatSize >= Marshal.SizeOf<VideoInfoHeader>())
                                            {
                                                var vih = Marshal.PtrToStructure<VideoInfoHeader>(mt.formatPtr);
                                                width = vih.BmiHeader.Width;
                                                height = Math.Abs(vih.BmiHeader.Height);
                                                bitCount = vih.BmiHeader.BitCount;
                                                avgTime = vih.AvgTimePerFrame;
                                                compression = vih.BmiHeader.Compression;
                                            }
                                            else if (mt.formatType == FormatVideoInfo2 && mt.formatPtr != IntPtr.Zero && mt.formatSize >= Marshal.SizeOf<VideoInfoHeader2>())
                                            {
                                                var vih2 = Marshal.PtrToStructure<VideoInfoHeader2>(mt.formatPtr);
                                                width = vih2.BmiHeader.Width;
                                                height = Math.Abs(vih2.BmiHeader.Height);
                                                bitCount = vih2.BmiHeader.BitCount;
                                                avgTime = vih2.AvgTimePerFrame;
                                                compression = vih2.BmiHeader.Compression;
                                            }

                                            if (width <= 0 || height <= 0) continue;

                                            var caps = Marshal.PtrToStructure<VideoStreamConfigCaps>(sccPtr);
                                            double maxFps = caps.MinFrameInterval > 0 ? 10_000_000.0 / caps.MinFrameInterval :
                                                            (avgTime > 0 ? 10_000_000.0 / avgTime : 30.0);
                                            double minFps = caps.MaxFrameInterval > 0 ? 10_000_000.0 / caps.MaxFrameInterval : maxFps;

                                            string fourCc = DecodeFourCC(mt.subType, compression);
                                            string dedupKey = $"{fourCc}_{width}x{height}_{Math.Round(maxFps)}";
                                            if (seen.Add(dedupKey))
                                            {
                                                results.Add(new CameraFormatInfo
                                                {
                                                    FourCC = fourCc,
                                                    Width = width,
                                                    Height = height,
                                                    MaxFps = Math.Round(maxFps, 1),
                                                    MinFps = Math.Round(minFps, 1),
                                                    BitCount = bitCount,
                                                    SubType = mt.subType
                                                });
                                            }
                                        }
                                        finally
                                        {
                                            FreeMediaType(mtPtr);
                                        }
                                    }
                                }
                                finally
                                {
                                    Marshal.FreeCoTaskMem(sccPtr);
                                }
                            }
                        }
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(pin);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(enumPins);
            }
        }
        catch
        {
            // Ignore unreadable format entries
        }
        finally
        {
            if (filterObj is not null)
                Marshal.ReleaseComObject(filterObj);
        }

        return results
            .OrderByDescending(f => f.Width * f.Height)
            .ThenByDescending(f => f.MaxFps)
            .ThenBy(f => f.FourCC == "MJPG" ? 0 : (f.FourCC == "YUY2" ? 1 : 2))
            .ToList();
    }

    private static readonly Dictionary<Guid, string> KnownSubTypes = new()
    {
        [new Guid("e436eb7d-524f-11ce-9f53-0020af0ba770")] = "RGB24",
        [new Guid("e436eb7e-524f-11ce-9f53-0020af0ba770")] = "RGB32",
        [new Guid("e436eb7c-524f-11ce-9f53-0020af0ba770")] = "RGB555",
        [new Guid("e436eb7b-524f-11ce-9f53-0020af0ba770")] = "RGB565",
        [new Guid("773c9ac0-3274-11d0-b724-00aa006c1a01")] = "ARGB32"
    };

    private static string DecodeFourCC(Guid subType, uint compression)
    {
        if (KnownSubTypes.TryGetValue(subType, out string? known))
            return known;

        byte[] g = subType.ToByteArray();
        // DirectShow MEDIASUBTYPE_xxxx uses FourCC in first 4 bytes when trailing bytes match standard GUID base
        bool isStandard =
            g[4] == 0x00 && g[5] == 0x00 && g[6] == 0x10 && g[7] == 0x00 &&
            g[8] == 0x80 && g[9] == 0x00 && g[10] == 0x00 && g[11] == 0xAA &&
            g[12] == 0x00 && g[13] == 0x38 && g[14] == 0x9B && g[15] == 0x71;

        if (isStandard)
        {
            string s = Encoding.ASCII.GetString(g, 0, 4);
            if (s.All(c => c >= 32 && c <= 126))
                return s.Trim();

            uint code = BitConverter.ToUInt32(g, 0);
            return code switch
            {
                0xE436EB7D => "RGB24",
                0xE436EB7E => "RGB32",
                0xE436EB7C => "RGB555",
                0xE436EB7B => "RGB565",
                _ => $"0x{code:X4}"
            };
        }

        if (compression != 0)
        {
            byte[] c = BitConverter.GetBytes(compression);
            string s = Encoding.ASCII.GetString(c, 0, 4);
            if (s.All(ch => ch >= 32 && ch <= 126))
                return s.Trim();
        }

        return "RAW";
    }

    private static void FreeMediaType(IntPtr mtPtr)
    {
        var mt = Marshal.PtrToStructure<AMMediaType>(mtPtr);
        if (mt.formatSize != 0 && mt.formatPtr != IntPtr.Zero)
            Marshal.FreeCoTaskMem(mt.formatPtr);
        if (mt.unkPtr != IntPtr.Zero)
            Marshal.Release(mt.unkPtr);
        Marshal.FreeCoTaskMem(mtPtr);
    }
}
