# ProCam Studio (Windows)

A free, zero-paywall native Windows camera app built on **C# / .NET 8 (WPF)**, **DirectShow COM Interop**, and **OpenCvSharp4**. It unlocks every hardware capability your laptop or external USB webcam driver exposes and pairs it with a real-time software ISP pipeline.

## Quick Start: Build Your `.exe` with GitHub Actions (No Visual Studio Needed)

1. Unzip this folder and create a new repository on GitHub (e.g. `ProCamStudio`).
2. Upload/push all files (including the hidden `.github/workflows/build.yml` folder) to the `main` branch.
3. Open the **Actions** tab on your GitHub repository.
4. Wait ~2 minutes for **Build Windows App (.exe)** to finish with a green checkmark.
5. Click the completed run, scroll to **Artifacts**, and download **`ProCamStudio-win-x64`**.
6. Extract `ProCamStudio.exe` and double-click to run on Windows 10/11 (64-bit).

*(Optional: Push a tag like `v1.0.0` and GitHub will automatically attach `ProCamStudio-win-x64.zip` to a GitHub Release.)*

## What It Unlocks

### Direct UVC Hardware Control (Zero Guessing)
- Enumerates every supported **resolution, frame rate, and pixel format** (`MJPG`, `YUY2`, `NV12`, `RGB24`, `H264`, etc.) via `IAMStreamConfig`.
- Queries all **17 DirectShow hardware properties** via `IAMVideoProcAmp` and `IAMCameraControl` with exact driver `Min / Max / Step / Default` and `Auto / Manual` flags:
  - **Video Proc Amp:** Brightness, Contrast, Hue, Saturation, Sharpness, Gamma, Color Enable, White Balance, Backlight Compensation, Gain.
  - **Camera Control:** Exposure, Focus, Zoom, Iris, Pan, Tilt, Roll.
- **Hardware Diagnostic Report:** Click **Hardware Report** in the top bar to inspect, copy, or save a `.txt` dump showing every format and control your laptop webcam firmware supports vs. locks (ideal for testing built-in cameras like the ASUS VivoBook X507UA alongside external USB webcams).

### Real-Time Software ISP (Rescue Basic Sensors)
- **Low-Light Frame Averaging (Temporal Denoise):** Smoothly blends consecutive frames to clean up grain on dim laptop webcams.
- **CLAHE Local Contrast:** Adaptive shadow recovery for backlit rooms.
- **Unsharp Mask Sharpening & Bilateral Denoise**
- **Color Grading & Presets:** `Natural`, `Vivid`, `Cinematic`, `Monochrome`, `Noir`, `Warm Portrait`, `Cool Studio`, plus manual Brightness, Contrast, Saturation, Warmth, and Gamma sliders.
- **Geometry:** Mirror (Flip H), Flip V, Rotate (0°/90°/180°/270°), Digital Zoom (1.0x–4.0x).
- **Before / After Split:** Live split-screen comparison between raw camera hardware output and processed ISP output.

### Pro Viewfinder & Capture Tools
- **Live RGB + Luminance Histogram**
- **Focus Peaking** (customizable highlight color: Green / Cyan / Red) + real-time **Sharpness Score**
- **Zebra Exposure Stripes** (configurable highlight clipping threshold)
- **Composition Grids** (Rule of Thirds, Golden Ratio, Center Crosshair, Diagonal) & **Aspect Ratio Guides** (16:9, 4:3, 1:1, 9:16, 2.39:1)
- **Capture Modes:** Lossless `PNG`, raw uncompressed `BMP`, adjustable `JPEG`, **Burst Shot** (3/5/10), **Low-Light Multi-Frame Stack** (averages N raw frames on shutter press), **Self-Timer** (3s/5s/10s), **Time-Lapse Intervalometer**, and **Video Recording** (`MP4` or `AVI` MJPG).
- **Motion Detection Alert & Auto-Snapshot**

## Keyboard Shortcuts

| Key | Action |
|---|---|
| `Space` | Take Photo |
| `R` | Start / Stop Video Recording |
| `M` | Toggle Horizontal Mirror |
| `G` | Cycle Composition Grid |
| `H` | Toggle Live Histogram |
| `F` | Toggle Focus Peaking |
| `Z` | Toggle Zebra Stripes |
| `B` | Toggle Before / After Split |
| `F11` | Toggle Fullscreen Viewfinder |

## Local Build (Optional)

If you have the .NET 8 SDK installed on Windows:
```powershell
dotnet publish ProCamStudio/ProCamStudio.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```
