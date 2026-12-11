const routes = ["home", "downloads", "capture", "brother-mode", "security", "features", "canvas", "settings"];
const titles = {
  home: "Home", downloads: "Manage downloads", capture: "Capture from Chrome",
  "brother-mode": "Set Brother Mode", security: "Privacy and safety",
  features: "Feature status", canvas: "Canvas", settings: "Settings"
};
const tasks = {
  home: ["Choose the task that matches what you need", "Read the current build and source status", "Open Feature status for unfinished work"],
  downloads: ["Choose a category for the file", "Review the category-based destination", "Accept or cancel before the manager queues it", "Use the separate progress window for the transfer"],
  capture: ["Install the unpacked extension from extension/", "Confirm native host registration", "Open a file link and review the capture dialog", "Confirm the manager owns the accepted transfer"],
  "brother-mode": ["Set the approach and shouting durations", "Choose the return and mad durations", "Set a speed schedule and small-file exemption", "Choose whether to defer the remaining bytes"],
  security: ["Review the paused-browser handoff", "Review local destination and partial-file behavior", "Check the remaining source and release gaps"],
  features: ["Review each surface and state", "Open the source-linked parity ledger", "Keep unfinished capabilities visible"],
  canvas: ["Pick the surface you want to see", "Open its board source in design/", "Compare it with the running app when a build is available"],
  settings: ["Search for a setting", "Set the theme and language preference", "Adjust one attention mode", "Reset local guide preferences if needed"]
};
const featureRows = [
  ["Separate start and progress windows", "WPF application", "Source implemented, runtime unverified", "Browser captures enter an always-on-top Start Download dialog; accepted transfers open their own progress window."],
  ["Chrome download capture and native handoff", "Extension and WPF application", "Source implemented, runtime unverified", "The extension pauses a detected download and forwards its details through the native host for user confirmation."],
  ["Brother Mode schedule and later download", "WPF application", "Source implemented, runtime unverified", "Timing, speed windows, burst budget, deferred remainder, and the small-file exemption have source implementations."],
  ["JDownloader capability and plugin parity", "All product surfaces", "Twenty-eight partial ports; 1,764 not ported", "The pinned inventory has 1,792 classes. DirectHTTP, Anotepad, Paste2Org, Dropbox, Google Drive, OneDrive, Pixeldrain, MediaFire, WeTransfer, Internet Archive, Pastebin, SourceForge, Filebin, Vocaroo, Clyp, Free transfert, Metalink, Sendspace, Streamable, Imgur, Giphy, ImgBB, Soundgasm, Yandex Disk, RedGIFs, Vidyard, SwissTransfer and Filemail are partial; the rest remain unported. The LinkGrabber, Packagizer, link file studio, accounts, proxies, reconnect, deep crawl, extraction, download limits, queue packages and the speed graph are in source."],
  ["Search with adjacent full regex workbench", "GitHub Pages and product surfaces", "Unfinished", "This guide search has a bounded JavaScript engine workbench; full RegexBuddy parity is not claimed."],
  ["Docker-hosted web app builder", "application and GitHub Pages", "Unbuilt", "No verified builder workflow exists yet."],
  ["WPF installer and build companion", "repository", "Installer released; companion unbuilt", "Normal release v1.0.22.1 includes Setup.exe; the dedicated build companion remains unbuilt."],
  ["Hosted documentation and exact homepage URL", "repository", "Address configured; deployment unverified", "The homepage address is configured; the current live content has not been read back."],
  ["Complete documentation and wiki content", "GitHub Pages and repository", "Partial", "Initial task guides exist here; complete feature articles and wiki inventory remain open."],
  ["Portable offline documentation companion", "repository", "Unbuilt", "No companion package has been built or released."],
  ["Personalization, accessibility, and recovery", "All applicable surfaces", "Unfinished", "The guide settings are local examples; product-level parity is not implemented."],
  ["Design reference and built-surface evidence", "All visual surfaces", "Partial", "Signal glass design boards are checked in under design/. Current built screenshots and a board-by-board review are not available yet."],
  ["Release, installation, and update path", "repository", "Release published; installation unverified", "Normal release v1.0.22.1 was verified; no matching local installation was present to update."]
];
const articleSnippets = [
  { route: "downloads", title: "Set a destination by category", text: "Every accepted download begins with its own always-on-top Start Download dialog. The category selects the default folder. The complete destination can be edited or browsed. Download adds that exact candidate to the queue. Cancel adds nothing." },
  { route: "capture", title: "Capture a file from Chrome", text: "The extension pauses a newly detected Chrome download and forwards its source and file details over the native host. The WPF start dialog asks before the manager begins a transfer. An accepted capture transfers ownership to the manager. A canceled capture creates no manager queue item." },
  { route: "brother-mode", title: "Give a download a later window", text: "Brother Mode can keep an initial byte budget moving, then wait for the selected resume time. A scheduled speed window can limit the remainder. Small files can use a separate exemption threshold." },
  { route: "security", title: "Understand what leaves the browser", text: "Captured URLs and metadata cross from Chrome to the local native host and WPF manager. Transfer credentials and provider-specific behavior require a source review. The current implementation and threat inventory are unfinished." },
  { route: "features", title: "Check the current delivery state", text: "The feature table separates implementation state from proof. A feature is not marked complete because a file exists; built behavior, source parity, release, and user workflows still need their own evidence." },
  { route: "settings", title: "Search and adjust this guide", text: "Guide preferences are stored in this browser profile. They do not configure the installed manager. Product settings remain incomplete until they are wired to real consumers and persistence." }
];
const storageKeys = { prefs: "download-manager-guide:prefs:v1", progress: "download-manager-guide:progress:v1", tabs: "download-manager-guide:tabs:v1", custom: "download-manager-guide:appearance:v1" };
const safeRead = (key, fallback) => { try { return JSON.parse(localStorage.getItem(key)) ?? fallback; } catch { return fallback; } };
const state = {
  route: location.hash.slice(1) || "home",
  prefs: safeRead(storageKeys.prefs, { theme: "dark", language: "en", fontScale: 100, focus: false, lowStimulation: false, timeAwareness: false, oneThing: false, momentum: false, animation: true }),
  progress: safeRead(storageKeys.progress, {}),
  tabs: safeRead(storageKeys.tabs, [...routes]),
  custom: safeRead(storageKeys.custom, {})
};
const content = document.querySelector("#content");
const nav = document.querySelector("#primary-nav");

