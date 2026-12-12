using System.ComponentModel;
using System.Runtime.InteropServices;
using Duxel.Core;
using Duxel.Platform.Windows;

internal static partial class WindowsOwnedPopupCaptureTests
{
    private const uint Excluded = 0x11;

    internal static void Run()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
            throw new PlatformNotSupportedException("This probe requires Windows 10 version 2004 or later.");

        foreach (var protectedOwner in new[] { false, true })
        {
            using var owner = new WindowsPlatformBackend(new()
            {
                Width = 320,
                Height = 240,
                Title = "Owned popup capture policy",
                ExcludeFromCapture = protectedOwner,
                TrayOptions = new(),
                KeyRepeatSettingsProvider = new WindowsKeyRepeatSettingsProvider()
            });
            var host = (IPlatformOwnedPopupCaptureHost)owner;
            if (!host.SupportsOwnedPopupCapturePolicy)
                throw new InvalidOperationException("The Windows host must advertise capture policy support.");

            var ownerAffinity = protectedOwner ? Excluded : 0u;
            var existing = OwnedWindows(owner.WindowHandle);
            foreach (var bitmap in new[] { false, true })
            foreach (var policy in Enum.GetValues<UiOwnedPopupCapturePolicy>())
            {
                var expected = policy switch
                {
                    UiOwnedPopupCapturePolicy.Inherit => ownerAffinity,
                    UiOwnedPopupCapturePolicy.Exclude => Excluded,
                    UiOwnedPopupCapturePolicy.Allow => 0u,
                    _ => throw new ArgumentOutOfRangeException()
                };
                using (var popup = policy == UiOwnedPopupCapturePolicy.Inherit
                    ? bitmap ? ((IPlatformBitmapPopupHost)owner).CreateBitmapPopup(false) : owner.CreateOwnedPopup()
                    : host.CreateOwnedPopup(policy, bitmap, inputEnabled: false))
                {
                    var window = OwnedWindows(owner.WindowHandle).Except(existing).Single();
                    popup.Place(new(20, 20, 80, 50));
                    var shadow = UiOwnedPopupShadow.Create(new(new(new(2, 3), 4, new(0, 0, 0, 128))),
                        null, new(20, 20, 80, 50), new(20, 20, 80, 50), 1);
                    ((IPlatformOwnedPopupShadow)popup).SetShadow(shadow);
                    var shadowWindow = OwnedWindows(owner.WindowHandle).Except(existing).Single(handle => handle != window);
                    AssertAffinity(window, expected);
                    AssertAffinity(shadowWindow, expected);
                    AssertAffinity(owner.WindowHandle, ownerAffinity);
                }

                if (!existing.SetEquals(OwnedWindows(owner.WindowHandle)))
                    throw new InvalidOperationException("Popup disposal must also destroy its shadow window.");
                Console.WriteLine($"PASS owner=0x{ownerAffinity:X} bitmap={bitmap} policy={policy} popup=0x{expected:X} shadow=0x{expected:X}");
            }
        }
    }

    private static void AssertAffinity(nint window, uint expected)
    {
        if (!GetWindowDisplayAffinity(window, out var affinity))
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        if (affinity != expected)
            throw new InvalidOperationException($"Window {window} has affinity 0x{affinity:X}, expected 0x{expected:X}.");
    }

    private static unsafe HashSet<nint> OwnedWindows(nint owner)
    {
        var result = new HashSet<nint>();
        var state = GCHandle.Alloc((Owner: owner, Windows: result));
        try
        {
            var thread = GetWindowThreadProcessId(owner, out _);
            if (thread == 0) throw new Win32Exception();
            _ = EnumThreadWindows(thread, &CollectOwnedWindow, GCHandle.ToIntPtr(state));
            return result;
        }
        finally { state.Free(); }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    private static int CollectOwnedWindow(nint window, nint data)
    {
        const uint getOwner = 4;
        var (owner, windows) = ((nint Owner, HashSet<nint> Windows))GCHandle.FromIntPtr(data).Target!;
        if (GetWindow(window, getOwner) == owner)
            windows.Add(window);
        return 1;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowDisplayAffinity(nint window, out uint affinity);

    [LibraryImport("user32.dll")] private static partial nint GetWindow(nint window, uint command);
    [LibraryImport("user32.dll")] private static unsafe partial int EnumThreadWindows(uint thread, delegate* unmanaged[Stdcall]<nint, nint, int> callback, nint data);
    [LibraryImport("user32.dll", SetLastError = true)] private static partial uint GetWindowThreadProcessId(nint window, out uint processId);
}
