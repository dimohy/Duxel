const messages = {
    en: ["Reconnecting", "The screen stopped. It will reopen in a moment.",
        "The screen stopped", "Restart to try again.", "Restart", "Reopen with WebGL 2"],
    ko: ["다시 연결하고 있어요", "화면이 멈춰서 곧 다시 엽니다.",
        "화면이 멈췄어요", "다시 시작해 주세요.", "다시 시작", "WebGL 2로 다시 열기"],
    ja: ["再接続しています", "画面が停止したため、まもなく開き直します。",
        "画面が停止しました", "もう一度開始してください。", "再開する", "WebGL 2で開き直す"],
    zh: ["正在重新连接", "画面已停止，即将重新打开。",
        "画面已停止", "请重新开始。", "重新开始", "使用 WebGL 2 重新打开"]
};

// The stack does not contain the message in every browser.
export function describe(error) {
    const { stack } = error, text = String(error);
    return !stack ? text : stack.includes(text) ? stack : text + "\n" + stack;
}

/**
 * Decide what a page does after an error. An isolated error is logged and the
 * next frame repaints everything. A lost device or a persistent error reloads
 * the page. When reloading doesn't help, the visitor gets a restart button.
 */
export function createRecovery(status, stop, repaint) {
    const key = "duxel/reloads" + location.pathname;
    const errorWindow = 10000, errorLimit = 5, burst = 250;
    const reloadWindow = 10 * 60000, reloadLimit = 2;
    let errors = [], stopped = false;

    // One bad frame can report many errors. Count each burst once.
    function tolerate(error) {
        if (stopped) return;
        const now = performance.now();
        if (!errors.length || now - errors.at(-1) >= burst) {
            errors = errors.filter(time => now - time < errorWindow);
            errors.push(now);
            if (errors.length >= errorLimit) {
                recover(error);
                return;
            }
            console.error(describe(error));
        }
        repaint();
    }

    function recover(error, automatic = true) {
        if (stopped) return;
        stopped = true;
        stop();
        console.error(describe(error));
        // Without storage there is no way to detect a reload loop.
        let recent;
        try {
            recent = JSON.parse(sessionStorage.getItem(key) ?? "[]").filter(time => Date.now() - time < reloadWindow);
            if (recent.length < reloadLimit) sessionStorage.setItem(key, JSON.stringify([...recent, Date.now()]));
        } catch { automatic = false; }
        // Reloading while offline can replace this page with the browser's own error page.
        const offline = !navigator.onLine && location.protocol !== "file:";
        if (!automatic || offline || recent.length >= reloadLimit) {
            show(true, error);
            return;
        }
        show(false);
        // A phone can take the graphics device away from a background tab. Wait for the visitor to return.
        const reload = () => {
            if (document.hidden) return;
            document.removeEventListener("visibilitychange", reload);
            setTimeout(() => location.reload(), 1200);
        };
        document.addEventListener("visibilitychange", reload);
        reload();
    }

    function show(manual, error) {
        const text = messages[document.documentElement.lang.slice(0, 2)] ?? messages.en;
        const add = (name, value) => {
            const element = document.createElement(name);
            element.textContent = value;
            status.append(element);
            return element;
        };
        status.replaceChildren();
        add("strong", text[manual ? 2 : 0]);
        add("span", text[manual ? 3 : 1]);
        if (manual) {
            add("button", text[4]).onclick = () => {
                try { sessionStorage.removeItem(key); } catch { }
                location.reload();
            };
            const url = new URL(location.href);
            if (navigator.gpu && url.searchParams.get("renderer") !== "webgl2") {
                url.searchParams.set("renderer", "webgl2");
                add("a", text[5]).href = url.href;
            }
            add("small", error.message);
        }
        status.dataset.state = manual ? "stopped" : "reconnecting";
        status.hidden = false;
    }

    return { tolerate, recover };
}