function persist() {
  localStorage.setItem(storageKeys.prefs, JSON.stringify(state.prefs));
  localStorage.setItem(storageKeys.progress, JSON.stringify(state.progress));
  localStorage.setItem(storageKeys.tabs, JSON.stringify(state.tabs));
  localStorage.setItem(storageKeys.custom, JSON.stringify(state.custom));
}

function setRoute(route, addTab = true) {
  if (!routes.includes(route)) route = "home";
  state.route = route;
  if (addTab && !state.tabs.includes(route)) state.tabs.push(route);
  if (location.hash.slice(1) !== route) location.hash = route;
  renderPage();
}

function applyPreferences() {
  document.documentElement.dataset.theme = state.prefs.theme;
  document.documentElement.lang = state.prefs.language === "zh-Hant" ? "zh-Hant" : "en";
  document.documentElement.style.fontSize = `${state.prefs.fontScale}%`;
  document.body.classList.toggle("focus-mode", state.prefs.focus);
  document.body.classList.toggle("low-stimulation", state.prefs.lowStimulation || !state.prefs.animation);
  document.body.classList.toggle("one-thing-mode", state.prefs.oneThing);
  document.querySelector("#theme-toggle").textContent = state.prefs.theme === "dark" ? "☼" : "◐";
}

function renderTabs() {
  const host = document.querySelector("#workspace-tabs");
  host.replaceChildren();
  state.tabs.filter(route => routes.includes(route)).forEach(route => {
    const tab = document.createElement("div");
    tab.className = "workspace-tab";
    tab.setAttribute("role", "tab");
    tab.setAttribute("aria-selected", String(route === state.route));
    const select = document.createElement("button");
    select.type = "button";
    select.className = "tab-select";
    select.textContent = titles[route];
    select.setAttribute("role", "tab");
    select.setAttribute("aria-selected", String(route === state.route));
    select.addEventListener("click", () => setRoute(route, false));
    const close = document.createElement("button");
    close.type = "button";
    close.textContent = "×";
    close.setAttribute("aria-label", `Close ${titles[route]} tab`);
    close.addEventListener("click", () => {
      if (state.tabs.length === 1) return;
      state.tabs = state.tabs.filter(item => item !== route);
      if (state.route === route) setRoute(state.tabs[0], false);
      else { persist(); renderTabs(); }
    });
    tab.append(select, close);
    host.append(tab);
  });
  document.querySelector("#open-every-page").addEventListener("click", () => {
    state.tabs = [...routes]; persist(); renderTabs();
  }, { once: true });
}

function renderProgress(route) {
  const list = document.querySelector("#step-list");
  list.replaceChildren();
  const stepTitles = tasks[route] || [];
  document.querySelector("#progress-title").textContent = route === "home" ? "Start with a task" : titles[route];
  document.querySelector("#progress-copy").textContent = "Your checklist stays in this browser profile.";
  const completed = state.progress[route] || [];
  stepTitles.forEach((title, index) => {
    const li = document.createElement("li");
    const input = document.createElement("input");
    input.type = "checkbox";
    input.id = `progress-${route}-${index}`;
    input.checked = completed.includes(index);
    input.addEventListener("change", () => {
      const next = new Set(state.progress[route] || []);
      input.checked ? next.add(index) : next.delete(index);
      state.progress[route] = [...next].sort(); persist(); updateProgressMeter(route);
    });
    const label = document.createElement("label");
    label.htmlFor = input.id;
    label.textContent = title;
    li.classList.toggle("done", input.checked);
    li.append(input, label);
    list.append(li);
  });
  updateProgressMeter(route);
}

function updateProgressMeter(route) {
  const total = (tasks[route] || []).length;
  const done = (state.progress[route] || []).length;
  document.querySelector("#progress-count").textContent = `${done} / ${total}`;
  document.querySelector("#progress-fill").style.width = total ? `${done / total * 100}%` : "0%";
  document.querySelector("#reset-progress").onclick = () => {
    state.progress[route] = []; persist(); renderProgress(route);
  };
}

function taskLink(route, icon, title, description) {
  return `<a class="task-link" href="#${route}" data-route="${route}"><span class="task-mark" aria-hidden="true">${icon}</span><span><strong>${title}</strong><small>${description}</small></span><span class="task-arrow" aria-hidden="true">›</span></a>`;
}

