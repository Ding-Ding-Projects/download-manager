const statusDot = document.querySelector("#status-dot");
const statusTitle = document.querySelector("#status-title");
const statusDetail = document.querySelector("#status-detail");
const pageTitle = document.querySelector("#page-title");
const pageAddress = document.querySelector("#page-address");
const captureButton = document.querySelector("#capture-button");
const result = document.querySelector("#result");
let activeTab;

chrome.tabs.query({ active: true, currentWindow: true }).then(([tab]) => {
  activeTab = tab;
  pageTitle.textContent = tab?.title || "Untitled page";
  pageAddress.textContent = tab?.url || "The current page address is unavailable.";
  captureButton.disabled = !isWebAddress(tab?.url);
});

chrome.runtime.sendMessage({ type: "get-status" }).then((status) => {
  if (status?.connected) {
    statusDot.classList.add("connected");
    statusTitle.textContent = "Desktop manager connected";
    statusDetail.textContent = "A confirmation dialog will open before a manager transfer begins.";
  } else {
    statusTitle.textContent = "Desktop manager unavailable";
    statusDetail.textContent = "Open the desktop manager and install its browser bridge to capture files.";
  }
}).catch(() => {
  statusTitle.textContent = "Desktop manager unavailable";
  statusDetail.textContent = "Open the desktop manager and install its browser bridge to capture files.";
});

captureButton.addEventListener("click", async () => {
  if (!isWebAddress(activeTab?.url)) return;
  captureButton.disabled = true;
  result.textContent = "Waiting for confirmation in the desktop manager…";
  try {
    const reply = await chrome.runtime.sendMessage({
      type: "manual-capture",
      url: activeTab.url,
      referrer: activeTab.url
    });
    if (reply?.status === "accepted") result.textContent = "The item was added to the desktop manager.";
    else if (reply?.status === "canceled") result.textContent = "Canceled. The manager queue was left unchanged.";
    else result.textContent = reply?.message || "The desktop manager did not accept the request.";
  } catch {
    result.textContent = "The desktop manager could not be reached.";
  } finally {
    captureButton.disabled = false;
  }
});

function isWebAddress(value) {
  return typeof value === "string" && (value.startsWith("https://") || value.startsWith("http://"));
}
