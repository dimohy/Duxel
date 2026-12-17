const cursors = ["default", "text", "move", "ns-resize", "ew-resize", "nesw-resize", "nwse-resize", "pointer", "not-allowed"];
const keys = {
    ArrowUp: "UpArrow", ArrowLeft: "LeftArrow", ArrowRight: "RightArrow", ArrowDown: "DownArrow",
    NumpadEnter: "Enter", Backspace: "Backspace", Delete: "Delete", Enter: "Enter", Escape: "Escape", Space: "Space",
    Tab: "Tab", End: "End", Home: "Home", PageUp: "PageUp", PageDown: "PageDown", Insert: "Insert",
    ContextMenu: "ContextMenu", Period: "Period"
};
const mods = e => Number(e.ctrlKey || e.metaKey) | (e.shiftKey << 1) | (e.altKey << 2) | (e.metaKey << 3);

// Let the browser and OS decide which of these shortcuts are available.
// In particular, forwarding Alt+Left/Right also navigates Gallery detail views.
function browserShortcut(e) {
    if (e.key === "BrowserBack" || e.key === "BrowserForward" ||
        ["F5", "F6", "F11", "F12"].includes(e.code)) return true;
    if (e.altKey)
        return !e.ctrlKey && !e.metaKey && !e.getModifierState("AltGraph") &&
            ["KeyD", "ArrowLeft", "ArrowRight", "Home", "F4"].includes(e.code);
    if (e.metaKey && (e.code === "BracketLeft" || e.code === "BracketRight")) return true;
    return (e.ctrlKey || e.metaKey) &&
        (/^Key[DEFGHJKLNOPRSTUW]$/.test(e.code) || ["Tab", "PageUp", "PageDown", "F4"].includes(e.code));
}