function pageHome() {
  return `<div class="page-heading-row"><div><span class="page-kicker">A working guide to real tasks</span><h1>Start where the download starts.</h1><p class="page-lede">Find a file, decide where it belongs, and understand what the manager will do before the transfer begins. This guide documents the current implementation and its open work.</p></div><div class="guide-actions"><a class="primary-button" href="#capture" data-route="capture">Capture from Chrome</a></div></div>
  <div class="callout"><strong>Current delivery: normal release v1.0.22.1 published</strong><p>The WPF queue, separate dialogs, Chrome handoff, and native host have source implementations. Built user flows, complete JDownloader plugin parity, and current documentation deployment remain unverified or incomplete.</p></div>
  <div class="feature-strip"><div class="feature-cell"><strong>2 dialogs</strong><span>Start choice and per-transfer progress</span></div><div class="feature-cell"><strong>1 local bridge</strong><span>Chrome Native Messaging to the WPF app</span></div><div class="feature-cell"><strong>1,792 plugins</strong><span>Three partial ports; 1,789 remain unported</span></div></div>
  <div class="section-title"><h2>Pick your next step</h2><p>Each guide has its own local checklist</p></div>
  <div class="task-list">${taskLink("downloads", "⇩", "Choose where a file goes", "Category-based folder, editable destination, and the separate progress window.")}${taskLink("capture", "⌁", "Bring a Chrome download over", "Pause the browser item, review details, and decide before the manager queues it.")}${taskLink("brother-mode", "◷", "Set a quieter download window", "Tune grace periods, speed limits, deferred bytes, and the small-file exception.")}</div>
  <div class="section-title"><h2>Know what is still open</h2><p>Unfinished work stays visible</p></div>
  <div class="task-list">${taskLink("features", "▤", "Review delivery status", "See the exact product surfaces and unverified requirements.")}${taskLink("security", "◇", "Understand local handoff boundaries", "Read where Chrome, the native host, and the WPF app exchange data.")}</div>`;
}

function articlePage(route) {
  const article = {
    downloads: {
      kicker: "Queue a file",
      title: "Choose the destination before transfer",
      lede: "Each accepted download begins with a separate, always-on-top Start Download dialog. It makes the file, source, category, default folder, and final path clear before the manager queues the item.",
      body: `<h2 id="review">Review the file first</h2><p>The dialog shows the detected file name, original source, expected size when Chrome provides it, and the category inferred from the name or content type. Category selection chooses a default folder such as Documents, Video, Archives, or Other. The complete destination path stays editable.</p><h2 id="accept">Accept or cancel</h2><p><strong>Download</strong> creates one queue item with the exact source and selected destination. <strong>Cancel</strong> closes the dialog without changing the manager queue. A later-download choice may set a scheduled start time and is still a separate explicit action.</p><h2 id="progress">Track each active transfer</h2><p>Every accepted item opens its own always-on-top progress dialog, separate from the main queue. The dialog reports the file, source, destination, bytes, transfer rate, and an ETA only when the server provides enough information. Pause, resume, cancel, error, and completion remain attached to that item.</p><h2 id="limitations">Current state</h2><p>This route describes the acceptance contract. The full WPF transfer lifecycle and built interaction are still in progress. JDownloader resume, chunking, host limits, and plugin behavior require comparison with the current official source snapshot.</p>`
    },
    capture: {
      kicker: "Catch a browser download",
      title: "Let the manager ask before it transfers",
      lede: "The Chrome extension pauses a newly detected download and hands its source details to the local native host. The WPF Start Download dialog is the user’s decision point.",
      body: `<h2 id="pause">Pause the browser copy</h2><p>The extension watches new Chrome downloads and pauses the browser item before asking the native host to create a manager prompt. The handoff carries the URL, file name, content type, referrer when available, expected byte count, and a request identifier.</p><h2 id="dialog">Review the Start Download dialog</h2><p>The WPF dialog shows source and file details, derives a category, and picks the matching default folder. The destination remains editable. No manager queue item exists while the dialog is open.</p><h2 id="settle">Choose Download or Cancel</h2><p>Download enqueues the captured source and destination, then the extension cancels the paused Chrome duplicate. Cancel leaves the manager queue unchanged and settles the captured browser item according to the extension handoff result. If the native host is unavailable, the extension can resume the original Chrome download instead of silently losing it.</p><h2 id="limits">Current state</h2><p>The extension and native host are under implementation. Browser permission prompts, native host registration, and the end-to-end transfer still require a built and installed flow before delivery can be claimed.</p>`
    },
    security: {
      kicker: "Local data flow",
      title: "Keep browser capture inside the local handoff",
      lede: "The extension, native host, and WPF application have distinct roles. A source URL is sensitive because it can contain access credentials or one-time parameters.",
      body: `<h2 id="flow">What the handoff carries</h2><p>The extension sends one bounded JSON message over Chrome Native Messaging. The native host forwards it to the WPF process over a same-user named pipe. No public service is required for this path.</p><h2 id="urls">Treat source URLs carefully</h2><p>URLs can contain signed query parameters. Avoid writing them to general logs, diagnostics, screenshots, or public documentation. Error views should name the file and recovery action without echoing a full credential-bearing URL.</p><h2 id="storage">Partial files and destinations</h2><p>Partial transfers belong next to the selected destination and must remain recognizable until the transfer completes. A failed transfer should preserve enough state for recovery without replacing a completed file unexpectedly.</p><h2 id="open">Review still needed</h2><p>The local pipe identity, path validation, URL redaction, browser permissions, resume behavior, plugin requests, updater, and installation boundaries need a source-bound review. This page records intended boundaries, not a completed security review.</p>`
    }
  }[route];
  if (!article) return "";
  const sections = [...article.body.matchAll(/<h2 id="([^"]+)">([^<]+)<\/h2>/g)];
  return `<div class="page-heading-row"><div><span class="page-kicker">${article.kicker}</span><h1>${article.title}</h1><p class="page-lede">${article.lede}</p></div><div class="guide-actions"><span class="status-tag">Implementation in progress</span></div></div><div class="article-grid"><article class="article-body">${article.body}<div class="callout"><strong>Related guides</strong><p><a href="#capture" data-route="capture">Chrome capture</a> · <a href="#brother-mode" data-route="brother-mode">Brother Mode</a> · <a href="#features" data-route="features">Feature status</a></p></div></article><nav class="toc" aria-label="On this page"><h3>On this page</h3>${sections.map(([,id,label]) => `<a href="#${id}">${label}</a>`).join("")}</nav></div>`;
}

