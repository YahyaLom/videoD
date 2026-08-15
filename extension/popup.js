// VideoD - popup mantigi

let activeTab = null;

function fmtSize(bytes) {
  if (!bytes) return "";
  if (bytes > 1024 * 1024 * 1024) return (bytes / (1024 ** 3)).toFixed(1) + " GB";
  if (bytes > 1024 * 1024) return (bytes / (1024 ** 2)).toFixed(1) + " MB";
  return Math.round(bytes / 1024) + " KB";
}

function showStatus(text, ok) {
  const el = document.getElementById("status");
  el.textContent = text;
  el.className = "status " + (ok ? "ok" : "err");
}

async function requestDownload(url, kind) {
  showStatus("Uygulamaya gönderiliyor...", true);
  const res = await chrome.runtime.sendMessage({
    type: "download",
    url,
    kind,
    pageUrl: activeTab.url,
    pageTitle: activeTab.title
  });
  if (res && res.ok) {
    showStatus("✓ İndirme uygulamaya gönderildi", true);
  } else {
    const err = res?.error || "bilinmeyen hata";
    if (err.includes("not found") || err.includes("bulunamadı")) {
      showStatus("✗ Uygulama bulunamadı. install-native-host.ps1 betiğini çalıştırın.", false);
    } else {
      showStatus("✗ Hata: " + err, false);
    }
  }
}

function renderVideos(videos) {
  const list = document.getElementById("videoList");
  if (!videos.length) return; // varsayilan bos mesaji birak

  list.innerHTML = "";
  // HLS/DASH playlistleri one al - genelde asil kaynak onlar
  const order = { hls: 0, dash: 1, file: 2 };
  videos.sort((a, b) => (order[a.kind] ?? 3) - (order[b.kind] ?? 3));

  for (const v of videos) {
    const item = document.createElement("div");
    item.className = "video-item";

    const kind = document.createElement("span");
    kind.className = "kind " + v.kind;
    kind.textContent = v.kind.toUpperCase();

    const info = document.createElement("div");
    info.className = "info";
    const urlEl = document.createElement("div");
    urlEl.className = "url";
    try {
      const u = new URL(v.url);
      urlEl.textContent = u.pathname.split("/").pop() || u.hostname;
      urlEl.title = v.url;
    } catch {
      urlEl.textContent = v.url;
    }
    const meta = document.createElement("div");
    meta.className = "meta";
    let host = "";
    try { host = new URL(v.url).hostname; } catch { /* gecersiz URL */ }
    meta.textContent = [host, fmtSize(v.size)].filter(Boolean).join(" · ");
    info.append(urlEl, meta);

    const btn = document.createElement("button");
    btn.textContent = "İndir";
    btn.addEventListener("click", () => requestDownload(v.url, v.kind));

    item.append(kind, info, btn);
    list.appendChild(item);
  }
}

async function init() {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  activeTab = tab;

  document.getElementById("downloadPage").addEventListener("click", () => {
    requestDownload(tab.url, "page");
  });

  const res = await chrome.runtime.sendMessage({ type: "getVideos", tabId: tab.id });
  renderVideos(res?.videos || []);
}

init();
