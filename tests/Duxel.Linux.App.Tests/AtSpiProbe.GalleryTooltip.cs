using System.Diagnostics;
using System.Runtime.InteropServices;

internal static unsafe partial class AtSpiProbe
{
    private static void VerifyGalleryLabelAnnouncements(nint window, Func<string, nint, int?, NativeObject> required,
        Action<string, int> waitForRemoval, List<string> checks)
    {
        const int labelRole = 29;
        const int buttonRole = 43;
        const int switchRole = 62;
        const int tooltipRole = 64;
        const int focusableState = 11;
        const string caption = "항상 표시하는 라벨";
        const string tooltip = "필터 옵션";
        using var speech = new EventWatch(announcements: true) { AnnouncementSource = window };
        var announcement = new NativeAnnouncementEvent(2, 0, caption);
        int AnnouncementCount() => speech.Announcements.Count(item => item.Message == caption);

        using var search = required("갤러리 메뉴 검색", window, null);
        using var editor = new NativeObject(atspi_accessible_get_editable_text_iface(search.Value));
        if (!SetText(editor.Value, "Label"))
            throw new InvalidOperationException("The Gallery menu search must accept the Material Label query.");
        using var route = required("Label · Material 3", window, buttonRole);
        InvokeNamed(route, "click");
        using var initial = required(caption, window, labelRole);
        Wait(() => speech.Announcements.Contains(announcement), "Assertive Material label announcement");
        speech.Check();
        if (HasState(initial.Value, focusableState) || AnnouncementCount() != 1)
            throw new InvalidOperationException("The visible passive label must announce once without taking focus.");
        checks.Add("AT-SPI reports an assertive announcement for a newly visible passive Material label.");

        using var anchor = required("옵션 더 보기", window, buttonRole);
        using var overlap = required("라벨과 겹치기", window, switchRole);
        Reveal(anchor);
        InvokeNamed(anchor, "click");
        using var separate = required(tooltip, window, tooltipRole);
        using var stillVisible = required(caption, window, labelRole);
        InvokeNamed(anchor, "click");
        waitForRemoval(tooltip, tooltipRole);
        if (AnnouncementCount() != 1)
            throw new InvalidOperationException("A separated tooltip must not repeat an existing label announcement.");
        checks.Add("Opening and closing a separated tooltip leaves the visible label announcement quiet.");

        InvokeNamed(overlap, "toggle");
        InvokeNamed(anchor, "click");
        using var covering = required(tooltip, window, tooltipRole);
        waitForRemoval(caption, labelRole);
        InvokeNamed(anchor, "click");
        waitForRemoval(tooltip, tooltipRole);
        using var restored = required(caption, window, labelRole);
        Wait(() => AnnouncementCount() >= 2, "Restored Material label announcement");
        speech.Check();
        if (AnnouncementCount() != 2 || speech.Announcements.Count(item => item == announcement) != 2
            || initial.Value == restored.Value || HasState(restored.Value, focusableState))
            throw new InvalidOperationException("The restored label must announce again with its own passive native object.");
        checks.Add("Restoring an obscured Material label publishes a new AT-SPI object and one new announcement.");
    }