function pageBrother() {
  return `<div class="page-heading-row"><div><span class="page-kicker">A timed speed profile</span><h1>Make a download smaller and quieter.</h1><p class="page-lede">Brother Mode gives the transfer a short full-speed window, then applies the schedule and limits you choose. Small files can be exempted by size.</p></div><div class="guide-actions"><span class="status-tag">Settings UI in progress</span></div></div>
  <div class="article-grid"><article class="article-body"><h2 id="timeline">Set the timeline</h2><p>Choose how long before the brother approaches, how long shouting lasts, how long the return trip takes, and how long the mad state lasts. The speed cap begins only after the approach, shouting, and return periods finish.</p><h2 id="schedule">Schedule the limit</h2><p>A normal speed ceiling can apply while the mad state is active. A separate scheduled window can use its own rate and duration. If the transfer reaches the “download a bit now” byte budget, it can pause the remaining bytes until the selected resume time.</p><h2 id="small">Let a small download through</h2><p>Set a size threshold. A file at or below that threshold bypasses Brother Mode’s speed limit. The extension or provider may still impose its own limits.</p><h2 id="separate">Keep each transfer understandable</h2><p>The main queue shows the current state. The item’s own progress dialog provides pause, resume, cancel, and recovery detail. A deferral should show the exact next eligible time rather than pretending the transfer is active.</p>
  <div class="demo-shell"><div class="demo-banner"><span>Interactive settings example</span><span>Changes this guide only</span></div><div class="demo-body"><div class="form-grid"><div class="form-field"><label for="demo-small-limit">Small-file exemption</label><input id="demo-small-limit" type="range" min="1" max="100" value="25"><small><span id="demo-small-value">25</span> MB and smaller bypass the speed cap in this example.</small></div><div class="form-field"><label for="demo-speed">Scheduled speed</label><input id="demo-speed" type="range" min="1" max="50" value="12"><small>About <span id="demo-speed-value">1.2</span> MB/s during the selected window.</small></div></div><div class="demo-buttons"><button class="quiet-button" data-demo="download-later">Try “Download later”</button><button class="primary-button" data-demo="brother-start">Preview Brother Mode</button></div><p class="demo-result" id="brother-result" role="status">No example has run.</p></div></div>
  </article><nav class="toc" aria-label="On this page"><h3>On this page</h3><a href="#timeline">Set the timeline</a><a href="#schedule">Schedule the limit</a><a href="#small">Small-file exemption</a><a href="#separate">Separate progress window</a></nav></div>`;
}

function pageSettings() {
  return `<div class="page-heading-row"><div><span class="page-kicker">This browser profile</span><h1>Set how this guide behaves.</h1><p class="page-lede">These controls customize this documentation page only. The installed manager’s settings still need to be implemented and connected to real consumers.</p></div></div>
  <div class="inventory-search search-unit"><label for="settings-search" class="small">Search guide settings</label><div class="search-row"><input type="search" id="settings-search" placeholder="Try “motion” or “language”"><button class="regex-trigger" data-builder="settings-search" aria-expanded="false" aria-label="Open settings search workbench">.*</button></div><div class="regex-anchor" data-anchor="settings-search" hidden></div></div>
  <div class="settings-list" id="settings-list"><div class="settings-row" data-search="theme color appearance"><div><label for="pref-theme">Theme</label><p>Choose light or dark guide colors.</p></div><select id="pref-theme"><option value="light">Light</option><option value="dark">Dark</option></select></div><div class="settings-row" data-search="language locale translation"><div><label for="pref-language">Guide shell language</label><p>The English article text stays in English; full localization is unfinished.</p></div><select id="pref-language"><option value="en">English</option><option value="zh-Hant">Traditional Chinese shell</option></select></div><div class="settings-row" data-search="font text size"><div><label for="pref-scale">Text size</label><p>Scale text in this guide from 90% to 140%.</p></div><input type="range" id="pref-scale" min="90" max="140" step="5"></div>${[
    ["focus", "Focus", "Emphasize the current guide section."], ["lowStimulation", "Low stimulation", "Reduce movement and lower visual emphasis."], ["timeAwareness", "Time awareness", "Show the time this guide session has been open."], ["oneThing", "One thing at a time", "Keep one selected next step visible."], ["momentum", "Momentum", "Show a gentle, dismissible reminder after inactivity."], ["animation", "Motion", "Enable small state transitions when reduced motion allows them."]
  ].map(([key,label,copy]) => `<div class="settings-row switch-row" data-search="${key} ${label} ${copy}"><div><label for="pref-${key}">${label}</label><p>${copy}</p></div><input class="switch" type="checkbox" id="pref-${key}" role="switch"></div>`).join("")}<div class="settings-row" data-search="local data reset privacy"><div><label>Guide data</label><p>Reset theme, open tabs, and walkthrough progress stored in this browser.</p></div><button class="quiet-button" id="reset-settings">Reset guide settings</button></div></div>
  <p class="demo-result" id="settings-result" role="status">Changes save in this browser profile.</p>`;
}

function pageFeatures() {
  const rows = featureRows.map(([feature,surface,status,detail], i) => `<tr data-search="${(feature+surface+status+detail).toLowerCase()}"><td><strong>${feature}</strong><div class="small">${surface}</div></td><td><span class="status-tag ${status === "Implemented" ? "done" : status === "Partial" ? "partial" : ""}">${status}</span></td><td class="gap-text">${detail}</td></tr>`).join("");
  return `<div class="page-heading-row"><div><span class="page-kicker">No optimistic ticks</span><h1>Feature status stays attached to evidence.</h1><p class="page-lede">A source file, a design, or a build does not prove a user workflow. Each row names the current status and what evidence is still missing.</p></div></div><div class="callout"><strong>JDownloader parity is not measured</strong><p>The preserved Git snapshot is dated 2024-09-27 and is not the current source baseline. This project needs a fresh official SVN revision and a hand-written feature and plugin inventory before parity can be assessed.</p></div><div class="inventory-search search-unit"><label for="feature-search" class="small">Search feature status</label><div class="search-row"><input type="search" id="feature-search" placeholder="Search features, surfaces, or gaps"><button class="regex-trigger" data-builder="feature-search" aria-expanded="false" aria-label="Open feature search workbench">.*</button></div><div class="regex-anchor" data-anchor="feature-search" hidden></div></div><div class="inventory-table-wrap"><table class="inventory-table"><thead><tr><th>Capability and surface</th><th>State</th><th>Evidence or open gap</th></tr></thead><tbody id="feature-rows">${rows}</tbody></table></div><p class="small">This is an initial hand-written list, not the complete project feature catalogue or the official JDownloader feature and plugin inventory. Both remain incomplete.</p>`;
}

