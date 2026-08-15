// VideoD - icerik betigi
// Sayfadaki <video> ve <source> etiketlerini tarar, bulduklarini arka plana bildirir.

(() => {
  const reported = new Set();

  function report(url) {
    if (!url || reported.has(url)) return;
    if (url.startsWith("blob:") || url.startsWith("data:")) return; // MediaSource - ag dinleyicisi yakalar
    reported.add(url);
    try {
      chrome.runtime.sendMessage({ type: "foundVideoTag", url });
    } catch {
      // eklenti yeniden yuklendiyse baglam gecersiz olabilir; yoksay
    }
  }

  function scan() {
    document.querySelectorAll("video").forEach((v) => {
      report(v.currentSrc || v.src);
      v.querySelectorAll("source").forEach((s) => report(s.src));
    });
  }

  // Ilk tarama + dinamik eklenen videolar icin gozlemci (kisitli siklikta)
  scan();
  let scheduled = false;
  const observer = new MutationObserver(() => {
    if (scheduled) return;
    scheduled = true;
    setTimeout(() => {
      scheduled = false;
      scan();
    }, 1500);
  });
  observer.observe(document.documentElement, { childList: true, subtree: true });
})();