    private static void VerifyGalleryTooltip(nint window, Func<string, nint, int?, NativeObject> required,
        List<string> checks, nuint? nativeWindow)
    {
        const int buttonRole = 43;
        const int tooltipRole = 64;
        const int defunctState = 6;
        const int focusableState = 11;
        const int hasTooltipState = 13;
        const int showingState = 25;
        const string caption = "코드에서 표시 여부를 직접 정하는 Tooltip입니다.";

        using var toggle = required("Tooltip 표시 전환", window, buttonRole);
        Reveal(toggle);
        using var target = required("제어 대상", window, buttonRole);
        using var label = required("세부 정보", window, buttonRole);
        using var watch = new EventWatch(tooltipLifecycle : true) { TooltipTarget = target.Value };
        using var speech = new EventWatch(announcements: true) { AnnouncementSource = window };

        if (Description(target.Value) != caption || !HasState(target.Value, hasTooltipState) || Count(target.Value) != 0)
            throw new InvalidOperationException("Hidden Tooltip must describe its target without a child object.");
        if (Description(label.Value).Length != 0 || !HasState(label.Value, hasTooltipState) || Count(label.Value) != 0)
            throw new InvalidOperationException("Tooltip in Label mode must provide the target name without duplicate description.");
        checks.Add("AT-SPI exposes hidden Tooltip descriptions and Label mode without a surface child.");

        using var first = Open(1);
        checks.Add("AT-SPI receives one child addition for the visible, nonfocusable ToolTip under its actual target.");
        Close(first, 2);
        checks.Add("AT-SPI receives one child removal and the old surface becomes defunct while target help remains.");

        using var second = Open(3);
        if (first.Value == second.Value)
            throw new InvalidOperationException("Reopening the Tooltip must publish a new native object.");
        Close(second, 4);
        checks.Add("Reopening gets a new AT-SPI object and both lifecycles deliver exactly one addition and removal.");
        var announcement = new NativeAnnouncementEvent(2, 0, caption);
        Wait(() => speech.Announcements.Count(item => item == announcement) >= 2, "Assertive Tooltip announcements");
        speech.Check();
        if (speech.Announcements.Count(item => item.Message == caption) != 2)
            throw new InvalidOperationException("Each visible Tooltip must announce its name once per opening.");
        checks.Add("AT-SPI announces a Tooltip by name once per opening with assertive priority.");

        if (nativeWindow is { } xid)
            VerifyAutomaticTooltip(window, required, checks, xid, watch);

        NativeObject Open(int eventCount)
        {
            InvokeNamed(toggle, "click");
            Wait(() => watch.TooltipChildren.Count >= eventCount, "Tooltip child addition");
            watch.Check();
            speech.Check();
            if (watch.TooltipChildren.Count != eventCount
                || watch.TooltipChildren[^1] != ("object:children-changed:add", 0) || ChildCount() != 1)
                throw new InvalidOperationException("The visible Tooltip must add exactly one child at position zero.");
            var surface = Child(target.Value, 0);
            try
            {
                if (Name(surface.Value) != caption || Role(surface.Value) != tooltipRole
                    || !HasState(surface.Value, showingState) || HasState(surface.Value, focusableState))
                    throw new InvalidOperationException("The Tooltip surface has invalid native name, role or state.");
                return surface;
            }
            catch
            {
                surface.Dispose();
                throw;
            }
        }

        void Close(NativeObject surface, int eventCount)
        {
            InvokeNamed(toggle, "click");
            Wait(() => watch.TooltipChildren.Count >= eventCount && HasState(surface.Value, defunctState),
                "Tooltip child removal and defunct state");
            watch.Check();
            if (watch.TooltipChildren.Count != eventCount
                || watch.TooltipChildren[^1] != ("object:children-changed:remove", 0) || ChildCount() != 0
                || Description(target.Value) != caption || !HasState(target.Value, hasTooltipState))
                throw new InvalidOperationException("Closing the Tooltip must remove one child and preserve the target help.");
        }

        int ChildCount()
        {
            atspi_accessible_clear_cache(target.Value);
            return Count(target.Value);
        }
    }

