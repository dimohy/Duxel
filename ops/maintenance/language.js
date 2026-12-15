const lang = new URLSearchParams(location.search).get("lang");
if (lang === "en" || (!lang && !navigator.language.startsWith("ko"))) {
    document.documentElement.lang = "en";
    document.title = "Duxel · Gallery maintenance";
    for (const element of document.querySelectorAll("[data-en]")) element.textContent = element.dataset.en;
    for (const link of document.querySelectorAll('a[href="/"]')) link.href = "/?lang=en";
} else {
    for (const link of document.querySelectorAll('a[href="/"]')) link.href = "/?lang=ko";
}