function pageCanvas() {
  const groups = [
    ["Main window", "The populated, empty, loading and offline states of the queue.", ["Main", "QueueEmpty", "QueueLoading", "QueueOffline"]],
    ["Capture and start", "The start dialog, a capture arriving from Chrome, and a destination error.", ["StartDownload", "CaptureArrive", "StartInvalid"]],
    ["Transfer windows", "Downloading, paused, failed and completed progress windows.", ["ProgressActive", "ProgressPaused", "ProgressFailed", "ProgressDone"]],
    ["Brother Mode", "The settings timeline and the active throttle in the queue.", ["BrotherSettings", "BrotherActive"]],
    ["Palette, settings and notifications", "Ctrl+Shift+F, appearance and motion settings, and the notification centre.", ["CommandPalette", "SettingsPanel", "Notifications"]],
    ["Documentation website", "Home, a guide, feature status, settings and a phone layout.", ["SiteHome", "SiteGuide", "SiteFeatures", "SiteSettings", "SitePhone"]]
  ];
  const repo = "https://github.com/Ding-Ding-Projects/download-manager/blob/main/design/project/";
  return `<div class="page-heading-row"><div><span class="page-kicker">Design references</span><h1>Canvas</h1><p class="page-lede">The Signal glass redesign boards are checked in under <code>design/</code>. Each board is a design reference, not the running app; built screenshots and a side-by-side review are still open.</p></div><div class="guide-actions"><span class="status-tag partial">Boards checked in · review open</span></div></div><div class="task-list">${groups.map(([title, copy, files]) => `<div class="task-link" style="grid-template-columns: 42px 1fr"><span class="task-mark" aria-hidden="true">▦</span><span><strong>${escapeHtml(title)}</strong><small>${escapeHtml(copy)}</small><small>${files.map(file => `<a href="${repo}${file}.dc.html">${file}</a>`).join(" · ")}</small></span></div>`).join("")}</div>`;
}

function pageCapture() {
  return `<div class="page-heading-row"><div><span class="page-kicker">Chrome to the local queue</span><h1>Catch the file before choosing a destination.</h1><p class="page-lede">The extension pauses a Chrome item, hands its details to the native host, and waits for the separate Start Download dialog. The main queue changes only after the user accepts.</p></div><div class="guide-actions"><span class="status-tag">Build and install pending</span></div></div><div class="article-grid"><article class="article-body"><h2 id="flow">The capture path</h2><ol><li>Chrome detects a new download and pauses it.</li><li>The extension forwards file name, source, type, referrer when available, and expected size.</li><li>The native host shows the always-on-top WPF start dialog.</li><li>Download queues the exact path and source; Cancel leaves the manager queue unchanged.</li><li>The manager opens a separate always-on-top progress window for the accepted transfer.</li></ol><h2 id="recovery">If the manager is unavailable</h2><p>The extension should leave the original Chrome download usable when the native host cannot respond. No accepted event may silently disappear between the browser and manager.</p></article><nav class="toc" aria-label="On this page"><h3>On this page</h3><a href="#flow">The capture path</a><a href="#recovery">Recovery</a></nav></div>`;
}

function renderPage() {
  if (!routes.includes(state.route)) state.route = "home";
  applyPreferences();
  nav.querySelectorAll("a[data-route]").forEach(link => {
    link.toggleAttribute("aria-current", link.dataset.route === state.route);
    if (link.dataset.route === state.route) link.setAttribute("aria-current", "page");
  });
  document.querySelector("#crumb-current").textContent = titles[state.route];
  document.title = `${titles[state.route]} | Download Manager guides`;
  renderTabs();
  renderProgress(state.route);
  const page = state.route === "home" ? pageHome() : state.route === "downloads" || state.route === "security" ? articlePage(state.route) :
    state.route === "capture" ? pageCapture() : state.route === "brother-mode" ? pageBrother() : state.route === "settings" ? pageSettings() :
    state.route === "features" ? pageFeatures() : pageCanvas();
  content.innerHTML = page;
  content.classList.remove("page-enter");
  void content.offsetWidth;
  content.classList.add("page-enter");
  bindPageActions();
  bindSearches();
  applyCustomAppearance();
  document.querySelector("#content").focus({ preventScroll: true });
}

function bindPageActions() {
  content.querySelectorAll("a[data-route]").forEach(link => link.addEventListener("click", event => { event.preventDefault(); setRoute(link.dataset.route); }));
  content.querySelectorAll("[data-demo]").forEach(button => button.addEventListener("click", () => {
    const result = document.querySelector("#brother-result");
    const size = Number(document.querySelector("#demo-small-limit")?.value || 25);
    const speed = Number(document.querySelector("#demo-speed")?.value || 12) / 10;
    if (button.dataset.demo === "download-later") result.textContent = `Example only: after the configured byte budget, this sample transfer would wait for its selected resume time. Files at or below ${size} MB stay exempt. Nothing was enqueued.`;
    else result.textContent = `Example only: this sample would use a ${speed.toFixed(1)} MB/s scheduled ceiling and exempt files at or below ${size} MB. No transfer was started.`;
  }));
  const size = document.querySelector("#demo-small-limit");
  size?.addEventListener("input", () => document.querySelector("#demo-small-value").textContent = size.value);
  const speed = document.querySelector("#demo-speed");
  speed?.addEventListener("input", () => document.querySelector("#demo-speed-value").textContent = (speed.value / 10).toFixed(1));
  if (state.route === "settings") bindSettings();
  if (state.route === "features") bindFeatureSearch();
}

