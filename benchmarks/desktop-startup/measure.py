"""Measure process launch to the first visible marker on a Windows desktop."""

import argparse
import ctypes as c
from ctypes import wintypes as w
import json
import math
from pathlib import Path
import random
import statistics
import subprocess
import time

user = c.WinDLL("user32", use_last_error=True)
gdi = c.WinDLL("gdi32", use_last_error=True)
EnumCallback = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
user.EnumWindows.argtypes = [EnumCallback, w.LPARAM]
user.GetWindowThreadProcessId.argtypes = [w.HWND, c.POINTER(w.DWORD)]
user.IsWindowVisible.argtypes = [w.HWND]
user.GetWindowTextW.argtypes = [w.HWND, w.LPWSTR, c.c_int]
user.GetDpiForWindow.argtypes = [w.HWND]
user.GetDpiForWindow.restype = w.UINT
user.ClientToScreen.argtypes = [w.HWND, c.POINTER(w.POINT)]
user.WindowFromPoint.argtypes = [w.POINT]
user.WindowFromPoint.restype = w.HWND
user.GetAncestor.argtypes = [w.HWND, w.UINT]
user.GetAncestor.restype = w.HWND
user.GetDC.argtypes = [w.HWND]
user.GetDC.restype = w.HDC
user.ReleaseDC.argtypes = [w.HWND, w.HDC]
user.PostMessageW.argtypes = [w.HWND, w.UINT, w.WPARAM, w.LPARAM]
user.SetWindowPos.argtypes = [w.HWND, w.HWND, c.c_int, c.c_int, c.c_int, c.c_int, w.UINT]
gdi.GetPixel.argtypes = [w.HDC, c.c_int, c.c_int]
gdi.GetPixel.restype = w.DWORD

CASES = {
    "duxel-jit": "DuxelProbe.exe",
    "duxel-aot": "DuxelProbe.exe",
    "avalonia-jit": "AvaloniaProbe.exe",
    "avalonia-aot": "AvaloniaProbe.exe",
    "wpf-jit": "WpfProbe.exe",
}


def find_window(pid):
    found = None

    @EnumCallback
    def match(window, _):
        nonlocal found
        window_pid = w.DWORD()
        user.GetWindowThreadProcessId(window, c.byref(window_pid))
        if window_pid.value == pid and user.IsWindowVisible(window):
            text = c.create_unicode_buffer(128)
            user.GetWindowTextW(window, text, len(text))
            if text.value == "Desktop startup probe":
                found = window
                return False
        return True

    user.EnumWindows(match, 0)
    return found


def marker_on_screen(window, desktop):
    scale = user.GetDpiForWindow(window) / 96
    origin = w.POINT()
    if not scale or not user.ClientToScreen(window, c.byref(origin)):
        return None

    for y in (38, 48, 58, 68, 78, 88):
        for x in (38, 48, 58, 68):
            point = w.POINT(origin.x + round(x * scale), origin.y + round(y * scale))
            pixel = gdi.GetPixel(desktop, point.x, point.y)
            red, green, blue = pixel & 255, (pixel >> 8) & 255, (pixel >> 16) & 255
            if green > 125 and green - red > 80 and green - blue > 55:
                if user.GetAncestor(user.WindowFromPoint(point), 2) == window:
                    return [red, green, blue]
    return None


def launch(executable, desktop):
    start = time.perf_counter()
    process = subprocess.Popen([executable], cwd=executable.parent)
    window = None
    try:
        while time.perf_counter() - start < 15:
            if process.poll() is not None:
                raise RuntimeError(f"{executable} exited with {process.returncode} before painting")
            if not window:
                window = find_window(process.pid)
                if window and not user.SetWindowPos(window, c.c_void_p(-1), 0, 0, 0, 0, 0x13):
                    raise c.WinError(c.get_last_error())
            if window and (rgb := marker_on_screen(window, desktop)):
                elapsed = (time.perf_counter() - start) * 1000
                if not user.PostMessageW(window, 0x0010, 0, 0) or process.wait(timeout=10):
                    raise RuntimeError(f"{executable} did not close cleanly")
                return {"milliseconds": round(elapsed, 3), "markerRgb": rgb}
            time.sleep(0.002)
        raise TimeoutError(f"{executable.name}: visible HWND={window}; marker was not observed")
    finally:
        if process.poll() is None:
            process.kill()
            process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("root", type=Path, help="root of the five case directories")
    parser.add_argument("output", type=Path)
    parser.add_argument("--trials", type=int, default=15)
    parser.add_argument("--warmups", type=int, default=2)
    args = parser.parse_args()
    if args.trials < 1 or args.warmups < 0:
        parser.error("use at least one trial and zero or more warm-ups")

    cases = {
        name: args.root.resolve() / name / "publish" / filename
        for name, filename in CASES.items()
    }
    for file in cases.values():
        if not file.is_file():
            raise FileNotFoundError(file)

    user.SetProcessDpiAwarenessContext(c.c_void_p(-4))
    desktop = user.GetDC(None)
    if not desktop:
        raise c.WinError(c.get_last_error())
    order = list(cases)
    randomizer = random.Random(20261201)
    rounds = []
    failed_rounds = []
    try:
        while len(rounds) < args.warmups + args.trials:
            randomizer.shuffle(order)
            samples = {}
            try:
                for name in order:
                    samples[name] = launch(cases[name], desktop)
                    time.sleep(0.15)
            except TimeoutError as error:
                failed_rounds.append({"case": name, "reason": str(error), "completed": list(samples)})
                print(f"Discarded incomplete round: {name}: {error}", flush=True)
                if len(failed_rounds) > 3:
                    raise RuntimeError("Repeated desktop timeouts. Confirm the windows are visible.") from error
                continue
            rounds.append({"warmup": len(rounds) < args.warmups, "samples": samples})
            print(f"Completed round {len(rounds)}/{args.warmups + args.trials}", flush=True)
    finally:
        user.ReleaseDC(None, desktop)

    summary = {}
    for name, executable in cases.items():
        values = sorted(row["samples"][name]["milliseconds"] for row in rounds if not row["warmup"])
        payload = [file for file in executable.parent.rglob("*") if file.is_file() and file.suffix.lower() != ".pdb"]
        summary[name] = {
            "trials": len(values),
            "p50_ms": round(statistics.median(values), 3),
            "p90_ms": values[math.ceil(0.9 * len(values)) - 1],
            "min_ms": values[0],
            "max_ms": values[-1],
            "executable_bytes": executable.stat().st_size,
            "publish_bytes": sum(file.stat().st_size for file in payload),
            "publish_files": len(payload),
        }
    result = {"summary": summary, "rounds": rounds, "failed_rounds": failed_rounds}
    args.output.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
