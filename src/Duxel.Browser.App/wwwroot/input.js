const cursors = ["default", "text", "move", "ns-resize", "ew-resize", "nesw-resize", "nwse-resize", "pointer", "not-allowed"];
const keys = {
    ArrowUp: "UpArrow", ArrowLeft: "LeftArrow", ArrowRight: "RightArrow", ArrowDown: "DownArrow",
    NumpadEnter: "Enter", Backspace: "Backspace", Delete: "Delete", Enter: "Enter", Escape: "Escape", Space: "Space",
    Tab: "Tab", End: "End", Home: "Home", PageUp: "PageUp", PageDown: "PageDown", Insert: "Insert",
    ContextMenu: "ContextMenu"
};
const mods = e => Number(e.ctrlKey || e.metaKey) | (e.shiftKey << 1) | (e.altKey << 2) | (e.metaKey << 3);

export function connectInput(canvas, host, requestFrame, signal, flush) {
    const ime = document.createElement("textarea");
    ime.className = "duxel-ime";
    ime.tabIndex = -1;
    ime.autocomplete = "off";
    ime.spellcheck = false;
    ime.setAttribute("aria-label", canvas.getAttribute("aria-label") || "Duxel");
    canvas.after(ime);
    signal.addEventListener("abort", () => ime.remove());
    let editing = false, composing = false, committed = "", active = null, copyEvent;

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

    function pointer(e) {
        if (!e.isPrimary || (active !== null && e.pointerId !== active)) return;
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
        if (e.type === "pointerup" || e.type === "pointercancel") active = null;
        if (!drag && e.pointerType === "mouse" && e.button === 2 && (e.buttons & 2) && host.BeginRelative()) {
            drag = { x, y, locked: false };
            canvas.requestPointerLock?.()?.catch(() => { /* Continue with regular pointer capture. */ });
        } else if (drag) {
            if (e.type === "pointercancel" || !(e.buttons & 2)) endDrag(e.type === "pointercancel");
            else if (e.type === "pointermove") host.MoveRelative(Math.round(e.movementX), Math.round(e.movementY));
        }
        const outside = e.type === "pointerleave" && active === null;
        host.Pointer(outside ? -1000 : x, outside ? -1000 : y, e.type === "pointercancel" ? 0 : e.buttons,
            0, 0, mods(e), e.pointerType !== "mouse");
        requestFrame();
    }
    for (const type of ["pointerdown", "pointerup", "pointermove", "pointercancel", "pointerleave"])
        canvas.addEventListener(type, pointer, { signal });
    canvas.addEventListener("contextmenu", e => e.preventDefault(), { signal });
    canvas.addEventListener("wheel", e => {
        const unit = e.deltaMode === 1 ? 1 / 3 : e.deltaMode === 2 ? 8 : .01;
        const bounds = canvas.getBoundingClientRect();
        host.Pointer(e.clientX - bounds.left, e.clientY - bounds.top, e.buttons, -e.deltaX * unit, -e.deltaY * unit, mods(e), false);
        requestFrame();
        e.preventDefault();
    }, { passive: false, signal });

    function key(e) {
        if (e.target !== canvas && e.target !== ime) return;
        if (editing && (e.isComposing || composing || e.keyCode === 229)) return;
        const code = keys[e.code] || (/^Key[A-Z]$/.test(e.code) ? e.code.slice(3) :
            /^F([1-9]|1[0-2])$/.test(e.code) ? e.code : "");
        const shortcut = (e.ctrlKey || e.metaKey) && !e.altKey;
        if (shortcut && ["V", "X", "C"].includes(code) && editing) return;
        if (shortcut && ["R", "L", "T", "W", "N"].includes(code)) return;
        if (code || /^(Shift|Control|Alt|Meta)/.test(e.code)) {
            host.Key(code, e.type === "keydown", mods(e), e.repeat);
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
    ime.addEventListener("input", e => {
        if (e.isComposing || composing) return;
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
    window.addEventListener("blur", () => {
        active = null;
        endDrag(true);
        composing = false;
        host.Blur();
        requestFrame();
    }, { signal });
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
            if (editing !== text) { editing = text; focus(); }
        },
        copy(text) {
            if (copyEvent) copyEvent.clipboardData.setData("text/plain", text);
            else if (navigator.clipboard) navigator.clipboard.writeText(text).catch(() => { /* internal clipboard remains available */ });
        }
    };
}