    private static void VerifyGalleryFocusableTooltip(nint window, Func<string, nint, int?, NativeObject> required,
        Action<string, int> waitForRemoval, List<string> checks)
    {
        const int buttonRole = 43;
        const int tooltipRole = 64;
        const int focusedState = 12;
        const int modalState = 16;
        const string caption = "필터 옵션";
        using var watch = new EventWatch(announcements: true) { AnnouncementSource = window };
        using var focus = new EventWatch(focusGains: true);
        using var trigger = required("옵션 더 보기", window, buttonRole);
        Reveal(trigger);
        InvokeNamed(trigger, "click");
        using var surface = required(caption, window, tooltipRole);
        using var action = required("적용", surface.Value, buttonRole);
        Wait(() => HasState(action.Value, focusedState) && watch.Announcements.Contains(new(2, 0, caption)),
            "Focusable Material Tooltip action and announcement");
        watch.Check();
        if (!HasState(surface.Value, modalState) || watch.Announcements.Count(a => a.Message == caption) != 1)
            throw new InvalidOperationException("The focusable Tooltip must expose its native role and emit a single announcement.");
        checks.Add("The Material Tooltip keeps its native role, focuses its action and announces its localized name once.");
        Wait(() => focus.FocusGains.Contains(action.Value), "AT-SPI focus event on the newly published Tooltip action");
        focus.Check();
        if (focus.FocusGains.Count(source => source == action.Value) != 1)
            throw new InvalidOperationException("The newly focused Tooltip action must send one focus gain event.");
        checks.Add("A Tooltip action created with focus publishes one native AT-SPI focus gain event.");
        InvokeNamed(action, "click");
        waitForRemoval(caption, tooltipRole);
        using var saved = required("변경 사항을 저장했습니다", window, null);
        checks.Add("AT-SPI can invoke the focused Tooltip action and the closed Tooltip is removed.");

        using var automaticTrigger = required(caption, window, buttonRole);
        Reveal(automaticTrigger);
        using var component = new NativeObject(atspi_accessible_get_component_iface(automaticTrigger.Value));
        nint error = 0;
        var accepted = atspi_component_grab_focus(component.Value, &error);
        Error(ref error);
        if (accepted == 0)
            throw new InvalidOperationException("The default rich tooltip's anchor refused native accessibility focus.");
        using var automaticSurface = required(caption, window, tooltipRole);
        using var automaticAction = required("적용", automaticSurface.Value, buttonRole);
        Wait(() => HasState(automaticAction.Value, focusedState) && HasState(automaticSurface.Value, modalState),
            "Automatic Material Tooltip focus from AT-SPI");
        InvokeNamed(automaticAction, "click");
        waitForRemoval(caption, tooltipRole);
        checks.Add("An AT-SPI focus request transfers to a default rich Tooltip action without an explicit focusable option.");

        if (Environment.GetEnvironmentVariable("DUXEL_TEST_SCREEN_READER_BUS") is { } privateBus)
        {
            VerifyScreenReaderTooltip(window, required, waitForRemoval, checks, privateBus);
        }
    }

    private static void VerifyScreenReaderTooltip(nint window, Func<string, nint, int?, NativeObject> required,
        Action<string, int> waitForRemoval, List<string> checks, string privateBus)
    {
        if (privateBus.Length == 0 || privateBus != Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS")
            || Environment.GetEnvironmentVariable("GSETTINGS_BACKEND") != "memory")
            throw new InvalidOperationException("The screen reader test requires an isolated session bus with in-memory settings.");

        const int buttonRole = 43;
        const int tooltipRole = 64;
        const int focusedState = 12;
        const int modalState = 16;
        const string caption = "필터 옵션";
        using var trigger = required(caption, window, buttonRole);
        Reveal(trigger);
        try
        {
            InvokeNamed(trigger, "click");
            using var surface = required(caption, window, tooltipRole);
            using var action = required("적용", surface.Value, buttonRole);
            if (HasState(surface.Value, modalState) || HasState(action.Value, focusedState))
                throw new InvalidOperationException("The tooltip must initially be passive.");

            SetScreenReader(true);
            Wait(() =>
            {
                atspi_accessible_clear_cache(surface.Value);
                atspi_accessible_clear_cache(action.Value);
                return HasState(surface.Value, modalState) && HasState(action.Value, focusedState);
            }, "A live screen reader status change focuses the actionable tooltip");
            checks.Add("AT-SPI ScreenReaderEnabled moves focus to the action in an already visible default Tooltip.");

            SetScreenReader(false);
            InvokeNamed(action, "click");
            waitForRemoval(caption, tooltipRole);
            InvokeNamed(trigger, "click");
            using var reopened = required(caption, window, tooltipRole);
            using var reopenedAction = required("적용", reopened.Value, buttonRole);
            if (HasState(reopened.Value, modalState) || HasState(reopenedAction.Value, focusedState))
                throw new InvalidOperationException("The tooltip must reopen passively when the screen reader is disabled.");
            InvokeNamed(reopenedAction, "click");
            waitForRemoval(caption, tooltipRole);
            checks.Add("Disabling ScreenReaderEnabled restores passive opening for the next Tooltip.");
        }
        finally
        {
            SetScreenReader(false);
        }

        void SetScreenReader(bool enabled)
        {
            var start = new ProcessStartInfo("gdbus") { UseShellExecute = false };
            string[] arguments = ["call", "--address", privateBus, "--dest", "org.a11y.Bus", "--object-path", "/org/a11y/bus",
                "--method", "org.freedesktop.DBus.Properties.Set", "org.a11y.Status", "ScreenReaderEnabled",
                enabled ? "<true>" : "<false>"];
            foreach (var argument in arguments)
                start.ArgumentList.Add(argument);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("gdbus could not start.");
            if (!process.WaitForExit(5000))
            {
                process.Kill();
                throw new TimeoutException("Changing ScreenReaderEnabled on the private session bus timed out.");
            }
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Setting ScreenReaderEnabled on the private session bus exited with code {process.ExitCode}.");
        }
    }