function bindSettings() {
  const theme = document.querySelector("#pref-theme");
  const language = document.querySelector("#pref-language");
  const scale = document.querySelector("#pref-scale");
  theme.value = state.prefs.theme;
  language.value = state.prefs.language;
  scale.value = state.prefs.fontScale;
  theme.addEventListener("change", () => { state.prefs.theme = theme.value; persist(); applyPreferences(); });
  language.addEventListener("change", () => { state.prefs.language = language.value; persist(); applyPreferences(); document.querySelector("#settings-result").textContent = language.value === "en" ? "Guide shell set to English. Articles remain in English." : "Traditional Chinese shell selected. Article translation is not yet complete."; });
  scale.addEventListener("input", () => { state.prefs.fontScale = Number(scale.value); persist(); applyPreferences(); });
  ["focus", "lowStimulation", "timeAwareness", "oneThing", "momentum", "animation"].forEach(key => {
    const input = document.querySelector(`#pref-${key}`);
    input.checked = Boolean(state.prefs[key]);
    input.addEventListener("change", () => { state.prefs[key] = input.checked; persist(); applyPreferences(); renderProgress(state.route); });
  });
  document.querySelector("#reset-settings").addEventListener("click", () => {
    state.prefs = { theme: "dark", language: "en", fontScale: 100, focus: false, lowStimulation: false, timeAwareness: false, oneThing: false, momentum: false, animation: true };
    state.progress = {}; state.custom = {}; persist(); renderPage();
  });
  const search = document.querySelector("#settings-search");
  search.addEventListener("input", () => {
    const query = search.value.toLocaleLowerCase();
    document.querySelectorAll("#settings-list .settings-row").forEach(row => row.hidden = !row.dataset.search.includes(query));
  });
}

function bindFeatureSearch() {
  document.querySelector("#feature-search").addEventListener("input", event => {
    const query = event.target.value.toLocaleLowerCase();
    document.querySelectorAll("#feature-rows tr").forEach(row => row.hidden = !row.dataset.search.includes(query));
  });
}

function bindSearches() {
  const input = document.querySelector("#nav-search");
  const wrapper = input.closest(".search-unit");
  let results = wrapper.querySelector(".guide-search-results");
  if (!results) { results = document.createElement("div"); results.className = "guide-search-results"; results.hidden = true; wrapper.append(results); }
  input.addEventListener("input", () => {
    const query = input.value.trim();
    if (!query) { results.hidden = true; results.replaceChildren(); return; }
    searchDocs(query, false).then(matches => {
      results.replaceChildren();
      matches.forEach(({route,title,text}) => {
        const a = document.createElement("a"); a.href = `#${route}`; a.innerHTML = `<strong>${escapeHtml(title)}</strong><small>${escapeHtml(text.slice(0, 105))}</small>`;
        a.addEventListener("click", event => { event.preventDefault(); results.hidden = true; input.value = ""; setRoute(route); }); results.append(a);
      });
      if (!matches.length) { results.textContent = "No matching guide sections."; results.classList.add("empty-results"); }
      else results.classList.remove("empty-results");
      results.hidden = false;
    });
  });
  document.addEventListener("pointerdown", event => { if (!wrapper.contains(event.target)) results.hidden = true; }, { once: true });
}

function escapeHtml(value) { return value.replace(/[&<>"']/g, ch => ({"&":"&amp;","<":"&lt;",">":"&gt;","\"":"&quot;","'":"&#39;"})[ch]); }

async function searchDocs(query, regex, flags = "iu") {
  const docs = [...articleSnippets, ...routes.map(route => ({ route, title: titles[route], text: content.innerText || "" }))];
  if (!regex) return docs.filter(doc => `${doc.title} ${doc.text}`.toLocaleLowerCase().includes(query.toLocaleLowerCase())).slice(0, 8);
  const result = await boundedRegex(query, docs.map(doc => `${doc.title} ${doc.text}`), flags);
  return result.error ? result : { found: result.found.map(index => docs[index]).filter(Boolean).slice(0, 8), elapsed: result.elapsed };
}

async function applyRegexToSurface(inputId, pattern, flags) {
  if (inputId === "nav-search") {
    const matches = await searchDocs(pattern, true, flags);
    const wrapper = document.querySelector("#nav-search").closest(".search-unit");
    const results = wrapper.querySelector(".guide-search-results");
    results.replaceChildren();
    if (matches.error) { results.textContent = `Search stopped: ${matches.error}`; }
    else matches.found.forEach(doc => {
      const a = document.createElement("a"); a.href = `#${doc.route}`; a.innerHTML = `<strong>${escapeHtml(doc.title)}</strong><small>${escapeHtml(doc.text.slice(0, 105))}</small>`;
      a.addEventListener("click", event => { event.preventDefault(); results.hidden = true; setRoute(doc.route); }); results.append(a);
    });
    results.hidden = false;
    return matches.error ? matches.error : `${matches.found.length} guide result(s) shown.`;
  }
  let rows = [];
  if (inputId === "settings-search") rows = [...document.querySelectorAll("#settings-list .settings-row")];
  else if (inputId === "feature-search") rows = [...document.querySelectorAll("#feature-rows tr")];
  else if (inputId === "context-search") rows = [...document.querySelectorAll("#context-menu [role=menuitem]")];
  else return "This field has no registered local results.";
  const matches = await boundedRegex(pattern, rows.map(row => row.dataset.search || row.textContent), flags);
  if (matches.error) return matches.error;
  const found = new Set(matches.found);
  rows.forEach((row, index) => row.hidden = !found.has(index));
  return `${found.size} result(s) shown for this field.`;
}

