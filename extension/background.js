// VideoD - arka plan servis calisani
// Ag trafigini dinleyerek video akislarini (HLS/DASH/dosya) tespit eder,
// popup'tan gelen indirme isteklerini Native Messaging ile masaustu uygulamasina iletir.

const NATIVE_HOST = "com.videod.host";

// tabId -> Map(url -> videoInfo)
const videosByTab = new Map();

// ---- Yardimcilar ---------------------------------------------------------

const HLS_RE = /\.m3u8(\?|#|$)/i;
const DASH_RE = /\.mpd(\?|#|$)/i;
const FILE_RE = /\.(mp4|webm|mov|m4v|flv|avi|mkv)(\?|#|$)/i;
// Parca (segment) dosyalarini listeleme - playlist zaten yakalaniyor
const SEGMENT_RE = /\.(ts|m4s|aac|vtt|key|init)(\?|#|$)|[\/_-](seg|segment|chunk|frag)[\/_-]?\d*/i;

const MEDIA_CONTENT_TYPES = [
  "application/vnd.apple.mpegurl",
  "application/x-mpegurl",
  "audio/mpegurl",
  "audio/x-mpegurl",
  "application/dash+xml",
  "video/mp4",
  "video/webm",
  "video/quicktime",
  "video/x-matroska",
  "video/x-flv"
];

function classify(url, contentType) {
  const ct = (contentType || "").toLowerCase();
  if (HLS_RE.test(url) || ct.includes("mpegurl")) return "hls";
  if (DASH_RE.test(url) || ct.includes("dash+xml")) return "dash";
  if (FILE_RE.test(url) || ct.startsWith("video/")) return "file";
  return null;
}

function getTabVideos(tabId) {
  if (!videosByTab.has(tabId)) videosByTab.set(tabId, new Map());
  return videosByTab.get(tabId);
}

function updateBadge(tabId) {
  const count = videosByTab.get(tabId)?.size || 0;
  chrome.action.setBadgeText({ tabId, text: count > 0 ? String(count) : "" });
  chrome.action.setBadgeBackgroundColor({ tabId, color: "#e5484d" });
}

function addVideo(tabId, info) {
  if (tabId < 0) return;
  const tabVideos = getTabVideos(tabId);
  if (tabVideos.has(info.url)) return;
  if (tabVideos.size >= 50) return; // guvenlik siniri
  tabVideos.set(info.url, { ...info, foundAt: Date.now() });
  updateBadge(tabId);
}

// ---- Ag dinleyicileri ----------------------------------------------------

chrome.webRequest.onHeadersReceived.addListener(
  (details) => {
    const { url, tabId, responseHeaders, type } = details;
    if (tabId < 0) return;
    if (SEGMENT_RE.test(url)) return;

    let contentType = "";
    let contentLength = 0;
    for (const h of responseHeaders || []) {
      const name = h.name.toLowerCase();
      if (name === "content-type") contentType = h.value || "";
      else if (name === "content-length") contentLength = parseInt(h.value, 10) || 0;
    }

    const kind = classify(url, contentType);
    if (!kind) return;

    // Kucuk mp4 parcalarini (reklam/onizleme) ele; playlistler kucuk olabilir, onlari tut
    if (kind === "file" && contentLength > 0 && contentLength < 200 * 1024) return;

    addVideo(tabId, { url, kind, contentType, size: contentLength, source: "network" });
  },
  { urls: ["<all_urls>"], types: ["media", "xmlhttprequest", "object", "other"] },
  ["responseHeaders"]
);

// Sayfa yeni bir adrese gidince o sekmenin listesini temizle
chrome.webNavigation.onCommitted.addListener((details) => {
  if (details.frameId === 0) {
    videosByTab.delete(details.tabId);
    updateBadge(details.tabId);
  }
});

chrome.tabs.onRemoved.addListener((tabId) => videosByTab.delete(tabId));

// ---- Mesajlasma (content script + popup) ----------------------------------

chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  if (msg.type === "foundVideoTag" && sender.tab) {
    if (!msg.url || msg.url.startsWith("blob:") || msg.url.startsWith("data:")) return;
    const kind = classify(msg.url, "") || "file";
    addVideo(sender.tab.id, { url: msg.url, kind, contentType: "", size: 0, source: "dom" });
    return;
  }

  if (msg.type === "getVideos") {
    const tabVideos = videosByTab.get(msg.tabId);
    sendResponse({ videos: tabVideos ? [...tabVideos.values()] : [] });
    return;
  }

  if (msg.type === "download") {
    handleDownload(msg).then(sendResponse);
    return true; // async yanit
  }
});

// ---- Indirme istegini masaustu uygulamasina gonder -------------------------

async function collectCookies(url) {
  try {
    const cookies = await chrome.cookies.getAll({ url });
    return cookies.map((c) => `${c.name}=${c.value}`).join("; ");
  } catch {
    return "";
  }
}

async function handleDownload({ url, pageUrl, pageTitle, kind }) {
  const cookieUrl = kind === "page" ? pageUrl : url;
  const cookie = await collectCookies(cookieUrl);

  const payload = {
    type: "download",
    url,
    kind, // "hls" | "dash" | "file" | "page"
    pageUrl: pageUrl || "",
    pageTitle: pageTitle || "",
    headers: {
      referer: pageUrl || "",
      cookie,
      userAgent: navigator.userAgent
    }
  };

  return new Promise((resolve) => {
    chrome.runtime.sendNativeMessage(NATIVE_HOST, payload, (response) => {
      if (chrome.runtime.lastError) {
        resolve({ ok: false, error: chrome.runtime.lastError.message });
      } else {
        resolve({ ok: true, response });
      }
    });
  });
}