    private static void VerifyAutomaticTooltip(nint window, Func<string, nint, int?, NativeObject> required,
        List<string> checks, nuint xid, EventWatch watch)
    {
        const int buttonRole = 43;
        const int tooltipRole = 64;
        const int defunctState = 6;
        const int focusedState = 12;
        const nuint escape = 0xff1b;
        const nuint tab = 0xff09;
        const uint shiftMask = 1;

        using var target = required("설명 대상", window, buttonRole);
        Reveal(target);
        var description = Description(target.Value);
        watch.TooltipTarget = target.Value;
        watch.TooltipChildren.Clear();
        using var component = new NativeObject(atspi_accessible_get_component_iface(target.Value));
        nint error = 0;
        var focused = atspi_component_grab_focus(component.Value, &error);
        Error(ref error);
        if (focused == 0)
            throw new InvalidOperationException("AT-SPI could not focus the Gallery Tooltip target.");

        using var peer = new NativePeer(xid);
        using var first = WaitForOpen(1);
        peer.KeyBurst([escape]);
        WaitForClose(first, 2);
        var suppressed = Stopwatch.StartNew();
        while (suppressed.ElapsedMilliseconds < 750)
        {
            Pump();
            Thread.Sleep(10);
        }
        watch.Check();
        if (!IsFocused() || watch.TooltipChildren.Count != 2 || ReadChildCount() != 0
            || Description(target.Value) != description)
            throw new InvalidOperationException("Escape must suppress the Tooltip while retaining focus and target help.");
        checks.Add("X11 Escape closes the automatic Tooltip without moving focus or immediately reopening it.");

        peer.KeyBurst([tab]);
        Wait(() => !IsFocused(), "Tab moves away from the automatic Tooltip target");
        peer.Key(true, tab, shiftMask);
        peer.Key(false, tab, shiftMask);
        using var second = WaitForOpen(3);
        if (first.Value == second.Value)
            throw new InvalidOperationException("Returning by keyboard must open a new ToolTip object.");
        peer.KeyBurst([escape]);
        WaitForClose(second, 4);
        checks.Add("X11 Tab and Shift+Tab renew the automatic Tooltip on keyboard return.");

        NativeObject WaitForOpen(int count)
        {
            Wait(() => watch.TooltipChildren.Count >= count && IsFocused(),
                "focused automatic Tooltip child");
            watch.Check();
            if (watch.TooltipChildren.Count != count || watch.TooltipChildren[^1] != ("object:children-changed:add", 0)
                || ReadChildCount() != 1)
                throw new InvalidOperationException("Keyboard focus must open exactly one ToolTip.");
            var surface = Child(target.Value, 0);
            if (Role(surface.Value) == tooltipRole && Name(surface.Value) == description)
                return surface;
            surface.Dispose();
            throw new InvalidOperationException("Keyboard-opened ToolTip must expose the target's help text.");
        }

        void WaitForClose(NativeObject surface, int count)
        {
            Wait(() => watch.TooltipChildren.Count >= count && HasState(surface.Value, defunctState),
                "X11 Escape retires the automatic Tooltip");
            watch.Check();
            if (watch.TooltipChildren.Count != count || watch.TooltipChildren[^1] != ("object:children-changed:remove", 0)
                || ReadChildCount() != 0)
                throw new InvalidOperationException("X11 Escape must remove exactly one ToolTip.");
        }

        int ReadChildCount()
        {
            atspi_accessible_clear_cache(target.Value);
            return Count(target.Value);
        }

        bool IsFocused()
        {
            atspi_accessible_clear_cache(target.Value);
            return HasState(target.Value, focusedState);
        }
    }

    private static bool HasState(nint element, int state)
    {
        using var states = new NativeObject(atspi_accessible_get_state_set(element));
        return atspi_state_set_contains(states.Value, state) != 0;
    }

    private static string Description(nint element)
    {
        nint error = 0;
        var description = atspi_accessible_get_description(element, &error);
        try
        {
            Error(ref error);
            return Marshal.PtrToStringUTF8(description) ?? throw new InvalidDataException("No accessible description.");
        }
        finally
        {
            if (description != 0)
                g_free(description);
        }
    }
}