function boundedRegex(pattern, samples, flags = "iu", replacement = "") {
  return new Promise(resolve => {
    if (pattern.length > 256 || samples.some(sample => sample.length > 20000)) { resolve({ error: "Pattern or sample exceeds the local size limit." }); return; }
    const workerSource = `self.onmessage=({data})=>{try{const baseFlags=data.flags.includes("g")?data.flags:data.flags+"g";const re=new RegExp(data.pattern,baseFlags);const found=[];const detail=[];const start=performance.now();for(let i=0;i<data.samples.length;i++){const source=data.samples[i];re.lastIndex=0;let match;while((match=re.exec(source))&&detail.length<100){found.push(i);detail.push({index:i,match:match[0],at:match.index,captures:match.slice(1)});if(match[0].length===0)re.lastIndex++;if(performance.now()-start>300){self.postMessage({error:"Evaluation exceeded 300 ms and was stopped."});return}}if(performance.now()-start>300){self.postMessage({error:"Evaluation exceeded 300 ms and was stopped."});return}}const replacement=data.samples[0].replace(re,data.replacement).slice(0,2000);self.postMessage({found:[...new Set(found)],detail,elapsed:performance.now()-start,replacement})}catch(e){self.postMessage({error:e.message})}}`;
    const url = URL.createObjectURL(new Blob([workerSource], { type: "text/javascript" }));
    const worker = new Worker(url);
    const timeout = setTimeout(() => { worker.terminate(); URL.revokeObjectURL(url); resolve({ error: "Evaluation timed out and the worker was stopped." }); }, 400);
    worker.onmessage = event => { clearTimeout(timeout); worker.terminate(); URL.revokeObjectURL(url); resolve(event.data); };
    worker.postMessage({ pattern, flags, replacement, samples: samples.map(s => s.slice(0, 20000)) });
  });
}

function openRegexBuilder(inputId) {
  const input = document.getElementById(inputId);
  const anchor = document.querySelector(`[data-anchor="${inputId}"]`);
  if (!input || !anchor) return;
  const existing = anchor.querySelector(".regex-panel");
  if (existing) { anchor.hidden = !anchor.hidden; return; }
  anchor.hidden = false;
  const panel = document.createElement("section");
  panel.className = "regex-panel";
  panel.setAttribute("aria-label", `Search workbench for ${inputId}`);
  panel.innerHTML = `<div class="regex-head"><h3>Local search workbench</h3><button class="icon-button close-builder" aria-label="Close search workbench">×</button></div><div class="regex-grid"><label>Mode<select class="regex-mode"><option value="plain">Plain text</option><option value="regex">Regular expression</option></select></label><label>Flags<input class="regex-flags" value="iu" aria-label="Regular expression flags"></label><label>Pattern<input class="regex-pattern" aria-label="Search pattern" placeholder="A pattern for this field only"></label><label>Replace with<input class="regex-replace" aria-label="Replacement preview"></label><label>Test text<textarea class="regex-sample" aria-label="Sample text" placeholder="Try a sample locally"></textarea></label><label>Explain<select class="regex-help-mode"><option value="tokens">Token notes</option><option value="captures">Capture groups</option><option value="syntax">Syntax notes</option></select></label></div><div class="regex-output" aria-live="polite">Plain text mode. This workbench is local to this search field.</div><p class="regex-help">Engine: this browser’s JavaScript RegExp. Evaluation runs in a disposable worker with a 300 ms bound. JavaScript does not provide RegexBuddy parity; unsupported syntax and integrations remain unfinished.</p><button class="quiet-button save-snippet">Save pattern locally</button>`;
  anchor.append(panel);
  const pattern = panel.querySelector(".regex-pattern");
  const mode = panel.querySelector(".regex-mode");
  const flags = panel.querySelector(".regex-flags");
  const sample = panel.querySelector(".regex-sample");
  const output = panel.querySelector(".regex-output");
  pattern.value = input.value;
  sample.value = articleSnippets.map(doc => `${doc.title}: ${doc.text}`).join("\n").slice(0, 20000);
  panel.querySelector(".close-builder").addEventListener("click", () => { anchor.hidden = true; input.focus(); });
  panel.querySelector(".save-snippet").addEventListener("click", () => {
    const list = safeRead("download-manager-guide:regex-snippets:v1", []); list.unshift({ pattern: pattern.value, flags: flags.value, at: new Date().toISOString() });
    localStorage.setItem("download-manager-guide:regex-snippets:v1", JSON.stringify(list.slice(0, 40))); output.textContent = `Saved locally. ${list.length} pattern entries are in this browser profile.`;
  });
  const evaluate = async () => {
    if (mode.value === "plain") {
      input.value = pattern.value; input.dispatchEvent(new Event("input", { bubbles: true }));
      output.textContent = `Plain text search is active for this field. ${pattern.value.length} characters.`; return;
    }
    const replacementText = panel.querySelector(".regex-replace").value;
    const result = await boundedRegex(pattern.value, [sample.value], flags.value, replacementText);
    if (result.error) { output.textContent = `Pattern cannot run: ${result.error}`; return; }
    const matches = result.detail || [];
    const notes = matches.slice(0, 8).map((m,i) => `${i + 1}. ${JSON.stringify(m.match)} at ${m.at}; ${m.captures.length} capture groups${m.captures.length ? ` (${m.captures.map((capture,n) => `$${n+1}=${JSON.stringify(capture)}`).join(", ")})` : ""}`).join("\n");
    output.textContent = `${matches.length} match(es); ${Number(result.elapsed).toFixed(2)} ms.\n${notes || "No match. Zero-width patterns advance one code unit per match."}\n\nReplacement preview (first 2,000 chars):\n${result.replacement}`;
    input.value = pattern.value;
    const surfaceResult = await applyRegexToSurface(input.id, pattern.value, flags.value);
    output.textContent += `\n\n${surfaceResult} Pattern and flags stay bound to this field.`;
  };
  pattern.addEventListener("input", () => { if (!mode.value || mode.value === "plain") input.value = pattern.value; });
  [pattern, mode, flags, sample, panel.querySelector(".regex-replace"), panel.querySelector(".regex-help-mode")].forEach(el => el.addEventListener("input", evaluate));
  panel.querySelector(".regex-mode").addEventListener("change", () => { if (mode.value === "plain") input.value = pattern.value; });
  evaluate();
}