export function connectInput(canvas, host, requestFrame, signal, flush, contacts) {
    const ime = document.createElement("textarea");
    ime.className = "duxel-ime";
    ime.tabIndex = -1;
    ime.autocomplete = "off";
    ime.spellcheck = false;
    ime.setAttribute("aria-label", canvas.getAttribute("aria-label") || "Duxel");
    canvas.after(ime);
    signal.addEventListener("abort", () => ime.remove());
    let editing = false, composing = false, committed = "", active = null, copyEvent;

    // A soft keyboard can shrink the visual viewport without resizing the
    // layout viewport. Keep the active editor and the game controls above it.
    // Leave desktop zoom and pinch gestures alone.
    const viewport = window.visualViewport;
    function fitEditor() {
        const style = document.body.style;
        if (editing && viewport?.scale === 1 && viewport.height > 0 && viewport.height < innerHeight)
            style.setProperty("--duxel-visible-height", viewport.height + "px");
        else style.removeProperty("--duxel-visible-height");
    }
    viewport?.addEventListener("resize", fitEditor, { signal });
    signal.addEventListener("abort", () => document.body.style.removeProperty("--duxel-visible-height"));

    function focus() {
        const target = editing ? ime : canvas;
        if (document.activeElement !== target) target.focus({ preventScroll: true });
    }

    // Only screens that opt into right-button camera motion request pointer lock.
    // If a browser declines it, pointer capture still delivers movement within the desktop.
    let drag = null;
    function endDrag(cancelled) {
        if (!drag) return;
        host.EndRelative(cancelled);
        if (cancelled) {
            host.Pointer(drag.x, drag.y, 0, 0, 0, 0, false);
            active = null;
        }
        drag = null;
        if (document.pointerLockElement === canvas) document.exitPointerLock();
        requestFrame();
    }
    document.addEventListener("pointerlockchange", () => {
        if (document.pointerLockElement === canvas) {
            if (drag) drag.locked = true;
            else document.exitPointerLock(); // released before permission arrived
        } else if (drag?.locked) endDrag(true);
    }, { signal });

    // A game can claim several touches at once. Fingers targeting regular widgets
    // continue to use the normal single-contact editing and scroll path.
    const claimed = new Set();
    function contact(e) {
        const down = e.type === "pointerdown";
        if (!down && !claimed.has(e.pointerId)) return false;
        if (e.type === "pointerleave") return true;
        const bounds = canvas.getBoundingClientRect();
        const phase = down ? 0 : e.type === "pointermove" ? 1 : e.type === "pointerup" ? 2 : 3;
        const handled = contacts.contact(e.pointerId, phase, e.clientX - bounds.left, e.clientY - bounds.top, e.timeStamp);
        if (down) {
            if (!handled) return false;
            claimed.add(e.pointerId);
            canvas.setPointerCapture(e.pointerId);
        } else if (phase >= 2) claimed.delete(e.pointerId);
        if (e.cancelable) e.preventDefault();
        if (phase === 2) flush();
        else requestFrame();
        return true;
    }
    function pointer(e) {
        if (contacts && e.pointerType === "touch" && contact(e)) return;
        if (!e.isPrimary || (active !== null && e.pointerId !== active)) return;
        // Side buttons belong to session history, including when it has no next entry.
        if (e.pointerType === "mouse" && (e.button === 3 || e.button === 4)) return;
        if (e.type === "pointercancel" || e.type === "lostpointercapture") {
            if (active === null) return;
            active = null;
            endDrag(true);
            host.CancelPointer();
            requestFrame();
            return;
        }
        const bounds = canvas.getBoundingClientRect();
        const x = drag?.x ?? e.clientX - bounds.left, y = drag?.y ?? e.clientY - bounds.top;
        if (e.type === "pointerdown") {
            active = e.pointerId;
            canvas.setPointerCapture(active);
            ime.style.left = Math.max(0, e.clientX) + "px";
            ime.style.top = Math.max(0, e.clientY) + "px";
            focus();
            e.preventDefault();
        }
        if (e.type === "pointerup") active = null;
        if (!drag && e.pointerType === "mouse" && e.button === 2 && (e.buttons & 2) && host.BeginRelative()) {
            drag = { x, y, locked: false };
            canvas.requestPointerLock?.()?.catch(() => { /* Continue with regular pointer capture. */ });
        } else if (drag) {
            if (!(e.buttons & 2)) endDrag(false);
            else if (e.type === "pointermove") host.MoveRelative(Math.round(e.movementX), Math.round(e.movementY));
        }
        const outside = e.type === "pointerleave" && active === null;
        host.Pointer(outside ? -1000 : x, outside ? -1000 : y, e.buttons & 7,
            0, 0, mods(e), e.pointerType === "touch" || e.pointerType === "pen");
        // Commit focus within the gesture. Mobile keyboards may ignore focus
        // deferred until the next animation frame.
        if (e.type === "pointerup" && e.pointerType === "touch") flush();
        else requestFrame();
    }
    for (const type of ["pointerdown", "pointerup", "pointermove", "pointercancel", "lostpointercapture", "pointerleave"])
        canvas.addEventListener(type, pointer, { signal });
    canvas.addEventListener("contextmenu", e => e.preventDefault(), { signal });
    canvas.addEventListener("wheel", e => {
        if (e.ctrlKey || e.metaKey) return; // browser zoom, including trackpad pinch
        const unit = e.deltaMode === 1 ? 1 / 3 : e.deltaMode === 2 ? 8 : .01;
        const bounds = canvas.getBoundingClientRect();
        host.Pointer(e.clientX - bounds.left, e.clientY - bounds.top, e.buttons & 7, -e.deltaX * unit, -e.deltaY * unit, mods(e), false);
        requestFrame();
        e.preventDefault();
    }, { passive: false, signal });

    const held = new Set();
    function key(e) {
        if (e.target !== canvas && e.target !== ime) return;
        if (editing && (e.isComposing || composing || e.keyCode === 229)) return;
        const down = e.type === "keydown";
        // Release a key delivered to the app even if modifiers changed in the meantime.
        if (down ? browserShortcut(e) : !held.delete(e.code)) return;
        const code = keys[e.code] || (/^Key[A-Z]$/.test(e.code) ? e.code.slice(3) :
            /^F([1-9]|1[0-2])$/.test(e.code) ? e.code : "");
        const shortcut = (e.ctrlKey || e.metaKey) && !e.altKey;
        if (down && shortcut && ["V", "X", "C"].includes(code) && editing) return;
        if (code || /^(Shift|Control|Alt|Meta)/.test(e.code)) {
            if (down) held.add(e.code);
            host.Key(code, down, mods(e), e.repeat);
            requestFrame();
        }
        // Text comes from beforeinput/input, with one commit per IME composition.
        if (code && (e.key.length > 1 && code !== "Space" || !editing || shortcut))
            e.preventDefault();
    }
    document.addEventListener("keydown", key, { signal });
    document.addEventListener("keyup", key, { signal });
    function insert(text, paste = false) {
        if (text) {
            host.InsertText(text, paste);
            requestFrame();
        }
        ime.value = "";
    }
    ime.addEventListener("compositionstart", () => { composing = true; committed = ""; }, { signal });
    ime.addEventListener("compositionupdate", e => {
        host.Compose(e.data || "");
        requestFrame();
    }, { signal });
    ime.addEventListener("compositionend", e => {
        host.Compose("");
        requestFrame();
        composing = false;
        committed = e.data;
        insert(committed);
        setTimeout(() => { committed = ""; }, 0);
    }, { signal });
    // Software keyboards can send editing intents without physical key codes.
    // Hardware keys handled in key() already prevent the corresponding default.
    function editKey(e) {
        switch (e.inputType) {
            case "deleteContentBackward": return "Backspace";
            case "deleteContentForward": return "Delete";
            case "insertParagraph": case "insertLineBreak": return "Enter";
            default: return "";
        }
    }
    function virtualKey(code) {
        host.Key(code, true, 0, false);
        host.Key(code, false, 0, false);
        ime.value = "";
        requestFrame();
    }
    ime.addEventListener("beforeinput", e => {
        if (!editing || composing || e.isComposing || !e.cancelable) return;
        const code = editKey(e);
        if (!code) return;
        e.preventDefault();
        virtualKey(code);
    }, { signal });
    ime.addEventListener("input", e => {
        if (e.isComposing || composing) return;
        const code = editKey(e);
        if (code) { virtualKey(code); return; }
        const text = e.data ?? ime.value;
        if (committed && text === committed) { committed = ""; ime.value = ""; return; }
        insert(text);
    }, { signal });
    ime.addEventListener("paste", e => {
        e.preventDefault();
        insert(e.clipboardData.getData("text/plain"), true);
    }, { signal });
    for (const type of ["copy", "cut"]) {
        ime.addEventListener(type, e => {
            e.preventDefault();
            const code = type === "cut" ? "X" : "C";
            copyEvent = e;
            host.Key(code, true, 1, false);
            host.Key(code, false, 0, false);
            try { flush(); }
            finally { copyEvent = null; }
        }, { signal });
    }
    function releaseInput() {
        claimed.clear();
        held.clear();
        contacts?.cancel();
        active = null;
        endDrag(true);
        composing = false;
        host.Blur();
        requestFrame();
    }
    document.addEventListener("visibilitychange", () => {
        if (document.hidden) releaseInput();
    }, { signal });
    window.addEventListener("blur", releaseInput, { signal });
    window.addEventListener("focus", () => { focus(); requestFrame(); }, { signal });

    return {
        caret(x, y) {
            const bounds = canvas.getBoundingClientRect();
            ime.style.left = Math.max(0, Math.min(innerWidth - 2, bounds.left + x)) + "px";
            ime.style.top = Math.max(0, Math.min(innerHeight - 2, bounds.top + y)) + "px";
        },
        setCursor(type, text) {
            const cursor = drag ? "none" : cursors[type] || "default";
            if (canvas.style.cursor !== cursor) canvas.style.cursor = cursor;
            if (editing !== text) { editing = text; fitEditor(); focus(); }
        },
        async readClipboard(request) {
            let value;
            try {
                value = await navigator.clipboard.readText();
            } catch (error) {
                if (signal.aborted) return;
                if (error.name !== "NotAllowedError" && error.name !== "NotFoundError") throw error;
                // Never substitute text from an older copy after a denied read.
                console.warn("Paste unavailable. Use the browser's Paste command or Ctrl+V.");
                value = "";
            }
            if (!signal.aborted) {
                host.CompletePaste(value, request);
                requestFrame();
            }
        },
        copy(text) {
            if (copyEvent) copyEvent.clipboardData.setData("text/plain", text);
            else if (navigator.clipboard) navigator.clipboard.writeText(text).catch(() => { /* internal clipboard remains available */ });
        }
    };
}
