// Core Bridge, Reactive State, Resize/Theme Engine & 8-Tab Router
window.Aether = (() => {
  const pending = new Map();
  let reqSeq = 1;
  let saveTimer = null;
  let tabGen = 0;
  let rafRender = 0;
  const lastFetch = {};
  const imgProxyCache = new Map();
  let overlayPreviewOn = false;

  const state = {
    tab: "home",
    config: null,
    specs: null,
    ecosystem: null,
    optAudit: null,
    dnsBench: null,
    session: {},
    protocol: { registered: false, command: "" },
    multiInstanceActive: false,
    activeVersionDir: "",
    systemRegisteredHash: "",
    installedVersions: [],
    versionCatalog: null,
    versionFilter: "all",
    versionBranch: "all",
    versionSearch: "",
    versionPageLimit: 100,
    mirrors: [],
    installerBlocked: false,
    robloxHealth: null,
    pingRegions: null,
    snapshots: [],
    download: null,
    fontsData: null,
    fontSearch: "",
    fontCat: "all",
    fontPreviewSize: 22,
    fontStagePreview: null,
    loadedFontFaces: new Set(),
    modsData: [],
    modsLib: [],
    modLibCat: "Все",
    accounts: [],
    activeSessions: [],
    selectedAccountIds: [],
    accountLink: "",
    playtimeData: null,
    ptAccount: "all",
    ptCustomizeOpen: false,
    ptSearch: "",
    ptPeriod: "all",
    ptSort: "time",
    chartsCat: "top-playing-now",
    chartsQuery: "",
    chartsData: null,
    chartsLoading: false,
    chartsDetail: null,
    chartsDetailLoading: false,
    privData: null,
    privQuery: "",
    privPage: 1,
    privLoading: false,
    privDetail: null,
    privDetailLoading: false,
    chartsPeriod: "d7",
    cacheInfo: null,
    pcSubTab: "boost",
    fflagSubTab: "presets",
    fflagRawText: "",
    fflagValidation: null,
    fflagCompiledPreview: "",
    serverSubTab: "live",
    serverBrowsePlaceId: "2753915549",
    serverBrowseSort: "Asc",
    serverBrowseData: null,
    settingsSubTab: "style",
    robloxLogFilter: "all",
    robloxLogData: { file: "", lines: [] },
    logs: [],
    telemetry: {
      sysCpu: 0, ramUsedPct: 0, ramUsedMb: 0, ramTotalMb: 0,
      rbxRamMb: 0, rbxThreads: 0, rbxHandles: 0, instanceCount: 0,
      isRunning: false, sessionSec: 0, pingMs: -1, timerResActive: false, discordConnected: false
    },
    histCpu: Array(26).fill(0),
    histRam: Array(26).fill(0),
    histRbx: Array(26).fill(0)
  };

  function invoke(method, payload = {}) {
    return new Promise((resolve, reject) => {
      if (!window.chrome?.webview) return reject(new Error("WebView2 bridge unavailable"));
      const id = String(reqSeq++);
      pending.set(id, { resolve, reject });
      window.chrome.webview.postMessage({ id, method, payload });
    });
  }

  function esc(s) {
    return String(s ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
  }

  function parsePlaceInput(raw) {
    const str = String(raw || "").trim();
    if (/^\d+$/.test(str)) return parseInt(str, 10);
    const m = str.match(/games\/(\d+)/i) || str.match(/placeId=(\d+)/i);
    return m ? parseInt(m[1], 10) : 0;
  }

  function fmtBytes(b) {
    if (!b || b <= 0) return "0 MB";
    if (b < 1048576) return (b / 1024).toFixed(1) + " KB";
    if (b < 1073741824) return (b / 1048576).toFixed(1) + " MB";
    return (b / 1073741824).toFixed(2) + " GB";
  }

  function fmtDur(sec) {
    sec = Math.max(0, Math.floor(sec || 0));
    const h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
    return h > 0 ? `${h}h ${String(m).padStart(2, "0")}m` : `${m}m ${String(s).padStart(2, "0")}s`;
  }

  function toast(msg, kind = "info") {
    const stack = document.getElementById("toast-stack");
    if (!stack) return;
    const el = document.createElement("div");
    el.className = `toast ${kind}`;
    el.textContent = msg;
    stack.appendChild(el);
    setTimeout(() => { el.style.opacity = "0"; el.style.transform = "translateY(6px)"; el.style.transition = "0.2s"; setTimeout(() => el.remove(), 220); }, 3300);
  }

  function openModal(html) {
    const m = document.getElementById("modal-backdrop");
    m.innerHTML = `<div class="modal-box">${html}</div>`;
    m.style.display = "grid";
    m.onclick = (e) => { if (e.target === m) closeModal(); };
  }

  function closeModal() {
    const m = document.getElementById("modal-backdrop");
    m.style.display = "none";
    m.innerHTML = "";
  }

  function hexToRgb(hex) {
    const m = /^#?([a-f\d]{2})([a-f\d]{2})([a-f\d]{2})$/i.exec(hex || "#5B9BF5");
    return m ? `${parseInt(m[1], 16)}, ${parseInt(m[2], 16)}, ${parseInt(m[3], 16)}` : "91, 155, 245";
  }

  // Ultra-lightweight silk wave canvas engine (pauses automatically in background / non-wave modes)
  let waveRaf = 0;
  let wavePhase = 0;
  let waveLastTs = 0;
  const WAVE_PALETTES = {
    silk:   { dark: [[125,211,252],[196,181,253],[251,207,232],[153,246,228]], light: [[125,211,252],[196,181,253],[251,207,232],[153,246,228]] },
    aurora: { dark: [[45,212,191],[129,140,248],[56,189,248],[168,85,247]],   light: [[94,234,212],[165,180,252],[125,211,252],[216,180,254]] },
    sunset: { dark: [[251,146,60],[244,114,182],[251,191,36],[192,132,252]],  light: [[253,186,116],[249,168,212],[253,224,71],[216,180,254]] },
    ocean:  { dark: [[56,189,248],[52,211,153],[96,165,250],[45,212,191]],    light: [[125,211,252],[110,231,183],[147,197,253],[153,246,228]] }
  };

  function stopWaveCanvas() {
    if (waveRaf) { cancelAnimationFrame(waveRaf); waveRaf = 0; }
    waveLastTs = 0;
  }

  function renderWaveFrame(ts) {
    waveRaf = 0;
    const ap = state.config?.appearance;
    if (!ap || (ap.bgMode || "wave") !== "wave" || document.hidden) return;
    const canvas = document.getElementById("bg-wave-canvas");
    if (!canvas) return;
    const w = 192, h = 108;
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    const dt = waveLastTs ? Math.min(0.08, (ts - waveLastTs) / 1000) : 0.016;
    waveLastTs = ts;
    const speed = (ap.bgWaveSpeed ?? 100) / 100;
    if (ap.animations !== false) wavePhase += dt * 0.55 * speed;

    const isLight = ap.theme === "porcelain";
    const palId = ap.livePalette || "silk";
    let cols;
    if (palId === "auto") {
      if (isLight) cols = WAVE_PALETTES.silk.light;
      else {
        const ac = hexToRgb(ap.accentColor || "#6366F1").split(",").map(n => parseInt(n.trim(), 10));
        cols = [ac, [99,102,241], [20,184,166], [139,92,246]];
      }
    } else {
      cols = (WAVE_PALETTES[palId] || WAVE_PALETTES.silk)[isLight ? "light" : "dark"];
    }

    ctx.clearRect(0, 0, w, h);
    ctx.fillStyle = isLight ? "#EDF0F5" : "#07070B";
    ctx.fillRect(0, 0, w, h);

    const t = wavePhase;
    const alpha = isLight ? 0.62 : 0.42;
    ctx.globalCompositeOperation = isLight ? "source-over" : "screen";

    for (let i = 0; i < 4; i++) {
      const c1 = cols[i % cols.length], c2 = cols[(i + 1) % cols.length];
      const ang = (i * 0.85) + Math.sin(t * (0.6 + i * 0.17) + i) * 0.55;
      const cx = w * (0.5 + Math.sin(t * (0.45 + i * 0.13) + i * 1.7) * 0.34);
      const cy = h * (0.5 + Math.cos(t * (0.38 + i * 0.15) + i * 2.1) * 0.32);
      const dx = Math.cos(ang) * w * 0.85, dy = Math.sin(ang) * h * 0.85;
      const g = ctx.createLinearGradient(cx - dx, cy - dy, cx + dx, cy + dy);
      g.addColorStop(0, "rgba(0,0,0,0)");
      g.addColorStop(0.32, `rgba(${c1[0]},${c1[1]},${c1[2]},${alpha})`);
      g.addColorStop(0.68, `rgba(${c2[0]},${c2[1]},${c2[2]},${(alpha * 0.88).toFixed(2)})`);
      g.addColorStop(1, "rgba(0,0,0,0)");
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, w, h);
    }
    ctx.globalCompositeOperation = "source-over";

    if (ap.animations !== false && !document.hidden) waveRaf = requestAnimationFrame(renderWaveFrame);
  }

  function syncWaveCanvas() {
    const ap = state.config?.appearance;
    const canvas = document.getElementById("bg-wave-canvas");
    if (!ap || !canvas) return;
    const isWave = (ap.bgMode || "wave") === "wave";
    canvas.style.display = isWave ? "block" : "none";
    stopWaveCanvas();
    if (isWave && !document.hidden) waveRaf = requestAnimationFrame(renderWaveFrame);
  }

  function applyAppearance() {
    const ap = state.config?.appearance;
    if (!ap) return;
    const b = document.body;
    const bgMode = ap.bgMode || (ap.liveStyle === "off" ? "solid" : "wave");
    b.dataset.theme = ap.theme || "obsidian";
    b.dataset.frame = ap.frameStyle === "chamfered" ? "rounded" : (ap.frameStyle || "rounded");
    b.dataset.density = ap.density || "balanced";
    b.dataset.sidebar = ap.sidebarMode || "full";
    b.dataset.spos = ap.sidebarPosition || "left";
    b.dataset.ambient = ap.ambientStyle || "glow";
    b.dataset.live = ap.liveStyle || "aurora";
    b.dataset.palette = ap.livePalette || "silk";
    b.dataset.bgMode = bgMode;
    b.dataset.grid = ap.gridPattern ? "1" : "0";
    b.dataset.anim = ap.animations ? "1" : "0";

    const r = document.documentElement.style;
    const ac = ap.accentColor || "#FFFFFF";
    r.setProperty("--accent", ac);
    r.setProperty("--accent-rgb", hexToRgb(ac));
    const rgb = hexToRgb(ac).split(",").map(n => parseInt(n.trim(), 10));
    const lum = (0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]) / 255;
    r.setProperty("--accent-fg", lum > 0.58 ? "#09090B" : "#FFFFFF");
    r.setProperty("--radius", (ap.borderRadius ?? 14) + "px");
    r.setProperty("--bw", (ap.borderWidth ?? 1) + "px");
    r.setProperty("--glow", ((ap.glowIntensity ?? 42) / 100).toFixed(2));
    r.setProperty("--live-alpha", ((ap.liveIntensity ?? 65) / 100).toFixed(2));
    r.setProperty("--bg-blur", (bgMode === "wave" ? Math.max(18, ap.bgBlur ?? 12) : (ap.bgBlur ?? 12)) + "px");
    r.setProperty("--bg-brightness", ((ap.bgBrightness ?? 85) / 100).toFixed(2));
    r.setProperty("--glass-opacity", String(ap.bgGlassOpacity ?? 72));
    r.setProperty("--ui-scale", ((ap.uiScale ?? 100) / 100).toFixed(2));
    let customStyle = document.getElementById("lumi-custom-ui-font");
    if (ap.customFontUrl) {
      if (!customStyle) {
        customStyle = document.createElement("style");
        customStyle.id = "lumi-custom-ui-font";
        document.head.appendChild(customStyle);
      }
      const cssRule = `@font-face{font-family:"LumiCustomFont";src:url("${ap.customFontUrl}");font-display:swap;}`;
      if (customStyle.textContent !== cssRule) customStyle.textContent = cssRule;
    } else if (customStyle) {
      customStyle.remove();
    }
    const resolveFont = (val, fallback) => {
      if (!val || val === "inherit") return fallback;
      if (val === "__custom__" && ap.customFontUrl) return `"LumiCustomFont", "Onest", "Segoe UI", sans-serif`;
      return `"${val}", "Onest", "Segoe UI Variable", "Segoe UI", system-ui, sans-serif`;
    };
    const sansStack = resolveFont(ap.uiFont || "Onest", `"Onest", "Segoe UI Variable", "Segoe UI", system-ui, sans-serif`);
    const headStack = (ap.headingFont && ap.headingFont !== "inherit") ? resolveFont(ap.headingFont, sansStack) : sansStack;
    const monoStack = (ap.monoFont && ap.monoFont !== "inherit")
      ? `"${ap.monoFont}", "Cascadia Mono", Consolas, monospace`
      : sansStack;
    const fsz = Math.max(12, Math.min(18, ap.fontSize ?? ap.uiFontSize ?? 14));
    r.setProperty("--font-sans", sansStack);
    r.setProperty("--font-ui", sansStack);
    r.setProperty("--font-heading", headStack);
    r.setProperty("--font-mono", monoStack);
    r.setProperty("--font-size-base", fsz + "px");
    r.setProperty("--font-size", fsz + "px");
    r.setProperty("--font-weight-body", String(ap.fontWeightBody ?? 400));
    r.setProperty("--font-weight-heading", String(ap.fontWeightHeading ?? 700));
    r.setProperty("--letter-spacing", ((ap.letterSpacing ?? 0) / 100).toFixed(3) + "em");
    r.setProperty("--line-height", ((ap.lineHeight ?? 145) / 100).toFixed(2));
    r.setProperty("--num-variant", (ap.tabularNums ?? true) ? "tabular-nums" : "normal");

    if (ap.useCustomColors) {
      r.setProperty("--bg", ap.customBg || "#0B0D12");
      r.setProperty("--bg-elev", ap.customBg || "#0B0D12");
      r.setProperty("--surface", ap.customSurface || "#161A24");
      r.setProperty("--surface-top", ap.customSurface || "#161A24");
      r.setProperty("--text", ap.customText || "#F2F5FA");
    } else {
      ["--bg","--bg-elev","--surface","--surface-top","--text"].forEach(k => r.removeProperty(k));
    }

    const bn = document.querySelector(".brand-name");
    if (bn) bn.textContent = (ap.brandTitle && ap.brandTitle !== "AETHERSTRAP" && ap.brandTitle !== "ZERO LAUNCHER" ? ap.brandTitle : "LUMI LAUNCHER").toUpperCase();

    const icoVar = ap.iconVariant === "dark" ? "dark" : "light";
    const icoFile = icoVar === "dark" ? "zero-dark.png" : "zero.png";
    const bi = document.querySelector(".brand-ico");
    if (bi) {
      const targetSrc = `https://aetherapp.local/${icoFile}?v=82`;
      if (bi.getAttribute("src") !== targetSrc) bi.setAttribute("src", targetSrc);
    }
    invoke("window.icon", { variant: icoVar }).catch(() => {});

    const grain = document.getElementById("bg-grain");
    if (grain) grain.style.opacity = ((ap.grainOpacity ?? 2) / 100).toFixed(3);

    const amb = document.getElementById("bg-ambient");
    if (amb) {
      if (bgMode === "preset") {
        amb.style.backgroundImage = `url("https://aetherapp.local/Backgrounds/${encodeURIComponent(ap.bgPreset || "silk_wave")}.jpg")`;
      } else if (bgMode === "custom" && ap.bgCustomPath) {
        const fname = ap.bgCustomPath.split(/[\\/]/).pop() || "";
        amb.style.backgroundImage = fname ? `url("https://zerobg.local/${encodeURIComponent(fname)}")` : "none";
      } else {
        amb.style.backgroundImage = "none";
      }
    }
    syncWaveCanvas();

    const wp = document.getElementById("bg-wallpaper");
    if (wp) { wp.style.backgroundImage = "none"; wp.style.opacity = "0"; }

    const isLight = ap.theme === "porcelain";
    const resolvedBg = getComputedStyle(b).getPropertyValue("--bg").trim() || (isLight ? "#EDF0F5" : "#09090B");
    const borderHex = isLight ? "#CBD5E1" : (ap.accentColor || "#282832");
    invoke("window.borderColor", { color: borderHex, bg: resolvedBg, isLight }).catch(() => {});
  }

  function saveConfig(immediate = false) {
    if (!state.config) return;
    applyAppearance();
    clearTimeout(saveTimer);
    if (immediate) return invoke("config.save", state.config);
    saveTimer = setTimeout(() => invoke("config.save", state.config), 220);
  }

  function ensureFontFace(fontItem) {
    const family = "AF_" + fontItem.fileName.replace(/[^a-zA-Z0-9]/g, "_");
    if (state.loadedFontFaces.has(family)) return family;
    state.loadedFontFaces.add(family);
    const face = new FontFace(family, `url("${fontItem.previewUrl}")`);
    face.load().then(f => document.fonts.add(f)).catch(() => {});
    return family;
  }

  function sparkSvg(arr, maxVal = 100, stroke = "var(--accent)") {
    const w = 180, h = 34, n = arr.length;
    const pts = arr.map((v, i) => {
      const x = (i / Math.max(1, n - 1)) * w;
      const y = h - 3 - (Math.min(maxVal, Math.max(0, v)) / Math.max(1, maxVal)) * (h - 6);
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    }).join(" ");
    const area = `0,${h} ${pts} ${w},${h}`;
    return `<svg class="spark-svg" viewBox="0 0 ${w} ${h}" preserveAspectRatio="none">
      <polygon points="${area}" fill="${stroke}" fill-opacity="0.14"/>
      <polyline points="${pts}" fill="none" stroke="${stroke}" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>
    </svg>`;
  }

  const NAV_ITEMS = [
    { group: "g_core", id: "home", icon: "i-home", label: "nav_home", sub: "Запуск и игры", rgb: "91, 155, 245" },
    { group: "g_core", id: "playtime", icon: "i-clock", label: "nav_playtime", sub: "Трекер игр", rgb: "52, 211, 153" },
    { group: "g_core", id: "charts", icon: "i-trophy", label: "nav_charts", sub: "Онлайн и графики", rgb: "250, 204, 21" },
    { group: "g_core", id: "private", icon: "i-lock", label: "nav_private", sub: "rbxservers.xyz", rgb: "167, 139, 250" },
    { group: "g_core", id: "versions", icon: "i-versions", label: "nav_versions", sub: "Откат и архив", rgb: "167, 139, 250" },
    { group: "g_core", id: "pc", icon: "i-cpu", label: "nav_pc", sub: "Ползунки, FPS, ПК", rgb: "52, 211, 153" },
    { group: "g_engine", id: "fflags", icon: "i-flags", label: "nav_fflags", sub: "Движок и лимит FPS", rgb: "245, 176, 65" },
    { group: "g_engine", id: "fonts", icon: "i-font", label: "nav_fonts", sub: "Превью и замена", rgb: "56, 189, 248" },
    { group: "g_live", id: "accounts", icon: "i-shield", label: "Мультиаккаунт", sub: "Аккаунты и приватные", rgb: "250, 204, 21" },
    { group: "g_live", id: "servers", icon: "i-globe", label: "nav_servers", sub: "Пинг, комнаты, RPC", rgb: "45, 212, 191" },
    { group: "g_live", id: "settings", icon: "i-palette", label: "nav_settings", sub: "Темы, трей, бэкап", rgb: "148, 163, 184" }
  ];

  function renderNav() {
    const root = document.getElementById("nav-root");
    let html = "", lastGroup = "";
    for (const item of NAV_ITEMS) {
      if (item.group !== lastGroup) {
        lastGroup = item.group;
        html += `<div class="nav-group-title">${esc(t(item.group))}</div>`;
      }
      let badge = "";
      if (item.id === "versions") badge = `<span class="nav-badge ${state.installedVersions.length ? "" : "badge-warn"}">${state.installedVersions.length}</span>`;
      if (item.id === "accounts" && (state.telemetry.instanceCount || 0) > 0) badge = `<span class="nav-badge badge-live" id="nav-acc-badge">${state.telemetry.instanceCount}</span>`;
      if (item.id === "mods" && state.modsData.length) badge = `<span class="nav-badge">${state.modsData.filter(m => m.enabled).length}</span>`;
      if (item.id === "servers" && state.telemetry.isRunning) badge = `<span class="nav-badge badge-live">LIVE</span>`;
      html += `<button class="nav-item ${state.tab === item.id ? "active" : ""}" data-tab="${item.id}" title="${esc(t(item.label))}">
        <span class="nav-ico"><svg class="ic"><use href="#${item.icon}"/></svg></span>
        <span class="nav-text"><span class="nav-label">${esc(t(item.label))}</span></span>${badge}
      </button>`;
    }
    html += `<button class="nav-item nav-uninstall" id="nav-uninstall-btn" title="Удалить лаунчер">
      <span class="nav-ico"><svg class="ic"><use href="#i-trash"/></svg></span>
      <span class="nav-text"><span class="nav-label">Удалить лаунчер</span></span>
    </button>`;
    root.innerHTML = `<div class="nav-indicator" id="nav-indicator"></div>` + html;
    root.querySelectorAll(".nav-item[data-tab]").forEach(btn => btn.onclick = () => switchTab(btn.dataset.tab));
    const unBtn = document.getElementById("nav-uninstall-btn");
    if (unBtn) unBtn.onclick = openUninstallModal;

    document.querySelectorAll("[data-i18n]").forEach(el => el.textContent = t(el.dataset.i18n));
    const sfMulti = document.getElementById("sf-multi-toggle");
    if (sfMulti && state.config) sfMulti.checked = !!state.config.integrations.multiInstance;
    requestAnimationFrame(() => positionNavIndicator(false));
  }

  function positionNavIndicator(animate = true) {
    const root = document.getElementById("nav-root");
    const ind = document.getElementById("nav-indicator");
    const active = root?.querySelector(".nav-item.active");
    if (!ind || !active) return;
    if (!animate) { ind.style.transition = "none"; }
    ind.style.transform = `translateY(${active.offsetTop}px)`;
    ind.style.height = active.offsetHeight + "px";
    ind.style.opacity = "1";
    if (!animate) { void ind.offsetWidth; ind.style.transition = ""; }
  }

  function syncSegIndicators(container) {
    (container || document).querySelectorAll(".seg-bar").forEach(bar => {
      let ind = bar.querySelector(".seg-indicator");
      if (!ind) {
        ind = document.createElement("div");
        ind.className = "seg-indicator";
        bar.prepend(ind);
      }
      const act = bar.querySelector(".seg-btn.active");
      if (!act) { ind.style.opacity = "0"; return; }
      ind.style.width = act.offsetWidth + "px";
      ind.style.height = act.offsetHeight + "px";
      ind.style.transform = `translate3d(${act.offsetLeft}px, ${act.offsetTop}px, 0)`;
      ind.style.opacity = "1";
    });
  }

  function openUninstallModal() {
    openModal(`
      <div class="card-head"><div class="card-title" style="color:#FF7A7A"><svg class="ic"><use href="#i-trash"/></svg>Полное удаление Lumi Launcher</div></div>
      <div class="stack">
        <div class="card-desc">Будут удалены сам лаунчер, ярлыки, автозапуск и записи в Windows. Версии Roblox можно оставить или установить заново через <strong>ZeroLauncherSetup.exe</strong>.</div>
        <label class="flex-between" style="cursor:pointer;padding:6px 0">
          <span style="font-size:12.5px">Удалить все настройки, моды, шрифты и кэш</span>
          <label class="switch sm"><input type="checkbox" id="un-data" checked><span></span></label>
        </label>
        <label class="flex-between" style="cursor:pointer;padding:6px 0">
          <span style="font-size:12.5px">Вернуть стандартный запуск roblox-player:</span>
          <label class="switch sm"><input type="checkbox" id="un-proto" checked><span></span></label>
        </label>
        <div class="flex-row" style="justify-content:flex-end;margin-top:6px;gap:8px">
          <button class="btn" id="un-cancel">Отмена</button>
          <button class="btn btn-danger" id="un-confirm"><svg class="ic-sm"><use href="#i-trash"/></svg>Удалить полностью</button>
        </div>
      </div>`);
    document.getElementById("un-cancel").onclick = closeModal;
    document.getElementById("un-confirm").onclick = async () => {
      const removeData = document.getElementById("un-data").checked;
      const restoreProtocol = document.getElementById("un-proto").checked;
      const r = await invoke("system.uninstall", { removeData, restoreProtocol });
      if (r.ok) toast("Удаление Lumi Launcher начато...", "warn");
      else toast("Ошибка удаления: " + r.message, "err");
    };
  }

  function updateTitlebar() {
    const running = state.telemetry.isRunning;
    const dot = document.getElementById("tb-dot");
    const st = document.getElementById("tb-status-text");
    const vc = document.getElementById("tb-ver-chip");
    if (dot) dot.className = "dot " + (running ? "live" : "ready");
    if (st) st.textContent = running ? `${t("running")} (${state.telemetry.instanceCount})` : t("ready");
    if (vc) {
      const h = state.config?.version?.activeVersionHash || "Нет версии";
      const pin = state.config?.version?.pinActiveVersion ? " [PIN]" : "";
      vc.textContent = h.replace("version-", "v-") + pin;
    }
  }

  function renderDownloadBanner() {
    const el = document.getElementById("dl-banner");
    const d = state.download;
    if (!d || d.stage === "done" || d.stage === "cancelled" || d.stage === "error") {
      el.style.display = "none";
      return;
    }
    const mbDone = d.bytesDone ? (d.bytesDone / 1048576).toFixed(1) : "0.0";
    const mbTot = d.bytesTotal ? (d.bytesTotal / 1048576).toFixed(1) : "?";
    el.style.display = "flex";
    el.innerHTML = `
      <span class="badge badge-accent">${esc(d.hash)}</span>
      <span style="font-size:12px;color:var(--text-2);min-width:200px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(d.message)}</span>
      <div class="dl-bar-wrap"><div class="dl-bar-fill" style="width:${d.percent}%"></div></div>
      <span class="mono" style="font-size:11.5px;min-width:175px;text-align:right">${d.percent}% · ${mbDone}/${mbTot} MB · ${d.speedMbps} MB/s</span>
      <button class="btn btn-sm btn-danger" id="btn-cancel-dl">Пауза</button>`;
    document.getElementById("btn-cancel-dl").onclick = () => invoke("versions.cancel");
  }

  function setActiveNavFast(tab) {
    const root = document.getElementById("nav-root");
    if (!root || !root.children.length) { renderNav(); return; }
    root.querySelectorAll(".nav-item[data-tab]").forEach(b => b.classList.toggle("active", b.dataset.tab === tab));
    positionNavIndicator(true);
  }

  function scheduleRender() {
    if (rafRender) return;
    rafRender = requestAnimationFrame(() => { rafRender = 0; renderView(); });
  }

  function fixBrokenImages(root) {
    if (!root) return;
    const applyProxy = async (img, orig) => {
      if (img.dataset.proxied) return;
      img.dataset.proxied = "1";
      try {
        const r = await invoke("servers.proxyImage", { url: orig });
        if (r && r.ok && r.dataUrl) {
          imgProxyCache.set(orig, r.dataUrl);
          img.style.visibility = "";
          img.src = r.dataUrl;
        } else {
          img.style.visibility = "hidden";
        }
      } catch {
        img.style.visibility = "hidden";
      }
    };

    root.querySelectorAll("img").forEach(img => {
      const orig = img.getAttribute("src") || "";
      if (!orig.startsWith("http")) return;
      if (imgProxyCache.has(orig)) {
        const cached = imgProxyCache.get(orig);
        if (cached) { if (img.src !== cached) img.src = cached; return; }
      }
      if (orig.includes("rbxcdn.com")) {
        applyProxy(img, orig);
        return;
      }
      if (img.complete && img.naturalWidth === 0) {
        applyProxy(img, orig);
        return;
      }
      img.addEventListener("error", () => applyProxy(img, orig), { once: true });
    });

    root.querySelectorAll('[style*="rbxcdn.com"]').forEach(async el => {
      if (el.dataset.bgProxied) return;
      const m = /url\(['"]?(https:\/\/[^'")\s]*rbxcdn\.com[^'")\s]*)['"]?\)/i.exec(el.getAttribute("style") || "");
      if (!m) return;
      el.dataset.bgProxied = "1";
      const orig = m[1];
      if (imgProxyCache.has(orig) && imgProxyCache.get(orig)) {
        el.style.backgroundImage = `url("${imgProxyCache.get(orig)}")`;
        return;
      }
      try {
        const r = await invoke("servers.proxyImage", { url: orig });
        if (r && r.ok && r.dataUrl) {
          imgProxyCache.set(orig, r.dataUrl);
          el.style.backgroundImage = `url("${r.dataUrl}")`;
        }
      } catch {}
    });
  }

  function switchTab(tab) {
    if (tab === "mods") tab = "home";
    if (state.tab === tab && document.getElementById("view-root")?.children.length) return;
    if (state.tab === "accounts" && tab !== "accounts") window.ViewsExtra?.stopSessionTimer?.();
    if (state.tab === "playtime" && tab !== "playtime") window.ViewsPlaytime?.stopTimer?.();
    const gen = ++tabGen;
    state.tab = tab;
    setActiveNavFast(tab);
    const vr = document.getElementById("view-root");
    if (vr) { vr.scrollTop = 0; vr.classList.remove("switching"); void vr.offsetWidth; vr.classList.add("switching"); }
    renderView();

    const stale = (k, ttlMs = 30000) => !lastFetch[k] || (Date.now() - lastFetch[k] > ttlMs);
    (async () => {
      if (tab === "playtime") {
        await refreshPlaytime(gen);
      } else if (tab === "charts") {
        if (!state.chartsData) await refreshCharts(false, gen);
      } else if (tab === "private") {
        if (!state.privData) await refreshPrivateServers(false, gen);
      } else if (tab === "versions") {
        if (!state.versionCatalog) await refreshVersions(false, gen);
        if (gen === tabGen && stale("instBlock", 20000)) { lastFetch.instBlock = Date.now(); refreshInstallerBlock(gen); }
      } else if (tab === "pc") {
        const tasks = [];
        if (!state.ecosystem || stale("eco", 30000)) { lastFetch.eco = Date.now(); tasks.push(refreshEcosystem(gen)); }
        if (!state.cacheInfo || stale("cache", 30000)) { lastFetch.cache = Date.now(); tasks.push(refreshCache(gen)); }
        if (!state.optAudit || stale("audit", 30000)) { lastFetch.audit = Date.now(); tasks.push(refreshOptAudit(gen)); }
        if (tasks.length) await Promise.all(tasks);
      } else if (tab === "fonts" && !state.fontsData) {
        await refreshFonts(gen);
      } else if (tab === "accounts") {
        await refreshAccounts(gen);
      } else if (tab === "mods" && stale("mods", 15000)) {
        lastFetch.mods = Date.now(); await refreshMods(gen);
      } else if (tab === "fflags" && stale("fflags", 10000)) {
        lastFetch.fflags = Date.now(); await refreshCompiledFlags(gen);
      } else if (tab === "settings") {
        if (state.settingsSubTab === "system" && stale("snaps", 15000)) { lastFetch.snaps = Date.now(); refreshSnapshots(gen); }
        if (state.settingsSubTab === "logs") await refreshRobloxLogs(gen);
      }
    })();
  }

  function renderView() {
    const root = document.getElementById("view-root");
    if (!state.config || !root) return;
    const ae = document.activeElement;
    const focusId = (ae && root.contains(ae) && ae.id) ? ae.id : null;
    const selStart = focusId && typeof ae.selectionStart === "number" ? ae.selectionStart : null;
    const selEnd = focusId && typeof ae.selectionEnd === "number" ? ae.selectionEnd : null;

    const views = {
      home: window.ViewsCore.home,
      playtime: window.ViewsPlaytime.playtime,
      charts: window.ViewsCharts.charts,
      private: window.ViewsPrivate.view,
      versions: window.ViewsCore.versions,
      pc: window.ViewsCore.pc,
      fflags: window.ViewsCore.fflags,
      fonts: window.ViewsCore.fonts,
      accounts: window.ViewsExtra.accounts,
      mods: window.ViewsExtra.mods,
      servers: window.ViewsExtra.servers,
      settings: window.ViewsExtra.settings
    };
    (views[state.tab] || views.home)(root);
    fixBrokenImages(root);
    requestAnimationFrame(() => syncSegIndicators(root));

    if (focusId) {
      const next = document.getElementById(focusId);
      if (next) { next.focus(); if (selStart !== null && next.setSelectionRange) try { next.setSelectionRange(selStart, selEnd); } catch {} }
    }
    updateTitlebar();
  }

  async function refreshPrivateServers(force = false, gen = tabGen) {
    state.privLoading = true;
    if (gen === tabGen && state.tab === "private" && !state.privData) scheduleRender();
    try {
      const q = (state.privQuery || "").trim();
      state.privData = q
        ? await invoke("privateServers.search", { query: q })
        : await invoke("privateServers.list", { page: state.privPage || 1, force });
    } catch (e) { toast("Ошибка загрузки rbxservers.xyz: " + e.message, "err"); }
    finally {
      state.privLoading = false;
      if (gen === tabGen && state.tab === "private") scheduleRender();
    }
  }

  async function refreshCharts(force = false, gen = tabGen) {
    state.chartsLoading = true;
    if (gen === tabGen && state.tab === "charts" && !state.chartsData) scheduleRender();
    try {
      state.chartsData = await invoke("charts.list", {
        category: state.chartsCat || "top-playing-now",
        force,
        query: state.chartsQuery || "",
        limit: state.chartsLimit || 50
      });
    } catch (e) { toast("Ошибка загрузки чартов: " + e.message, "err"); }
    finally {
      state.chartsLoading = false;
      if (gen === tabGen && state.tab === "charts") scheduleRender();
    }
  }

  async function refreshPlaytime(gen = tabGen) {
    try {
      state.playtimeData = await invoke("playtime.get", { accountKey: state.ptAccount || "all" });
      if (gen === tabGen && (state.tab === "playtime" || state.tab === "home")) scheduleRender();
      if (!state._ptMetaSynced && (state.playtimeData?.games || []).some(g => !g.iconUrl || !g.bannerUrl || (g.name || "").startsWith("Place "))) {
        state._ptMetaSynced = true;
        const mr = await invoke("playtime.refreshMeta");
        if (mr?.updated > 0) {
          state.playtimeData = await invoke("playtime.get", { accountKey: state.ptAccount || "all" });
          if (state.tab === "playtime" || state.tab === "home") scheduleRender();
        }
      }
    } catch {}
  }

  async function refreshVersions(force = false, gen = tabGen) {
    try {
      state.versionCatalog = await invoke("versions.catalog", { force });
      state.installedVersions = state.versionCatalog.installed || [];
      state.activeVersionDir = state.versionCatalog.activePath || "";
      state.systemRegisteredHash = state.versionCatalog.systemRegisteredHash || "";
      renderNav();
      if (gen === tabGen && (state.tab === "versions" || state.tab === "home")) scheduleRender();
    } catch (e) { toast("Ошибка каталога: " + e.message, "err"); }
  }

  async function refreshOptAudit(gen = tabGen) {
    try {
      state.optAudit = await invoke("optimizer.audit");
      if (gen === tabGen && state.tab === "pc") scheduleRender();
    } catch {}
  }

  async function refreshEcosystem(gen = tabGen) {
    try {
      state.ecosystem = await invoke("optimizer.ecosystem");
      if (gen === tabGen && state.tab === "pc") scheduleRender();
    } catch {}
  }

  async function refreshFonts(gen = tabGen) {
    try {
      state.fontsData = await invoke("fonts.list");
      if (gen === tabGen && state.tab === "fonts") scheduleRender();
    } catch (e) { toast(e.message, "err"); }
  }

  async function refreshAccounts(gen = tabGen) {
    try {
      const r = await invoke("accounts.list");
      const prevAccCount = (state.accounts || []).length;
      state.accounts = r.accounts || [];
      state.activeSessions = r.sessions || [];
      if (typeof r.multiActive === "boolean") state.multiInstanceActive = r.multiActive;
      renderNav();
      if (gen === tabGen && state.tab === "accounts") {
        if (document.getElementById("ses-list") && prevAccCount === state.accounts.length) {
          window.ViewsExtra?.patchActiveSessions?.();
        } else {
          scheduleRender();
        }
      }
    } catch {}
  }

  let lastSesPoll = 0;
  async function refreshActiveSessions() {
    try {
      const r = await invoke("accounts.sessions");
      state.activeSessions = r.sessions || [];
      if (state.tab === "accounts" && window.ViewsExtra?.patchActiveSessions) window.ViewsExtra.patchActiveSessions();
    } catch {}
  }

  async function refreshMods(gen = tabGen) {
    try {
      const r = await invoke("mods.list");
      state.modsData = r.mods || [];
      if (r.library) state.modsLib = r.library;
      renderNav();
      if (gen === tabGen && state.tab === "mods") scheduleRender();
    } catch {}
  }

  async function refreshCache(gen = tabGen) {
    try {
      state.cacheInfo = await invoke("optimizer.scanCache");
      if (gen === tabGen && state.tab === "pc") scheduleRender();
    } catch {}
  }

  async function refreshCompiledFlags(gen = tabGen) {
    try {
      const r = await invoke("fflags.compile");
      state.fflagCompiledPreview = JSON.stringify(r.flags || {}, null, 2);
      if (!state.fflagRawText) state.fflagRawText = JSON.stringify(state.config.fFlags.customFlags || {}, null, 2);
      if (gen === tabGen && state.tab === "fflags") scheduleRender();
    } catch {}
  }

  async function refreshRobloxLogs(gen = tabGen) {
    try {
      state.robloxLogData = await invoke("logs.getRoblox", { filter: state.robloxLogFilter });
      if (gen === tabGen && state.tab === "settings") scheduleRender();
    } catch {}
  }

  async function refreshHealth() {
    try {
      state.robloxHealth = await invoke("servers.health");
      if (state.tab === "home") scheduleRender();
    } catch {}
  }

  async function refreshInstallerBlock(gen = tabGen) {
    try {
      const r = await invoke("versions.installerBlock");
      state.installerBlocked = !!r.blocked;
      if (gen === tabGen && state.tab === "versions") scheduleRender();
    } catch {}
  }

  async function refreshSnapshots(gen = tabGen) {
    try {
      const r = await invoke("snapshots.list");
      state.snapshots = r.snapshots || [];
      if (gen === tabGen && state.tab === "settings") scheduleRender();
    } catch {}
  }

  // Command Palette (Ctrl+K)
  let cmdSel = 0;
  function buildCommands() {
    const cmds = [
      { label: "Запустить Roblox", cat: "Действие", key: "Ctrl+L", run: () => launchRoblox() },
      { label: "Починить картинки и текстуры Roblox", cat: "Фикс", run: async () => { const r = await invoke("optimizer.fixImages", { flushDns: true }); toast(r.message || "Готово", "ok"); } },
      { label: "Переключить игровой оверлей (FPS / Ping)", cat: "Оверлей", run: async () => { if (!state.config.overlay) state.config.overlay = {}; state.config.overlay.enabled = !state.config.overlay.enabled; await saveConfig(true); await invoke("overlay.sync", { preview: overlayPreviewOn }); toast(state.config.overlay.enabled ? "Игровой оверлей включён" : "Игровой оверлей выключен", "ok"); scheduleRender(); } },
      { label: "Автооптимизация под мой ПК", cat: "Буст", run: async () => { const r = await invoke("optimizer.autoProfile", { profile: "auto" }); if (r.ok) { state.config = r.config; await invoke("fflags.apply"); toast(`Профиль: ${r.profile.toUpperCase()}`, "ok"); renderView(); } } },
      { label: "Очистить кэш Roblox", cat: "Система", run: async () => { const r = await invoke("optimizer.cleanCache"); toast(`Освобождено ${fmtBytes(r.freedBytes)}`, "ok"); } },
      { label: "Проверить и починить Roblox", cat: "Ремонт", run: async () => { const r = await invoke("versions.repair"); toast((r.actions || []).join(" · "), r.ok ? "ok" : "err"); } },
      { label: "Закрыть все окна Roblox", cat: "Действие", run: async () => { const r = await invoke("launcher.killAll"); toast(`Закрыто: ${r.killed}`, "warn"); } },
      { label: "Свернуть в трей (режим 0% CPU)", cat: "Окно", run: () => invoke("window.toTray") },
      { label: "Переключить Мульти-окна", cat: "Сеть", run: async () => { const en = !state.config.integrations.multiInstance; const r = await invoke("launcher.toggleMulti", { enabled: en }); state.config.integrations.multiInstance = en; state.multiInstanceActive = r.active; renderNav(); toast(en ? "Мульти-окна ON" : "Мульти-окна OFF", "ok"); } }
    ];
    NAV_ITEMS.forEach((n, i) => cmds.push({ label: `Вкладка: ${t(n.label)}`, cat: "Навигация", key: `Ctrl+${i + 1}`, run: () => switchTab(n.id) }));
    (state.config?.favorites || []).forEach(g => cmds.push({ label: `Играть: ${g.name}`, cat: "Избранное", run: () => launchRoblox({ placeId: g.placeId }) }));
    (state.installedVersions || []).forEach(v => cmds.push({ label: `Версия: ${v.fileVersion || v.hash} (${v.hash})`, cat: "Версия", run: async () => { const r = await invoke("versions.setActive", { hash: v.hash, source: v.source }); if (r.ok) { state.config.version.activeVersionHash = v.hash; state.systemRegisteredHash = r.systemRegisteredHash; toast(r.message, "ok"); refreshVersions(false); } } }));
    [["carbon","#F4F4F5","Carbon Mono"],["zinc","#D4D4D8","Obsidian Zinc"],["stealth","#A1A1AA","Pitch Stealth"],["smoke","#E4E4E7","Matte Smoke"],["slate","#CBD5E1","Midnight Slate"],["copper","#D6A57C","Copper Noir"],["oled","#E8ECF4","OLED Void"],["aurora","#38D9C0","Midnight Aurora"],["sakura","#F472B6","Sakura Carbon"],["emerald","#34D399","Emerald"],["crimson","#F05A5A","Crimson"],["porcelain","#2563EB","Light"]].forEach(([id, ac, nm]) =>
      cmds.push({ label: `Тема: ${nm}`, cat: "Стиль", run: () => { state.config.appearance.theme = id; state.config.appearance.accentColor = ac; saveConfig(true); renderView(); } }));
    return cmds;
  }

  function openCommandPalette() {
    const bd = document.getElementById("cmd-backdrop");
    cmdSel = 0;
    const all = buildCommands();
    bd.style.display = "flex";
    bd.innerHTML = `<div class="cmd-box">
      <div class="cmd-head"><svg class="ic" style="color:var(--accent)"><use href="#i-search"/></svg><input class="cmd-input" id="cmd-in" placeholder="Введите команду, игру, версию или тему..." autocomplete="off"/><kbd>ESC</kbd></div>
      <div class="cmd-list" id="cmd-list"></div>
      <div class="cmd-foot"><span>↑↓ выбор · Enter выполнить</span><span>Ctrl+1..8 вкладки · Ctrl+L запуск</span></div>
    </div>`;
    bd.onclick = (e) => { if (e.target === bd) closeCommandPalette(); };
    const inp = document.getElementById("cmd-in");
    let cur = all;
    const draw = () => {
      const q = inp.value.trim().toLowerCase();
      cur = all.filter(c => !q || c.label.toLowerCase().includes(q) || c.cat.toLowerCase().includes(q)).slice(0, 14);
      cmdSel = Math.min(cmdSel, Math.max(0, cur.length - 1));
      const box = document.getElementById("cmd-list");
      box.innerHTML = cur.map((c, i) => `<div class="cmd-item ${i === cmdSel ? "sel" : ""}" data-ci="${i}"><span>${esc(c.label)}</span><div class="flex-row" style="gap:6px">${c.key ? `<kbd>${c.key}</kbd>` : ""}<span class="badge">${esc(c.cat)}</span></div></div>`).join("") || `<div style="padding:18px;text-align:center;color:var(--text-3)">Ничего не найдено</div>`;
      box.querySelectorAll("[data-ci]").forEach(el => el.onclick = () => { const c = cur[parseInt(el.dataset.ci, 10)]; closeCommandPalette(); c?.run(); });
    };
    inp.oninput = () => { cmdSel = 0; draw(); };
    inp.onkeydown = (e) => {
      if (e.key === "ArrowDown") { e.preventDefault(); cmdSel = (cmdSel + 1) % Math.max(1, cur.length); draw(); }
      else if (e.key === "ArrowUp") { e.preventDefault(); cmdSel = (cmdSel - 1 + Math.max(1, cur.length)) % Math.max(1, cur.length); draw(); }
      else if (e.key === "Enter" && cur[cmdSel]) { e.preventDefault(); const c = cur[cmdSel]; closeCommandPalette(); c.run(); }
      else if (e.key === "Escape") { e.preventDefault(); closeCommandPalette(); }
    };
    draw();
    inp.focus();
  }

  function closeCommandPalette() {
    const bd = document.getElementById("cmd-backdrop");
    if (bd) { bd.style.display = "none"; bd.innerHTML = ""; }
  }

  async function launchRoblox(opts = {}) {
    const silent = state.config?.appearance?.splashStyle === "silent";
    if (silent) toast("Подготовка и запуск Roblox...", "info");
    const r = await invoke("launcher.play", opts);
    if (!r.ok || silent) toast(r.message || (r.ok ? "Запущено" : "Ошибка"), r.ok ? "ok" : "err");
  }

  function bindEvents() {
    window.chrome.webview.addEventListener("message", ev => {
      const msg = ev.data;
      if (!msg) return;
      if (msg.type === "response") {
        const p = pending.get(msg.id);
        if (!p) return;
        pending.delete(msg.id);
        if (msg.ok) p.resolve(msg.data); else p.reject(new Error(msg.error || "RPC error"));
        return;
      }
      if (msg.type === "event") {
        if (msg.name === "ui.sleep") {
          document.body.dataset.anim = msg.data?.sleeping ? "0" : (state.config?.appearance?.animations ? "1" : "0");
          return;
        }
        if (msg.name === "telemetry.tick") {
          const prevInst = state.telemetry.instanceCount || 0;
          state.telemetry = msg.data;
          if ((msg.data.instanceCount || 0) !== prevInst) {
            renderNav();
            if (state.tab === "accounts") refreshAccounts();
            if (state.tab === "playtime" || state.tab === "home") refreshPlaytime();
          }
          if (state.tab === "playtime" && msg.data.isRunning && Date.now() - lastSesPoll >= 5000 && document.activeElement?.id !== "pt-search") {
            lastSesPoll = Date.now();
            refreshPlaytime();
          }
          if (state.tab === "accounts" && Date.now() - lastSesPoll >= 2000) {
            lastSesPoll = Date.now();
            refreshActiveSessions();
          }
          state.histCpu.push(msg.data.sysCpu); state.histCpu.shift();
          state.histRam.push(msg.data.ramUsedPct); state.histRam.shift();
          state.histRbx.push(Math.min(4096, msg.data.rbxRamMb)); state.histRbx.shift();
          const cb = document.getElementById("sf-cpu-bar"), cv = document.getElementById("sf-cpu-v");
          const rb = document.getElementById("sf-ram-bar"), rv = document.getElementById("sf-ram-v");
          if (cb) cb.style.width = msg.data.sysCpu + "%";
          if (cv) cv.textContent = msg.data.sysCpu + "%";
          if (rb) rb.style.width = msg.data.ramUsedPct + "%";
          if (rv) rv.textContent = msg.data.ramUsedPct + "%";
          updateTitlebar();
          if (state.tab === "home" && window.ViewsCore.patchHomeTelemetry) window.ViewsCore.patchHomeTelemetry();
          const gmb = document.getElementById("gm-status-badge");
          if (gmb) { const on = !!(state.telemetry.boostActive || (state.telemetry.isRunning && state.config?.optimizer?.enabled)); gmb.textContent = on ? "Буст активен" : "Ожидание Roblox"; gmb.className = "badge" + (on ? " badge-live" : ""); }
        } else if (msg.name === "version.progress") {
          state.download = msg.data;
          renderDownloadBanner();
          if (msg.data.stage === "done") {
            toast(`Версия ${msg.data.hash} установлена и активирована!`, "ok");
            refreshVersions(false);
          } else if (msg.data.stage === "cancelled") {
            toast("Загрузка на паузе — скачанные файлы сохранены для докачки", "warn");
            refreshVersions(false);
          } else if (msg.data.stage === "error") {
            toast(`Ошибка скачивания: ${msg.data.message}`, "err");
          }
        } else if (msg.name === "session.update") {
          state.session = msg.data;
          renderNav();
          if (state.tab === "playtime" || state.tab === "home") refreshPlaytime();
          if (state.tab === "servers" || state.tab === "home") renderView();
        } else if (msg.name === "session.joined") {
          const s = msg.data;
          const loc = s.serverCity ? `${s.serverCity}, ${s.serverCountry}` : s.serverIp;
          toast(`Сервер: ${s.gameName} • ${loc}${s.serverPingMs > 0 ? ` (${s.serverPingMs}ms)` : ""}`, "ok");
        } else if (msg.name === "ping.betterServer") {
          const d = msg.data || {};
          const stack = document.getElementById("toast-stack");
          if (stack) {
            const el = document.createElement("div");
            el.className = "toast warn";
            el.style.pointerEvents = "auto";
            el.innerHTML = `<div style="font-weight:700;margin-bottom:3px">Высокий пинг (${d.currentPing} мс)</div>
              <div style="font-size:11.5px;color:var(--text-2);margin-bottom:7px">${esc(d.gameName || "Игра")} — нашли сервер с <b>${d.bestPing} мс</b> (${d.playing}/${d.maxPlayers})</div>
              <div class="flex-row" style="gap:6px">
                <button class="btn btn-sm btn-primary" data-bp-go="1">Перейти (${d.bestPing} мс)</button>
                <button class="btn btn-sm" data-bp-close="1">Скрыть</button>
              </div>`;
            el.querySelector("[data-bp-go]").onclick = () => { el.remove(); launchRoblox({ placeId: d.placeId, jobId: d.jobId }); };
            el.querySelector("[data-bp-close]").onclick = () => el.remove();
            stack.appendChild(el);
            setTimeout(() => el.remove(), 22000);
          }
        } else if (msg.name === "versions.changed") {
          if (state.config?.version) state.config.version.activeVersionHash = msg.data.hash || "";
          state.systemRegisteredHash = msg.data.systemRegisteredHash || "";
          refreshVersions(false);
        } else if (msg.name === "log.entry") {
          state.logs.push(msg.data);
          if (state.logs.length > 400) state.logs.shift();
          if (state.tab === "settings" && state.settingsSubTab === "logs") window.ViewsExtra.appendConsoleLine(msg.data);
        }
      }
    });

    // 8-direction native Win32 resize handles
    document.querySelectorAll("[data-resize]").forEach(el => {
      el.addEventListener("mousedown", e => {
        if (e.button === 0) { e.preventDefault(); invoke("window.resize", { dir: el.dataset.resize }); }
      });
    });

    // Titlebar drag & controls
    document.querySelectorAll("[data-drag]").forEach(el => {
      el.addEventListener("mousedown", e => { if (e.button === 0) invoke("window.drag"); });
      el.addEventListener("dblclick", () => invoke("window.maximize"));
    });
    document.querySelectorAll(".win-controls, .win-btn").forEach(el => {
      el.addEventListener("mousedown", e => e.stopPropagation());
    });
    document.getElementById("btn-tray").onclick = (e) => { e.stopPropagation(); invoke("window.toTray"); };
    document.getElementById("btn-min").onclick = (e) => { e.stopPropagation(); invoke("window.minimize"); };
    document.getElementById("btn-max").onclick = (e) => { e.stopPropagation(); invoke("window.maximize"); };
    document.getElementById("btn-close").onclick = (e) => { e.stopPropagation(); invoke("window.close"); };
    const qp = document.getElementById("tb-quick-play"); if (qp) qp.onclick = () => launchRoblox();
    document.getElementById("tb-cmd-btn").onclick = () => openCommandPalette();
    document.getElementById("tb-status-chip").onclick = () => switchTab("servers");
    document.getElementById("tb-ver-chip").onclick = () => switchTab("versions");
    const bv = document.querySelector(".brand-ver");
    if (bv) { bv.style.cursor = "pointer"; bv.title = "Список изменений"; bv.onclick = async () => { const r = await invoke("app.changelog"); showWhatsNewModal(r); }; }
    document.getElementById("sf-live-mini").onclick = () => switchTab("pc");

    // Global keyboard shortcuts (Ctrl+K, Ctrl+L, Ctrl+1..8, Esc)
    window.addEventListener("keydown", e => {
      if (e.ctrlKey && e.key.toLowerCase() === "k") { e.preventDefault(); openCommandPalette(); }
      else if (e.ctrlKey && e.key.toLowerCase() === "l") { e.preventDefault(); launchRoblox(); }
      else if (e.ctrlKey && e.key >= "1" && e.key <= "9") {
        const idx = parseInt(e.key, 10) - 1;
        if (NAV_ITEMS[idx]) { e.preventDefault(); switchTab(NAV_ITEMS[idx].id); }
      } else if (e.key === "Escape") { closeCommandPalette(); closeModal(); }
    });
    // Single rAF-throttled Cursor Spotlight across cards & fix tiles
    let spotRaf = 0, spotEv = null;
    document.addEventListener("pointermove", e => {
      if (document.body.dataset.anim === "0") return;
      spotEv = e;
      if (spotRaf) return;
      spotRaf = requestAnimationFrame(() => {
        spotRaf = 0;
        const ev = spotEv;
        if (!ev) return;
        const el = ev.target?.closest?.(".card, .fix-tile");
        if (!el) return;
        const rect = el.getBoundingClientRect();
        el.style.setProperty("--mx", (ev.clientX - rect.left).toFixed(1) + "px");
        el.style.setProperty("--my", (ev.clientY - rect.top).toFixed(1) + "px");
      });
    }, { passive: true });
    window.addEventListener("resize", () => { positionNavIndicator(false); syncSegIndicators(document.getElementById("view-root")); });
    document.addEventListener("visibilitychange", () => {
      document.body.dataset.paused = document.hidden ? "1" : "0";
      syncWaveCanvas();
    });

    document.getElementById("sf-multi-toggle").onchange = async (e) => {
      const r = await invoke("launcher.toggleMulti", { enabled: e.target.checked });
      state.config.integrations.multiInstance = e.target.checked;
      state.multiInstanceActive = r.active;
      toast(e.target.checked ? (r.active ? "Мульти-окна активны" : "Закройте Roblox для активации мульти-окон") : "Мульти-окна выключены", r.ok ? "ok" : "warn");
    };
  }

  async function boot() {
    bindEvents();
    const init = await invoke("app.init");
    state.config = init.config;
    if (!state.config.overlay) state.config.overlay = { enabled: false, position: "top-left", layout: "horizontal", style: "mono", opacity: 82, fontSize: 12, showFps: true, showPing: true, showCpu: true, showRam: true, showRegion: true, showSessionTime: false, showClock: false, showGame: false };
    else if (state.config.overlay.opacity > 0 && state.config.overlay.opacity <= 1) state.config.overlay.opacity = Math.round(state.config.overlay.opacity * 100);
    if (state.config.appearance.frameStyle === "chamfered")
      state.config.appearance.frameStyle = "rounded";
    state.specs = init.specs;
    state.session = init.session || {};
    state.protocol = init.protocol || {};
    state.multiInstanceActive = !!init.multiInstanceActive;
    state.activeVersionDir = init.activeVersionDir || "";
    state.systemRegisteredHash = init.systemRegisteredHash || "";
    state.installedVersions = init.installedVersions || [];
    state.logs = init.recentLogs || [];
    applyAppearance();
    renderNav();
    renderView();
    requestAnimationFrame(() => invoke("window.uiReady").catch(() => {}));
    if (init.whatsNew) setTimeout(() => showWhatsNewModal(init.whatsNew), 250);
    refreshFavoriteThumbnails();
    refreshHealth();
    refreshPlaytime();
  }

  function showWhatsNewModal(data) {
    if (!data || !data.items || !data.items.length) return;
    const rows = data.items.map(it => `
      <div style="padding:10px 12px;border-radius:8px;background:var(--bg-elev);border:1px solid var(--border)">
        <div style="font-size:12.5px;font-weight:700;color:var(--text);margin-bottom:3px">${esc(it.title)}</div>
        <div style="font-size:11.5px;color:var(--text-2);line-height:1.45">${esc(it.desc)}</div>
      </div>`).join("");
    openModal(`
      <div class="card-head">
        <div class="card-title"><svg class="ic"><use href="#i-bolt"/></svg>Что нового в Lumi Launcher v${esc(data.version)}</div>
        <span class="badge">v${esc(data.version)}</span>
      </div>
      <div class="stack" style="max-height:320px;overflow-y:auto;gap:8px">${rows}</div>
      <div class="flex-row" style="justify-content:flex-end;margin-top:12px">
        <button class="btn btn-primary" id="wn-ok">Понятно</button>
      </div>`);
    document.getElementById("wn-ok").onclick = closeModal;
  }

  async function checkGithubUpdate() {
    try {
      const info = await invoke("update.check");
      if (!info || !info.available) return;
      const stack = document.getElementById("toast-stack");
      if (!stack) return;
      const el = document.createElement("div");
      el.className = "toast ok";
      el.style.pointerEvents = "auto";
      el.innerHTML = `<div style="font-weight:700;margin-bottom:3px">Доступно обновление v${esc(info.latestVersion)}</div>
        <div style="font-size:11.5px;color:var(--text-2);margin-bottom:7px">Текущая версия: v${esc(info.currentVersion)}</div>
        <div class="flex-row" style="gap:6px">
          <button class="btn btn-sm btn-primary" data-upd-go="1">Обновить сейчас</button>
          <button class="btn btn-sm" data-upd-cls="1">Позже</button>
        </div>`;
      el.querySelector("[data-upd-go]").onclick = async () => {
        toast("Скачиваем обновление с GitHub...", "info");
        const r = await invoke("update.install", { url: info.downloadUrl, isZip: !!info.isZip });
        toast(r.message || "Готово", r.ok ? "ok" : "err");
      };
      el.querySelector("[data-upd-cls]").onclick = () => el.remove();
      stack.appendChild(el);
    } catch {}
  }

  async function refreshFavoriteThumbnails() {
    let changed = false;
    for (const fav of (state.config?.favorites || [])) {
      if (fav.thumbnailUrl) continue;
      try {
        const d = await invoke("servers.lookupGame", { placeId: fav.placeId });
        if (d.thumbnailUrl) { fav.thumbnailUrl = d.thumbnailUrl; fav.name = d.name || fav.name; fav.creator = d.creator || fav.creator; changed = true; }
      } catch {}
    }
    if (changed) { saveConfig(); if (state.tab === "home") renderView(); }
  }

  window.addEventListener("DOMContentLoaded", boot);

  return {
    state, invoke, esc, parsePlaceInput, fmtBytes, fmtDur, toast, openModal, closeModal,
    applyAppearance, saveConfig, ensureFontFace, sparkSvg, fixBrokenImages, syncSegIndicators, positionNavIndicator,
    getOverlayPreview: () => overlayPreviewOn,
    setOverlayPreview: (v) => { overlayPreviewOn = !!v; },
    switchTab, renderNav, renderView, scheduleRender, updateTitlebar,
    refreshPlaytime, refreshCharts, refreshPrivateServers, refreshVersions, refreshEcosystem, refreshOptAudit, refreshFonts, refreshAccounts, refreshMods, refreshCache, refreshCompiledFlags, refreshRobloxLogs, refreshHealth, refreshInstallerBlock, refreshSnapshots, openCommandPalette, launchRoblox
  };
})();