document.addEventListener("click", event => {
  const trigger = event.target.closest(".regex-trigger");
  if (!trigger) return;
  const wasOpen = trigger.getAttribute("aria-expanded") === "true";
  trigger.setAttribute("aria-expanded", String(!wasOpen));
  openRegexBuilder(trigger.dataset.builder);
});

document.querySelector("#theme-toggle").addEventListener("click", () => { state.prefs.theme = state.prefs.theme === "light" ? "dark" : "light"; persist(); applyPreferences(); });
document.querySelector("#settings-shortcut").addEventListener("click", () => setRoute("settings"));
window.addEventListener("hashchange", () => { const route = location.hash.slice(1); if (routes.includes(route)) { state.route = route; if (!state.tabs.includes(route)) state.tabs.push(route); persist(); renderPage(); } });
document.querySelectorAll("#primary-nav a[data-route]").forEach(link => link.addEventListener("click", event => { event.preventDefault(); setRoute(link.dataset.route); }));

const contextMenu = document.querySelector("#context-menu");
let contextTarget = null;
document.addEventListener("contextmenu", event => {
  const target = event.target.closest("body *");
  if (!target || ["INPUT", "TEXTAREA"].includes(target.tagName)) return;
  event.preventDefault(); contextTarget = target;
  contextMenu.hidden = false;
  const x = Math.min(event.clientX, innerWidth - 260); const y = Math.min(event.clientY, innerHeight - 300);
  contextMenu.style.left = `${Math.max(8,x)}px`; contextMenu.style.top = `${Math.max(8,y)}px`;
  document.querySelector("#context-search").value = "";
  setTimeout(() => document.querySelector("#context-search").focus(), 0);
});
document.addEventListener("keydown", event => { if ((event.shiftKey && event.key === "F10") || event.key === "ContextMenu") { event.preventDefault(); const active = document.activeElement; active?.dispatchEvent(new MouseEvent("contextmenu", { bubbles: true, clientX: 30, clientY: 70 })); } if (event.key === "Escape") { contextMenu.hidden = true; document.querySelector("#appearance-popover").hidden = true; } });
document.querySelector("#context-search").addEventListener("input", event => {
  const query = event.target.value.toLowerCase();
  contextMenu.querySelectorAll("[role=menuitem]").forEach(button => button.hidden = !button.textContent.toLowerCase().includes(query));
});
contextMenu.querySelectorAll("[data-action]").forEach(button => button.addEventListener("click", () => {
  if (button.dataset.action === "appearance") {
    const popover = document.querySelector("#appearance-popover"); popover.hidden = false;
    document.querySelector("#element-accent").value = getComputedStyle(contextTarget).getPropertyValue("--user-accent").trim() || "#e9944d";
    document.querySelector("#element-accent").oninput = e => { contextTarget.style.setProperty("--user-accent", e.target.value); contextTarget.style.borderColor = e.target.value; state.custom[contextTarget.id || contextTarget.tagName] = { accent: e.target.value, radius: Number(document.querySelector("#element-radius").value) }; persist(); };
    document.querySelector("#element-radius").oninput = e => { contextTarget.style.borderRadius = `${e.target.value}px`; };
  } else if (button.dataset.action === "lock") {
    document.querySelector("#lock-confirm").checked = contextTarget.classList.contains("locked-element"); document.querySelector("#lock-dialog").showModal();
  } else if (button.dataset.action === "copy-link") {
    const heading = contextTarget.closest("section, article")?.querySelector("h1,h2,h3");
    if (heading?.id) { navigator.clipboard?.writeText(`${location.origin}${location.pathname}#${state.route}#${heading.id}`); }
  }
  contextMenu.hidden = true;
}));
document.querySelector("#lock-dialog").addEventListener("close", () => {
  if (!contextTarget) return;
  const locked = document.querySelector("#lock-confirm").checked;
  contextTarget.classList.toggle("locked-element", locked);
  contextTarget.dataset.locked = String(locked);
});
document.querySelectorAll(".close-popover").forEach(button => button.addEventListener("click", () => document.querySelector("#appearance-popover").hidden = true));
document.querySelector("#reset-element-style").addEventListener("click", () => { if (contextTarget) { contextTarget.style.borderColor = ""; contextTarget.style.borderRadius = ""; contextTarget.style.removeProperty("--user-accent"); } });

function applyCustomAppearance() {
  document.querySelectorAll("[id]").forEach(el => {
    const style = state.custom[el.id];
    if (style?.accent) { el.style.setProperty("--user-accent", style.accent); el.style.borderColor = style.accent; }
    if (style?.radius) el.style.borderRadius = `${style.radius}px`;
  });
}

let openedAt = Date.now();
setInterval(() => {
  if (state.prefs.timeAwareness && state.route === "settings") {
    const el = document.querySelector("#settings-result");
    if (el) el.textContent = `This guide session has been open for ${Math.floor((Date.now()-openedAt)/60000)} minutes. Guide preferences stay on this device.`;
  }
}, 60000);

applyPreferences();
if (!routes.includes(state.route)) state.route = "home";
if (!state.tabs.includes(state.route)) state.tabs.push(state.route);
persist();
renderPage();
