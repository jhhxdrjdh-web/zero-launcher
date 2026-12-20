// Playtime Tracker View (RoPro / Steam style, multi-account & customizable layouts)
window.ViewsPlaytime = (() => {
  const A = () => window.Aether;
  const esc = (s) => A().esc(s);

  let liveTicker = null;
  let liveBaseSec = 0;
  let liveStartedAt = 0;

  function fmtHuman(sec, fmtOverride) {
    const fmt = fmtOverride || A().state?.config?.appearance?.playtimeTimeFormat || "hm";
    sec = Math.max(0, Math.floor(sec || 0));
    if (fmt === "clock") {
      const h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
      const p = n => String(n).padStart(2, "0");
      return `${p(h)}:${p(m)}:${p(s)}`;
    }
    if (fmt === "hours") {
      if (sec < 60) return sec + " сек";
      if (sec < 3600) return Math.round(sec / 60) + " мин";
      return (sec / 3600).toFixed(1) + " ч";
    }
    if (sec < 60) return sec + " сек";
    const h = Math.floor(sec / 3600);
    const m = Math.floor((sec % 3600) / 60);
    if (h === 0) return m + " мин";
    return m > 0 ? `${h} ч ${m} мин` : `${h} ч`;
  }

  function fmtClock(sec) {
    sec = Math.max(0, Math.floor(sec || 0));
    const h = Math.floor(sec / 3600), m = Math.floor((sec % 3600) / 60), s = sec % 60;
    const p = n => String(n).padStart(2, "0");
    return h > 0 ? `${p(h)}:${p(m)}:${p(s)}` : `${p(m)}:${p(s)}`;
  }

  function stopTimer() {
    if (liveTicker) { clearInterval(liveTicker); liveTicker = null; }
  }

  function startTimer(baseSec) {
    stopTimer();
    liveBaseSec = baseSec || 0;
    liveStartedAt = Date.now();
    liveTicker = setInterval(() => {
      const el = document.getElementById("pt-live-timer");
      if (!el) { stopTimer(); return; }
      const cur = liveBaseSec + Math.floor((Date.now() - liveStartedAt) / 1000);
      el.textContent = fmtClock(cur);
    }, 1000);
  }

  function periodSec(g, period) {
    if (period === "today") return g.todaySeconds || 0;
    if (period === "week") return g.weekSeconds || 0;
    if (period === "month") return g.monthSeconds || 0;
    return g.totalSeconds || 0;
  }

  function build14DayChart(dailyMap) {
    const days = [];
    const now = new Date();
    for (let i = 13; i >= 0; i--) {
      const d = new Date(now.getFullYear(), now.getMonth(), now.getDate() - i);
      const y = d.getFullYear();
      const m = String(d.getMonth() + 1).padStart(2, "0");
      const day = String(d.getDate()).padStart(2, "0");
      const key = `${y}-${m}-${day}`;
      const sec = (dailyMap && dailyMap[key]) || 0;
      days.push({ key, label: `${day}.${m}`, sec });
    }
    const maxS = Math.max(60, ...days.map(x => x.sec));
    return `
      <div class="pt-chart">
        ${days.map(d => {
          const pct = d.sec > 0 ? Math.max(8, Math.round((d.sec / maxS) * 100)) : 3;
          return `
            <div class="pt-bar-col" data-tip="${esc(d.label)} · ${esc(fmtHuman(d.sec, "hm"))}">
              <div class="pt-bar-track"><div class="pt-bar-fill ${d.sec > 0 ? "has" : ""}" style="height:${pct}%"></div></div>
              <span class="pt-bar-lbl">${d.label.slice(0, 2)}</span>
            </div>`;
        }).join("")}
      </div>`;
  }

  function openGameDetails(g, recentSessions, accFilter) {
    const sessions = (recentSessions || []).filter(s => s.placeId === g.placeId).slice(0, 12);
    const bannerStyle = g.bannerUrl
      ? `background-image:url('${esc(g.bannerUrl)}')`
      : `background:radial-gradient(circle at 20% 20%, rgba(var(--accent-rgb), 0.35), transparent 65%), var(--bg-elev)`;
    const accRows = (g.accountsBreakdown || []).length ? `
      <div style="margin-top:12px">
        <div class="label" style="margin-bottom:6px">Время по аккаунтам</div>
        <div class="flex-row" style="gap:7px;flex-wrap:wrap">
          ${g.accountsBreakdown.map(a => `
            <div class="pt-acc-mini">
              ${a.avatarUrl ? `<img src="${esc(a.avatarUrl)}"/>` : `<span class="pt-acc-mini-ph">${esc((a.displayName || "A")[0])}</span>`}
              <span>${esc(a.displayName)}</span>
              <span class="mono" style="color:var(--text)">${fmtHuman(a.seconds)}</span>
            </div>`).join("")}
        </div>
      </div>` : "";

    A().openModal(`
      <div class="pt-modal-wrap">
        <div class="pt-modal-hero">
          <div class="pt-modal-banner" style="${bannerStyle}"></div>
          <div class="pt-modal-hero-inner">
            ${g.iconUrl ? `<img class="pt-modal-ico" src="${esc(g.iconUrl)}"/>` : `<div class="pt-modal-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
            <div style="flex:1;min-width:0">
              <div class="pt-modal-title">${esc(g.name)}</div>
              <div class="pt-modal-sub">${g.creator ? esc(g.creator) + " · " : ""}PlaceId ${g.placeId}</div>
            </div>
            <button class="btn btn-primary btn-launch" id="pt-m-play"><svg class="ic-sm"><use href="#i-play"/></svg>Запустить</button>
          </div>
        </div>

        <div class="pt-metrics-grid">
          <div class="pt-metric"><div class="label">Всего</div><div class="pt-m-val">${fmtHuman(g.totalSeconds)}</div></div>
          <div class="pt-metric"><div class="label">Сегодня</div><div class="pt-m-val">${fmtHuman(g.todaySeconds)}</div></div>
          <div class="pt-metric"><div class="label">За 7 дней</div><div class="pt-m-val">${fmtHuman(g.weekSeconds)}</div></div>
          <div class="pt-metric"><div class="label">За 30 дней</div><div class="pt-m-val">${fmtHuman(g.monthSeconds)}</div></div>
          <div class="pt-metric"><div class="label">Сессий</div><div class="pt-m-val">${g.sessionCount}</div></div>
          <div class="pt-metric"><div class="label">Средняя</div><div class="pt-m-val">${fmtHuman(g.avgSessionSec)}</div></div>
          <div class="pt-metric"><div class="label">Макс. сессия</div><div class="pt-m-val">${fmtHuman(g.longestSessionSec)}</div></div>
          <div class="pt-metric"><div class="label">Первый / Последний</div><div class="pt-m-val" style="font-size:11px">${esc((g.firstPlayedAt || "—").slice(0, 10))} / ${esc((g.lastPlayedAt || "—").slice(0, 10))}</div></div>
        </div>

        ${accFilter === "all" ? accRows : ""}

        <div style="margin-top:12px">
          <div class="label" style="margin-bottom:6px">Активность за последние 14 дней</div>
          ${build14DayChart(g.dailySeconds)}
        </div>

        <div style="margin-top:12px">
          <div class="label" style="margin-bottom:6px">Последние сессии (${sessions.length})</div>
          <div class="stack" style="max-height:150px;overflow-y:auto;gap:6px">
            ${sessions.map(s => `
              <div class="flex-between" style="padding:7px 10px;background:var(--bg-elev);border:1px solid var(--border);border-radius:8px;font-size:12px">
                <span class="mono" style="color:var(--text-2)">${esc(s.startedAt)}</span>
                <span style="color:var(--text-3)">${esc(s.accountName || s.serverRegion || "—")}</span>
                <span class="badge">${fmtHuman(s.durationSec)}</span>
              </div>`).join("") || `<div class="card-desc">Записей завершённых сессий пока нет.</div>`}
          </div>
        </div>

        <div class="flex-between" style="margin-top:14px;padding-top:10px;border-top:1px solid var(--border)">
          <button class="btn btn-sm btn-danger" id="pt-m-del"><svg class="ic-sm"><use href="#i-trash"/></svg>Удалить игру из статистики</button>
          <button class="btn btn-sm" id="pt-m-cls">Закрыть</button>
        </div>
      </div>`);

    const box = document.querySelector("#modal-backdrop .modal-box");
    if (box) box.classList.add("pt-modal-box");
    A().fixBrokenImages(document.getElementById("modal-backdrop"));
    document.getElementById("pt-m-cls").onclick = A().closeModal;
    document.getElementById("pt-m-play").onclick = () => { A().closeModal(); A().launchRoblox({ placeId: g.placeId }); };
    document.getElementById("pt-m-del").onclick = async () => {
      const r = await A().invoke("playtime.deleteGame", { placeId: g.placeId, accountKey: accFilter });
      if (r?.ok) {
        A().closeModal();
        A().toast(`«${g.name}» удалена из статистики`, "warn");
        await A().refreshPlaytime();
      }
    };
  }

  function renderListRow(g, sec, pct, opts) {
    const bgHtml = opts.showBanners && g.bannerUrl
      ? `<div class="card-bg-clip"><div class="pt-row-banner" style="background-image:url('${esc(g.bannerUrl)}')"></div></div>` : "";
    const accTag = (g.activeAccounts || []).length ? ` · ${esc(g.activeAccounts.join(", "))}` : "";
    return `
      <div class="card pt-game-card" data-pt-open="${g.placeId}">
        ${bgHtml}
        ${g.iconUrl ? `<img class="pt-ico" src="${esc(g.iconUrl)}"/>` : `<div class="pt-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
        <div class="pt-main">
          <div class="flex-between" style="gap:10px">
            <div style="min-width:0">
              <div class="pt-title">
                ${esc(g.name)}
                ${g.isActive ? `<span class="badge badge-live" style="margin-left:6px;font-size:9.5px">В ИГРЕ</span>` : ""}
              </div>
              <div class="pt-sub">${g.creator ? esc(g.creator) + " · " : ""}Сессий: ${g.sessionCount} · ${esc(g.lastPlayedAt || "—")}${accTag}</div>
            </div>
            <div class="pt-time mono">${fmtHuman(sec)}</div>
          </div>
          ${opts.showProgress ? `<div class="pt-share-bar"><div class="pt-share-fill" style="width:${pct}%"></div></div>` : ""}
        </div>
        <div class="pt-actions">
          <button class="btn btn-sm btn-primary" data-pt-play="${g.placeId}"><svg class="ic-sm"><use href="#i-play"/></svg>Играть</button>
          <button class="btn btn-sm pt-star ${g.isFavorite ? "on" : ""}" data-pt-fav="${g.placeId}" title="${g.isFavorite ? "Убрать из избранного" : "В избранное"}">${g.isFavorite ? "★" : "☆"}</button>
        </div>
      </div>`;
  }

  function renderSteamTile(g, sec, pct, opts, rank) {
    const bStyle = g.bannerUrl
      ? `background-image:url('${esc(g.bannerUrl)}')`
      : `background:radial-gradient(circle at 25% 25%, rgba(var(--accent-rgb), 0.35), transparent 70%), var(--bg-elev)`;
    const rankHtml = rank ? `<span class="pt-rank pt-rank-${rank}">#${rank}</span>` : "";
    return `
      <div class="card pt-tile" data-pt-open="${g.placeId}">
        <div class="pt-tile-banner" style="${bStyle}">
          ${rankHtml}
          ${g.isActive ? `<span class="badge badge-live pt-tile-live">В ИГРЕ</span>` : ""}
          <button class="btn btn-sm pt-star pt-tile-star ${g.isFavorite ? "on" : ""}" data-pt-fav="${g.placeId}">${g.isFavorite ? "★" : "☆"}</button>
        </div>
        <div class="pt-tile-body">
          <div class="flex-row" style="gap:10px;align-items:center;flex-wrap:nowrap">
            ${g.iconUrl ? `<img class="pt-tile-ico" src="${esc(g.iconUrl)}"/>` : `<div class="pt-tile-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
            <div style="flex:1;min-width:0">
              <div class="pt-title">${esc(g.name)}</div>
              <div class="pt-sub">${g.creator ? esc(g.creator) : "Сессий: " + g.sessionCount}</div>
            </div>
          </div>
          <div class="flex-between" style="margin-top:8px">
            <div class="pt-time mono">${fmtHuman(sec)}</div>
            <button class="btn btn-sm btn-primary" data-pt-play="${g.placeId}"><svg class="ic-sm"><use href="#i-play"/></svg>Играть</button>
          </div>
          ${opts.showProgress ? `<div class="pt-share-bar" style="margin-top:7px"><div class="pt-share-fill" style="width:${pct}%"></div></div>` : ""}
        </div>
      </div>`;
  }

  function renderCompactRow(g, sec, pct, opts) {
    return `
      <div class="card pt-compact-row" data-pt-open="${g.placeId}">
        ${g.iconUrl ? `<img class="pt-ico-sm" src="${esc(g.iconUrl)}"/>` : `<div class="pt-ico-sm pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
        <div style="flex:1;min-width:0">
          <div class="pt-title" style="font-size:12.5px">
            ${esc(g.name)}
            ${g.isActive ? `<span class="badge badge-live" style="margin-left:5px;font-size:9px">В ИГРЕ</span>` : ""}
          </div>
        </div>
        ${opts.showProgress ? `<div class="pt-share-bar" style="width:90px;flex-shrink:0"><div class="pt-share-fill" style="width:${pct}%"></div></div>` : ""}
        <span class="mono" style="font-size:11px;color:var(--text-3);min-width:64px;text-align:right">${g.sessionCount} сес.</span>
        <span class="mono" style="font-size:12.5px;font-weight:700;min-width:86px;text-align:right">${fmtHuman(sec)}</span>
        <button class="btn btn-sm btn-primary" data-pt-play="${g.placeId}" style="height:25px;padding:0 8px"><svg class="ic-sm"><use href="#i-play"/></svg></button>
        <button class="btn btn-sm pt-star ${g.isFavorite ? "on" : ""}" data-pt-fav="${g.placeId}" style="height:25px;width:26px">${g.isFavorite ? "★" : "☆"}</button>
      </div>`;
  }

  function playtime(root) {
    const { state } = A();
    const ap = state.config.appearance;
    const data = state.playtimeData;
    const sum = data?.summary || { totalSec: 0, todaySec: 0, weekSec: 0, monthSec: 0, gamesCount: 0 };
    const accounts = data?.accounts || [];
    const accFilter = state.ptAccount || "all";
    const activePid = data?.activePlaceId || 0;
    const activeName = data?.activeGameName || state.session?.gameName || "";
    const activeSec = data?.activeSessionSec || 0;
    const q = (state.ptSearch || "").trim().toLowerCase();
    const period = state.ptPeriod || "all";
    const sort = state.ptSort || "time";

    const layout = ap.playtimeLayout || "list";
    const timeFmt = ap.playtimeTimeFormat || "hm";
    const opts = {
      showProgress: ap.playtimeShowProgress !== false,
      showChart: ap.playtimeShowChart !== false,
      showBanners: ap.playtimeShowBanners !== false
    };

    let games = (data?.games || []).slice();
    if (q) games = games.filter(g => (g.name || "").toLowerCase().includes(q) || (g.creator || "").toLowerCase().includes(q));
    if (period !== "all") games = games.filter(g => periodSec(g, period) > 0 || g.isActive);

    if (sort === "recent") games.sort((a, b) => (b.isActive ? 1 : 0) - (a.isActive ? 1 : 0) || (b.lastPlayedAt || "").localeCompare(a.lastPlayedAt || ""));
    else if (sort === "sessions") games.sort((a, b) => (b.sessionCount || 0) - (a.sessionCount || 0));
    else games.sort((a, b) => periodSec(b, period) - periodSec(a, period));

    const maxSec = games.length ? Math.max(1, ...games.map(g => periodSec(g, period))) : 1;

    let gamesHtml = "";
    if (!games.length) {
      gamesHtml = `
        <div class="card" style="text-align:center;padding:34px 20px">
          <div style="font-size:14px;font-weight:600;margin-bottom:5px">${q || period !== "all" ? "По выбранному фильтру игр нет" : "Статистика пока пуста"}</div>
          <div class="card-desc">Зайдите в любой плейс Roblox (обычно или через Мультиаккаунт) — игра сразу появится здесь с иконкой, баннером и точным временем.</div>
        </div>`;
    } else if (layout === "cards") {
      gamesHtml = `<div class="grid-3">${games.map(g => {
        const s = periodSec(g, period);
        return renderSteamTile(g, s, Math.max(3, Math.round((s / maxSec) * 100)), opts, 0);
      }).join("")}</div>`;
    } else if (layout === "showcase") {
      const top3 = games.slice(0, 3);
      const rest = games.slice(3);
      gamesHtml = `
        <div class="grid-3">${top3.map((g, i) => {
          const s = periodSec(g, period);
          return renderSteamTile(g, s, Math.max(3, Math.round((s / maxSec) * 100)), opts, i + 1);
        }).join("")}</div>
        ${rest.length ? `<div class="stack" style="gap:7px">${rest.map(g => {
          const s = periodSec(g, period);
          return renderCompactRow(g, s, Math.max(3, Math.round((s / maxSec) * 100)), opts);
        }).join("")}</div>` : ""}`;
    } else if (layout === "compact") {
      gamesHtml = `<div class="stack" style="gap:6px">${games.map(g => {
        const s = periodSec(g, period);
        return renderCompactRow(g, s, Math.max(3, Math.round((s / maxSec) * 100)), opts);
      }).join("")}</div>`;
    } else {
      gamesHtml = `<div class="stack" style="gap:10px">${games.map(g => {
        const s = periodSec(g, period);
        return renderListRow(g, s, Math.max(3, Math.round((s / maxSec) * 100)), opts);
      }).join("")}</div>`;
    }

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-clock"/></svg>Время в играх</div>
          <div class="page-sub">Точный трекинг реальных игр по всем окнам и аккаунтам Roblox</div>
        </div>
        <div class="page-actions">
          ${activePid > 0 ? `
            <div class="badge badge-live" style="padding:5px 11px;font-size:11.5px;gap:7px">
              <span class="sdot" style="width:7px;height:7px;border-radius:50%;background:var(--ok)"></span>
              <span>В ИГРЕ${activeName ? ": " + esc(activeName) : ""}</span>
              <span class="mono" id="pt-live-timer">${fmtClock(activeSec)}</span>
            </div>` : ""}
          <button class="btn btn-sm ${state.ptCustomizeOpen ? "btn-primary" : ""}" id="pt-cust-toggle"><svg class="ic-sm"><use href="#i-palette"/></svg>Вид</button>
          <button class="btn btn-sm" id="pt-refresh-meta" title="Догрузить иконки и баннеры"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить</button>
        </div>
      </div>

      ${accounts.length ? `
      <div class="pt-acc-bar">
        <button class="pt-acc-chip ${accFilter === "all" ? "active" : ""}" data-pt-acc="all">
          <span>Все аккаунты</span>
          <span class="mono pt-acc-t">${fmtHuman(accounts.reduce((a, x) => a + (x.totalSec || 0), 0) || sum.totalSec)}</span>
        </button>
        ${accounts.map(a => `
          <button class="pt-acc-chip ${accFilter === a.accountKey ? "active" : ""}" data-pt-acc="${esc(a.accountKey)}" title="@${esc(a.username || a.displayName)} · игр: ${a.gamesCount}">
            <span class="pt-acc-av-wrap">
              ${a.avatarUrl ? `<img class="pt-acc-av" src="${esc(a.avatarUrl)}"/>` : `<span class="pt-acc-av pt-ico-ph" style="font-size:10px">${esc((a.displayName || "A")[0])}</span>`}
              ${a.isPlaying ? `<span class="pt-acc-dot"></span>` : ""}
            </span>
            <span>${esc(a.displayName || a.username)}</span>
            <span class="mono pt-acc-t">${fmtHuman(a.totalSec)}</span>
          </button>`).join("")}
      </div>` : ""}

      ${state.ptCustomizeOpen ? `
      <div class="card" style="padding:14px 16px">
        <div class="card-head" style="margin-bottom:10px">
          <div class="card-title"><svg class="ic"><use href="#i-palette"/></svg>Кастомизация вкладки «Время в играх»</div>
        </div>
        <div class="grid-2" style="gap:12px">
          <div class="stack" style="gap:8px">
            <div class="label">Стиль карточек</div>
            <div class="seg-bar">
              ${[["list","Список"],["cards","Плитки Steam"],["showcase","Витрина Топ-3"],["compact","Компакт"]].map(([v, l]) =>
                `<button class="seg-btn ${layout === v ? "active" : ""}" data-pt-lay="${v}">${l}</button>`).join("")}
            </div>
            <div class="label" style="margin-top:4px">Формат времени</div>
            <div class="seg-bar">
              ${[["hm","12 ч 45 мин"],["hours","12.8 ч"],["clock","12:45:00"]].map(([v, l]) =>
                `<button class="seg-btn ${timeFmt === v ? "active" : ""}" data-pt-fmt="${v}">${l}</button>`).join("")}
            </div>
          </div>
          <div class="stack" style="gap:2px">
            <div class="set-row" style="padding:6px 0"><div><div class="set-name">Полоса доли времени</div></div><label class="switch sm"><input type="checkbox" id="pt-opt-prog" ${opts.showProgress ? "checked" : ""}><span></span></label></div>
            <div class="set-row" style="padding:6px 0"><div><div class="set-name">Фоновые баннеры в списке</div></div><label class="switch sm"><input type="checkbox" id="pt-opt-ban" ${opts.showBanners ? "checked" : ""}><span></span></label></div>
            <div class="set-row" style="padding:6px 0"><div><div class="set-name">График активности за 14 дней</div></div><label class="switch sm"><input type="checkbox" id="pt-opt-chart" ${opts.showChart ? "checked" : ""}><span></span></label></div>
          </div>
        </div>
      </div>` : ""}

      <div class="grid-4">
        <div class="card kpi-card"><div class="label">Всего в играх</div><div class="kpi-val">${fmtHuman(sum.totalSec)}</div></div>
        <div class="card kpi-card"><div class="label">Сегодня</div><div class="kpi-val">${fmtHuman(sum.todaySec)}</div></div>
        <div class="card kpi-card"><div class="label">За 7 дней</div><div class="kpi-val">${fmtHuman(sum.weekSec)}</div></div>
        <div class="card kpi-card"><div class="label">Игр в библиотеке</div><div class="kpi-val">${sum.gamesCount}</div></div>
      </div>

      ${opts.showChart && Object.keys(data?.dailyTotal || {}).length ? `
      <div class="card" style="padding:14px 16px">
        <div class="flex-between" style="margin-bottom:8px">
          <div class="label">Активность за последние 14 дней${accFilter !== "all" ? " (выбранный аккаунт)" : ""}</div>
          <span class="mono" style="font-size:11px;color:var(--text-3)">Наведите на столбец</span>
        </div>
        ${build14DayChart(data.dailyTotal)}
      </div>` : ""}

      <div class="card" style="padding:13px 16px">
        <div class="flex-between" style="flex-wrap:wrap;gap:10px">
          <input class="input" id="pt-search" style="flex:1;min-width:190px;max-width:300px" placeholder="Поиск по названию игры..." value="${esc(state.ptSearch || "")}" />
          <div class="seg-bar">
            ${[["all","Всё время"],["today","Сегодня"],["week","7 дней"],["month","30 дней"]].map(([v, l]) =>
              `<button class="seg-btn ${period === v ? "active" : ""}" data-pt-per="${v}">${l}</button>`).join("")}
          </div>
          <select class="select" id="pt-sort" style="min-width:155px">
            <option value="time" ${sort === "time" ? "selected" : ""}>По времени</option>
            <option value="recent" ${sort === "recent" ? "selected" : ""}>Недавние</option>
            <option value="sessions" ${sort === "sessions" ? "selected" : ""}>По запускам</option>
          </select>
        </div>
      </div>

      <div id="pt-games-list">${gamesHtml}</div>`;

    if (activePid > 0) startTimer(activeSec); else stopTimer();

    root.querySelector("#pt-cust-toggle").onclick = () => { state.ptCustomizeOpen = !state.ptCustomizeOpen; A().renderView(); };
    root.querySelectorAll("[data-pt-acc]").forEach(b => b.onclick = async () => {
      state.ptAccount = b.dataset.ptAcc;
      await A().refreshPlaytime();
    });
    if (state.ptCustomizeOpen) {
      root.querySelectorAll("[data-pt-lay]").forEach(b => b.onclick = () => { ap.playtimeLayout = b.dataset.ptLay; A().saveConfig(); A().renderView(); });
      root.querySelectorAll("[data-pt-fmt]").forEach(b => b.onclick = () => { ap.playtimeTimeFormat = b.dataset.ptFmt; A().saveConfig(); A().renderView(); });
      root.querySelector("#pt-opt-prog").onchange = (e) => { ap.playtimeShowProgress = e.target.checked; A().saveConfig(); A().renderView(); };
      root.querySelector("#pt-opt-ban").onchange = (e) => { ap.playtimeShowBanners = e.target.checked; A().saveConfig(); A().renderView(); };
      root.querySelector("#pt-opt-chart").onchange = (e) => { ap.playtimeShowChart = e.target.checked; A().saveConfig(); A().renderView(); };
    }

    root.querySelector("#pt-search").oninput = (e) => { state.ptSearch = e.target.value; A().renderView(); };
    root.querySelectorAll("[data-pt-per]").forEach(b => b.onclick = () => { state.ptPeriod = b.dataset.ptPer; A().renderView(); });
    root.querySelector("#pt-sort").onchange = (e) => { state.ptSort = e.target.value; A().renderView(); };
    root.querySelector("#pt-refresh-meta").onclick = async () => {
      A().toast("Обновляем статистику и обложки игр...", "info");
      await A().invoke("playtime.refreshMeta");
      await A().refreshPlaytime();
      A().toast("Данные обновлены", "ok");
    };

    const byId = new Map((data?.games || []).map(g => [g.placeId, g]));
    root.querySelectorAll("[data-pt-open]").forEach(card => {
      card.onclick = () => {
        const g = byId.get(parseInt(card.dataset.ptOpen, 10));
        if (g) openGameDetails(g, data?.recentSessions || [], accFilter);
      };
    });
    root.querySelectorAll("[data-pt-play]").forEach(btn => {
      btn.onclick = (e) => { e.stopPropagation(); A().launchRoblox({ placeId: parseInt(btn.dataset.ptPlay, 10) }); };
    });
    root.querySelectorAll("[data-pt-fav]").forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        const pid = parseInt(btn.dataset.ptFav, 10);
        const g = byId.get(pid);
        const favs = state.config.favorites || (state.config.favorites = []);
        const idx = favs.findIndex(f => f.placeId === pid);
        if (idx >= 0) {
          favs.splice(idx, 1);
          if (g) g.isFavorite = false;
          A().toast("Убрано из избранного", "info");
        } else if (g) {
          favs.unshift({ placeId: g.placeId, name: g.name, creator: g.creator || "", thumbnailUrl: g.iconUrl || "" });
          g.isFavorite = true;
          A().toast(`«${g.name}» добавлена в избранное`, "ok");
        }
        A().saveConfig(true);
        A().renderView();
      };
    });
  }

  return { playtime, stopTimer, fmtHuman };
})();
