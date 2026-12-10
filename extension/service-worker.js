const HOST_ID = "com.dingdingprojects.download_manager";
const pendingIds = new Set();

chrome.downloads.onCreated.addListener((item) => {
  if (!item.url || item.url.startsWith("blob:") || item.url.startsWith("data:")) return;
  if (item.state === "complete" || item.state === "interrupted") return;
  if (pendingIds.has(item.id)) return;
  pendingIds.add(item.id);
  void captureBrowserDownload(item);
});

chrome.runtime.onMessage.addListener((message, _sender, sendResponse) => {
  if (message?.type === "get-status") {
    requestManager({ type: "status", id: `status-${crypto.randomUUID()}` })
      .then((reply) => sendResponse({ connected: reply?.connected === true }))
      .catch(() => sendResponse({ connected: false }));
    return true;
  }

  if (message?.type === "manual-capture") {
    requestManager({
      type: "manual-capture",
      id: `manual-${crypto.randomUUID()}`,
      url: message.url,
      fileName: fileNameFromUrl(message.url),
      contentType: "",
      referrer: message.referrer ?? "",
      expectedBytes: null
    }).then(sendResponse).catch((error) => sendResponse({ status: "error", message: safeMessage(error) }));
    return true;
  }

  return false;
});

async function captureBrowserDownload(item) {
  try {
    const reply = await requestManager({
      type: "capture",
      id: String(item.id),
      url: item.url,
      fileName: leafName(item.filename) || fileNameFromUrl(item.url),
      contentType: item.mime ?? "",
      referrer: item.referrer ?? "",
      expectedBytes: Number.isFinite(item.totalBytes) && item.totalBytes >= 0 ? item.totalBytes : null
    }, () => chrome.downloads.pause(item.id));

    if (reply?.status === "accepted" || reply?.status === "canceled") {
      await chrome.downloads.cancel(item.id);
      await notify("Download handed to manager", reply.status === "accepted"
        ? `${leafName(item.filename) || "The file"} will transfer in the desktop manager.`
        : `${leafName(item.filename) || "The file"} was canceled without entering the manager queue.`);
      return;
    }

    await chrome.downloads.resume(item.id);
    await notify("Manager unavailable", "Chrome resumed this download because the desktop manager did not accept the capture.");
  } catch (error) {
    try { await chrome.downloads.resume(item.id); } catch { /* Chrome may have already settled the item. */ }
    await notify("Capture could not be completed", `${safeMessage(error)} Chrome was asked to resume the original download.`);
  } finally {
    pendingIds.delete(item.id);
  }
}

function requestManager(message, prepare = null) {
  return new Promise((resolve, reject) => {
    let settled = false;
    const port = chrome.runtime.connectNative(HOST_ID);
    const finish = (callback, value) => {
      if (settled) return;
      settled = true;
      try { port.disconnect(); } catch { /* The port may already be closed. */ }
      callback(value);
    };

    port.onMessage.addListener((reply) => {
      if (reply?.id && message.id && reply.id !== message.id) return;
      finish(resolve, reply);
    });
    port.onDisconnect.addListener(() => {
      const reason = chrome.runtime.lastError?.message || "The desktop manager connection closed.";
      finish(reject, new Error(reason));
    });
    Promise.resolve(prepare?.()).then(() => port.postMessage(message)).catch((error) => finish(reject, error));
  });
}

async function notify(title, message) {
  try {
    await chrome.notifications.create(`download-manager-${crypto.randomUUID()}`, {
      type: "basic",
      iconUrl: "icons/download.svg",
      title,
      message
    });
  } catch {
    // A browser notification is optional; transfer state remains visible in the desktop manager.
  }
}

function leafName(path) {
  if (!path) return "";
  return path.replaceAll("\\", "/").split("/").filter(Boolean).pop() ?? "";
}

function fileNameFromUrl(value) {
  try {
    const name = new URL(value).pathname.split("/").filter(Boolean).pop();
    return name ? decodeURIComponent(name) : "download";
  } catch {
    return "download";
  }
}

function safeMessage(error) {
  return error instanceof Error ? error.message : "The native messaging connection failed.";
}
