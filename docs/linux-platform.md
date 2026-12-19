# Duxel Gallery on Linux and WSLg

The Linux host uses X11 and Vulkan. Run it in an X11 desktop, an Xwayland session, or WSL 2 with WSLg. Install the [.NET 11 SDK for Linux](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) inside the distribution. On WSL use the Linux `dotnet` executable. [Microsoft WSL GUI setup](https://learn.microsoft.com/en-us/windows/wsl/tutorials/gui-apps)

## Ubuntu 24.04

The following installs Fontconfig, image and text libraries, the Vulkan loader, and Mesa drivers. If you already have a working driver for your GPU, keep using it.

~~~bash
sudo apt update
sudo apt install curl fontconfig fonts-noto-cjk libx11-6 libxcb1 libvulkan1 \
  mesa-vulkan-drivers vulkan-tools libfreetype6 libharfbuzz0b libcairo2 \
  libpango-1.0-0 libpangocairo-1.0-0 libpangoft2-1.0-0 libgdk-pixbuf-2.0-0
~~~

Run `dotnet --version`, `echo "$DISPLAY"`, and `vulkaninfo --summary` to check the SDK, X11 session, and available Vulkan device.

## Launch the Gallery

Run the [Linux command in the README](../README.md#run-the-gallery) in a directory where you can save the C# launcher.

The file restores [Duxel.Gallery.Linux 0.5.11](https://www.nuget.org/packages/Duxel.Gallery.Linux/0.5.11) and launches the Gallery. It uses Fontconfig to select installed fonts. Ubuntu 24.04 x64 on WSLg was checked with Mesa software Vulkan and Mesa Dozen. GPU and native Linux results can vary with the driver and window system.

### Verify slider input

Run the slider test from the source repository root with a verification build and a new output directory. Keep the test window in focus until it closes.

```bash
bash scripts/with-linux-test-cache.sh dotnet run --project samples/Duxel.Gallery.Linux -c Release -f net11.0 -p:DuxelGalleryVerification=true -- --verify-pointer-performance ./slider-run
```

The test sends X11 events to its own window. It drags a standalone slider, then scrolls the Gallery slider into view and tests it with live and frozen diagnostics. In `slider-run/result.json`, check `Completed` and the recorded `Value` samples for each scenario. The timings include test scheduling and presentation acknowledgements. Measuring physical input or display latency requires a separate test.

## Build a Linux app

Use [Duxel.Linux.App](https://www.nuget.org/packages/Duxel.Linux.App/0.5.11) as the Linux host. The [C# example](getting-started-fba.md) shows how to select the host while keeping the same UI code. Linux uses system window chrome, and Windows-specific options such as extended title bars and tray integration require the Windows host.

From source build 0.4.616, the X11 host shows text being composed inside Material 3 and Fluent 2 editors when the input method offers XIM preedit callbacks. Confirming the text updates the bound value. Moving focus to another editor clears the previous editor's composition. Input methods that draw their own composition still deliver confirmed text through XIM. Use fonts that cover the language you enter. [Xlib input method callbacks](https://xorg.freedesktop.org/archive/current/doc/libX11/libX11/libX11.html#Preedit_Callbacks)

[More one-file apps](fba-run-samples.md) · [한국어](linux-platform.ko.md)
