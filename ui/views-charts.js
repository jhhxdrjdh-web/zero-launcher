// Top Games & Live Rolimon's Player History Charts
window.ViewsCharts = (() => {
  const A = () => window.Aether;
  const esc = (s) => A().esc(s);
  let searchTimer = null;

  function fmtNum(n) {
    n = Number(n || 0);
    return Math.round(n).toLocaleString("ru-RU");
  }

  function fmtShort(n) {
    n = Number(n || 0);
    if (n >= 1e9) return (n / 1e9).toFixed(2) + "B";
    if (n >= 1e6) return (n / 1e6).toFixed(1) + "M";
    if (n >= 1e3) return (n / 1e3).toFixed(1) + "K";
    return String(Math.round(n));
  }

  function fmtTs(ts, withYear = false) {
    if (!ts) return "—";
    const d = new Date(ts * 1000);
    const dd = String(d.getDate()).padStart(2, "0");
    const mm = String(d.getMonth() + 1).padStart(2, "0");
    const hh = String(d.getHours()).padStart(2, "0");
    const mi = String(d.getMinutes()).padStart(2, "0");
    return withYear ? `${dd}.${mm}.${d.getFullYear()} ${hh}:${mi}` : `${dd}.${mm} ${hh}:${mi}`;
  }

  function fmtAxisTick(ts, period) {
    const d = new Date(ts * 1000);
    const dd = String(d.getDate()).padStart(2, "0");
    const mm = String(d.getMonth() + 1).padStart(2, "0");
    const hh = String(d.getHours()).padStart(2, "0");
    const mi = String(d.getMinutes()).padStart(2, "0");
    if (period === "h24") return `${hh}:${mi}`;
    if (period === "all") return `${mm}.${String(d.getFullYear()).slice(2)}`;
    return `${dd}.${mm}`;
  }

  function buildInteractiveSvg(points, period) {
    const W = 760, H = 240, padL = 56, padR = 16, padT = 16, padB = 28;
    const plotW = W - padL - padR, plotH = H - padT - padB;
    const minT = points[0].t, maxT = points[points.length - 1].t;
    const spanT = Math.max(1, maxT - minT);
    let maxP = 0, minP = Infinity;
    for (const pt of points) { if (pt.p > maxP) maxP = pt.p; if (pt.p < minP) minP = pt.p; }
    if (maxP <= 0) maxP = 10;
    const floorP = Math.max(0, Math.floor(minP * 0.9));
    const ceilP = Math.ceil(maxP * 1.06);
    const spanP = Math.max(1, ceilP - floorP);

    const coords = points.map(pt => ({
      x: padL + ((pt.t - minT) / spanT) * plotW,
      y: padT + plotH - ((pt.p - floorP) / spanP) * plotH,
      t: pt.t,
      p: pt.p
    }));

    const lineD = coords.map((c, i) => `${i === 0 ? "M" : "L"}${c.x.toFixed(1)},${c.y.toFixed(1)}`).join(" ");
    const areaD = `${lineD} L${coords[coords.length - 1].x.toFixed(1)},${(padT + plotH).toFixed(1)} L${coords[0].x.toFixed(1)},${(padT + plotH).toFixed(1)} Z`;

    const yTicks = [0, 0.25, 0.5, 0.75, 1].map(f => {
      const val = floorP + spanP * f;
      const y = padT + plotH - plotH * f;
      return `<line x1="${padL}" y1="${y.toFixed(1)}" x2="${W - padR}" y2="${y.toFixed(1)}" class="ch-grid-line"/>
        <text x="${padL - 8}" y="${(y + 3.5).toFixed(1)}" text-anchor="end" class="ch-axis-lbl">${fmtShort(val)}</text>`;
    }).join("");

    const xTicks = [0, 0.25, 0.5, 0.75, 1].map(f => {
      const ts = Math.round(minT + spanT * f);
      const x = padL + plotW * f;
      return `<text x="${x.toFixed(1)}" y="${H - 6}" text-anchor="middle" class="ch-axis-lbl">${fmtAxisTick(ts, period)}</text>`;
    }).join("");

    return {
      coords, padL, padR, padT, plotW, plotH, W, H,
      html: `
        <div class="ch-svg-wrap" id="ch-svg-wrap">
          <svg viewBox="0 0 ${W} ${H}" class="ch-svg" id="ch-svg" preserveAspectRatio="none">
            <defs>
              <linearGradient id="chAreaGrad" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stop-color="var(--accent)" stop-opacity="0.34"/>
                <stop offset="100%" stop-color="var(--accent)" stop-opacity="0.01"/>
              </linearGradient>
            </defs>
            ${yTicks}
            ${xTicks}
            <path d="${areaD}" fill="url(#chAreaGrad)"/>
            <path d="${lineD}" fill="none" stroke="var(--accent)" stroke-width="2.2" stroke-linejoin="round" stroke-linecap="round"/>
            <line id="ch-cross" x1="0" y1="${padT}" x2="0" y2="${padT + plotH}" class="ch-cross" style="display:none"/>
            <circle id="ch-dot" cx="0" cy="0" r="4.5" class="ch-dot" style="display:none"/>
          </svg>
          <div class="ch-tooltip" id="ch-tooltip" style="display:none"></div>
        </div>`
    };
  }

  function renderDetail(root) {
    const { state } = A();
    const d = state.chartsDetail;
    const loading = state.chartsDetailLoading;
    const per = state.chartsPeriod || "d7";
    const favs = state.config?.favorites || [];

    if (loading || !d) {
      root.innerHTML = `
        <div class="page-head">
          <button class="btn btn-sm" id="ch-back">← Назад к рейтингу</button>
          <div class="page-title">Загрузка аналитики игры...</div>
        </div>
        <div class="card" style="padding:36px;text-align:center;color:var(--text-2)">Получаем актуальный онлайн из Roblox API и историю с Rolimon's...</div>`;
      root.querySelector("#ch-back").onclick = () => { state.chartsDetail = null; state.chartsDetailLoading = false; A().renderView(); };
      return;
    }

    const isFav = favs.some(f => f.placeId === d.placeId);
    const pData = d.historyAvailable && d.periods ? (d.periods[per] || d.periods.d7) : null;
    const delta = pData ? pData.deltaPct : 0;
    const deltaHtml = pData
      ? `<span class="badge ${delta > 0 ? "badge-live" : delta < 0 ? "badge-err" : ""}" style="margin-left:6px">${delta > 0 ? "+" : ""}${delta}%</span>`
      : "";
    const bannerStyle = d.bannerUrl
      ? `background-image:url('${esc(d.bannerUrl)}')`
      : `background:radial-gradient(circle at 20% 25%, rgba(var(--accent-rgb), 0.35), transparent 65%), var(--bg-elev)`;

    let chartObj = null;
    if (pData && pData.points && pData.points.length >= 2)
      chartObj = buildInteractiveSvg(pData.points, per);

    root.innerHTML = `
      <div class="page-head">
        <div class="flex-row" style="gap:10px">
          <button class="btn btn-sm" id="ch-back">← Назад к рейтингу</button>
          <span class="mono" style="font-size:11.5px;color:var(--text-3)">PlaceId ${d.placeId}</span>
        </div>
        <div class="page-actions">
          <button class="btn btn-sm" id="ch-open-roli">Rolimon's ↗</button>
          <button class="btn btn-sm ${isFav ? "pt-star on" : ""}" id="ch-det-fav">${isFav ? "★ В избранном" : "☆ В избранное"}</button>
          <button class="btn btn-sm" id="ch-det-hop"><svg class="ic-sm"><use href="#i-globe"/></svg>Найти пустой сервер</button>
          <button class="btn btn-sm btn-primary btn-launch" id="ch-det-play"><svg class="ic-sm"><use href="#i-play"/></svg>Запустить игру</button>
        </div>
      </div>

      <div class="card ch-det-hero">
        <div class="card-bg-clip"><div class="ch-det-banner" style="${bannerStyle}"></div></div>
        <div class="ch-det-hero-inner">
          ${d.iconUrl ? `<img class="ch-det-ico" src="${esc(d.iconUrl)}"/>` : `<div class="ch-det-ico pt-ico-ph">${esc((d.name || "G")[0])}</div>`}
          <div style="flex:1;min-width:0">
            <div class="ch-det-title">${esc(d.name)}</div>
            <div class="ch-det-sub">
              ${d.creator ? `Автор: <strong>${esc(d.creator)}</strong>` : ""}
              ${d.genre ? ` · ${esc(d.genre)}` : ""}
              ${d.maxPlayers > 0 ? ` · До ${d.maxPlayers} игроков на сервере` : ""}
            </div>
          </div>
          <div class="ch-live-pill">
            <span class="ch-pulse-dot"></span>
            <span class="mono" style="font-size:16px;font-weight:700">${fmtNum(d.playing)}</span>
          </div>
        </div>
      </div>

      <div class="grid-4">
        <div class="card kpi-card">
          <div class="label">Сейчас онлайн</div>
          <div class="kpi-val" style="color:var(--ok)">${fmtNum(d.playing)}</div>
          <div class="set-sub">Live из Roblox API</div>
        </div>
        <div class="card kpi-card">
          <div class="label">Пик за период</div>
          <div class="kpi-val">${pData ? fmtNum(pData.peak) : "—"}</div>
          <div class="set-sub">${pData && pData.peakTs ? fmtTs(pData.peakTs, per === "all") : "Нет данных"}</div>
        </div>
        <div class="card kpi-card">
          <div class="label">Средний онлайн</div>
          <div class="kpi-val" style="display:flex;align-items:center">${pData ? fmtNum(pData.average) : "—"}${deltaHtml}</div>
          <div class="set-sub">${pData ? `Мин: ${fmtNum(pData.min)}` : "Нет данных"}</div>
        </div>
        <div class="card kpi-card">
          <div class="label">Рейтинг и визиты</div>
          <div class="kpi-val">${d.likePct >= 0 ? d.likePct + "%" : "—"} <span style="font-size:13px;color:var(--text-2);font-weight:600">· ${fmtShort(d.visits)}</span></div>
          <div class="set-sub">В избранном: ${fmtShort(d.favoritedCount)}</div>
        </div>
      </div>

      <div class="card">
        <div class="card-head" style="margin-bottom:12px">
          <div>
            <div class="card-title"><svg class="ic"><use href="#i-trophy"/></svg>История онлайна</div>
            <div class="set-sub">${d.historyAvailable ? `Реальные данные Rolimon's (${fmtNum(d.totalPoints)} точек) · Наведите курсор на график` : "Источник истории: Rolimon's"}</div>
          </div>
          <div class="seg-bar">
            ${[["h24","24 часа"],["d7","7 дней"],["d30","30 дней"],["all","Всё время"]].map(([k, l]) =>
              `<button class="seg-btn ${per === k ? "active" : ""}" data-ch-per="${k}">${l}</button>`).join("")}
          </div>
        </div>
        ${chartObj ? chartObj.html : `
          <div style="padding:32px 16px;text-align:center;background:var(--bg-elev);border:1px solid var(--border);border-radius:12px">
            <div style="font-size:13.5px;font-weight:600;margin-bottom:6px">История онлайна для этой игры не найдена на Rolimon's</div>
            <div class="card-desc" style="margin-bottom:12px">Показан актуальный онлайн прямо сейчас из Roblox API.</div>
            <button class="btn btn-sm" id="ch-open-roli-2">Открыть страницу игры на Rolimon's ↗</button>
          </div>`}
      </div>`;

    root.querySelector("#ch-back").onclick = () => { state.chartsDetail = null; A().renderView(); };
    root.querySelector("#ch-det-play").onclick = () => A().launchRoblox({ placeId: d.placeId });
    root.querySelector("#ch-open-roli").onclick = () => A().invoke("system.openPath", { path: d.rolimonsUrl });
    const r2 = root.querySelector("#ch-open-roli-2");
    if (r2) r2.onclick = () => A().invoke("system.openPath", { path: d.rolimonsUrl });

    root.querySelector("#ch-det-hop").onclick = async () => {
      A().toast("Ищем свободный сервер с низким пингом...", "info");
      const r = await A().invoke("servers.hop", { placeId: d.placeId });
      A().toast(r.message || (r.ok ? "Запуск..." : "Не найдено"), r.ok ? "ok" : "warn");
    };

    root.querySelector("#ch-det-fav").onclick = () => {
      const arr = state.config.favorites || (state.config.favorites = []);
      const idx = arr.findIndex(f => f.placeId === d.placeId);
      if (idx >= 0) { arr.splice(idx, 1); A().toast("Убрано из избранного", "info"); }
      else { arr.unshift({ placeId: d.placeId, name: d.name, creator: d.creator || "", thumbnailUrl: d.iconUrl || "" }); A().toast(`«${d.name}» в избранном`, "ok"); }
      A().saveConfig(true);
      A().renderView();
    };

    root.querySelectorAll("[data-ch-per]").forEach(b => b.onclick = () => {
      state.chartsPeriod = b.dataset.chPer;
      A().renderView();
    });

    if (chartObj) {
      const wrap = root.querySelector("#ch-svg-wrap");
      const svg = root.querySelector("#ch-svg");
      const cross = root.querySelector("#ch-cross");
      const dot = root.querySelector("#ch-dot");
      const tip = root.querySelector("#ch-tooltip");
      const { coords, padL, plotW, W, H } = chartObj;

      wrap.addEventListener("pointermove", (e) => {
        const rect = svg.getBoundingClientRect();
        const relX = ((e.clientX - rect.left) / rect.width) * W;
        const clampedX = Math.max(padL, Math.min(padL + plotW, relX));
        let best = coords[0], bestDist = Infinity;
        for (const c of coords) {
          const dist = Math.abs(c.x - clampedX);
          if (dist < bestDist) { bestDist = dist; best = c; }
        }
        cross.setAttribute("x1", best.x.toFixed(1));
        cross.setAttribute("x2", best.x.toFixed(1));
        cross.style.display = "";
        dot.setAttribute("cx", best.x.toFixed(1));
        dot.setAttribute("cy", best.y.toFixed(1));
        dot.style.display = "";

        const pxX = (best.x / W) * rect.width;
        const pxY = (best.y / H) * rect.height;
        tip.innerHTML = `<div class="mono" style="font-weight:700;font-size:12.5px;color:var(--text)">${fmtNum(best.p)} игроков</div><div class="mono" style="font-size:10.5px;color:var(--text-2)">${fmtTs(best.t, true)}</div>`;
        tip.style.display = "block";
        const tipW = tip.offsetWidth || 130;
        const left = Math.max(6, Math.min(rect.width - tipW - 6, pxX - tipW / 2));
        const top = Math.max(4, pxY - 54);
        tip.style.left = left + "px";
        tip.style.top = top + "px";
      });
      wrap.addEventListener("pointerleave", () => {
        cross.style.display = "none";
        dot.style.display = "none";
        tip.style.display = "none";
      });
    }
  }

  async function openGame(placeId) {
    const { state } = A();
    state.chartsDetail = null;
    state.chartsDetailLoading = true;
    A().renderView();
    try {
      const d = await A().invoke("charts.gameDetails", { placeId });
      state.chartsDetail = d?.ok ? d : null;
    } catch (e) {
      A().toast("Не удалось загрузить статистику: " + e.message, "err");
      state.chartsDetail = null;
    } finally {
      state.chartsDetailLoading = false;
      if (state.tab === "charts") A().renderView();
    }
  }

  function charts(root) {
    const { state } = A();
    if (state.chartsDetail || state.chartsDetailLoading) {
      renderDetail(root);
      return;
    }

    const cat = state.chartsCat || "top-playing-now";
    const q = state.chartsQuery || "";
    const data = state.chartsData;
    const games = data?.games || [];
    const favSet = new Set((state.config?.favorites || []).map(f => f.placeId));

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-trophy"/></svg>Топ игр Roblox</div>
          <div class="page-sub">Живой рейтинг популярных игр и реальные графики онлайна Rolimon's</div>
        </div>
        <div class="page-actions">
          ${data ? `
            <div class="badge badge-live" style="padding:5px 10px;gap:6px">
              <span class="ch-pulse-dot"></span>
              <span class="mono">${fmtShort(data.totalOnline)} онлайн</span>
              <span style="color:var(--text-3)">· ${esc(data.updatedAt || "")}</span>
            </div>` : ""}
          <button class="btn btn-sm" id="ch-refresh"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить</button>
        </div>
      </div>

      <div class="card" style="padding:12px 14px">
        <div class="flex-between" style="flex-wrap:wrap;gap:8px;align-items:center">
          <div class="seg-bar" style="flex-wrap:wrap;max-width:100%">
            ${[
              ["top-playing-now","Топ"],
              ["top-trending","Тренды"],
              ["up-and-coming","Растущие"],
              ["peak","Пик онлайна"],
              ["visits","Визиты"],
              ["rolimons","Rolimon's"]
            ].map(([id, lbl]) => `<button class="seg-btn ${cat === id ? "active" : ""}" data-ch-cat="${id}">${lbl}</button>`).join("")}
          </div>
          <input class="input" id="ch-search" style="flex:1;min-width:170px;max-width:250px" placeholder="Поиск или PlaceId..." value="${esc(q)}" />
        </div>
      </div>

      ${cat === "peak" ? `
      <div class="card" style="padding:12px 16px;display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap">
        <div>
          <div style="font-weight:700;font-size:13px">Пики онлайна по реальным замерам Rolimon's</div>
          <div class="set-sub">Цифры в списке и на графике полностью совпадают с живыми точками Rolimon's (без подставленных значений). Короткие всплески событий могут проходить между интервалами замера.</div>
        </div>
        <span class="badge badge-live">100% реальные данные</span>
      </div>` : ""}

      <div class="stack" style="gap:9px">
        ${state.chartsLoading && !games.length ? `
          <div class="card" style="padding:36px;text-align:center;color:var(--text-2)">${cat === "peak" ? "Собираем реальные пики онлайна с Rolimon's..." : cat === "visits" ? "Сортируем игры по общим визитам за всё время..." : "Загружаем актуальный рейтинг игр Roblox..."}</div>
        ` : games.map(g => {
          const isFav = favSet.has(g.placeId);
          const rkCls = g.rank <= 3 ? `ch-rk-${g.rank}` : "";
          const metricHtml = cat === "peak"
            ? `<div class="ch-online" style="flex-direction:column;align-items:flex-end;gap:1px;padding:6px 10px;min-width:106px;flex-shrink:0">
                 <span class="mono ch-online-val" style="color:var(--accent);font-size:13px">${fmtShort(g.peakPlayers || g.playing)}</span>
                 <span class="mono" style="font-size:9.5px;color:var(--text-3);white-space:nowrap">пик · ${fmtShort(g.playing)} онлайн</span>
               </div>`
            : cat === "visits"
            ? `<div class="ch-online" style="flex-direction:column;align-items:flex-end;gap:1px;padding:6px 10px;min-width:106px;flex-shrink:0">
                 <span class="mono ch-online-val" style="font-size:13px">${fmtShort(g.visits)}</span>
                 <span class="mono" style="font-size:9.5px;color:var(--text-3);white-space:nowrap">визитов · ${fmtShort(g.playing)}</span>
               </div>`
            : `<div class="ch-online">
                 <span class="ch-pulse-dot"></span>
                 <span class="mono ch-online-val">${fmtNum(g.playing)}</span>
               </div>`;
          return `
            <div class="card ch-row" data-ch-open="${g.placeId}">
              <div class="ch-rank ${rkCls}">#${g.rank}</div>
              ${g.iconUrl ? `<img class="ch-ico" src="${esc(g.iconUrl)}"/>` : `<div class="ch-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
              <div class="ch-info">
                <div class="ch-name">${esc(g.name)}</div>
                <div class="ch-meta">
                  ${g.creator ? esc(g.creator) : `ID ${g.placeId}`}
                  ${g.genre ? ` · ${esc(g.genre)}` : ""}
                  ${g.likePct >= 0 ? ` · <span style="color:var(--ok)">${g.likePct}% 👍</span>` : ""}
                  ${g.visits > 0 && cat !== "visits" ? ` · ${fmtShort(g.visits)} визитов` : ""}
                </div>
              </div>
              ${metricHtml}
              <div class="ch-btns">
                <button class="btn btn-sm" data-ch-graph="${g.placeId}" title="График онлайна">График</button>
                <button class="btn btn-sm" data-ch-srv="${g.placeId}" title="Открыть серверы игры">Серверы</button>
                <button class="btn btn-sm pt-star ${isFav ? "on" : ""}" data-ch-fav="${g.placeId}" title="${isFav ? "Убрать из избранного" : "В избранное"}">${isFav ? "★" : "☆"}</button>
                <button class="btn btn-sm btn-primary" data-ch-play="${g.placeId}"><svg class="ic-sm"><use href="#i-play"/></svg>Играть</button>
              </div>
            </div>`;
        }).join("") || `
          <div class="card" style="padding:32px;text-align:center;color:var(--text-2)">По вашему запросу игр не найдено.</div>`}
      </div>

      ${data?.hasMore ? `
      <div class="card" style="padding:12px 16px;display:flex;align-items:center;justify-content:space-between;gap:12px;margin-top:4px">
        <span class="set-sub">Показано ${games.length} из ${fmtNum(data.totalInDb || games.length)} игр</span>
        <button class="btn btn-primary" id="ch-load-more">Продолжить топ (+50)</button>
      </div>` : ""}`;

    root.querySelector("#ch-refresh").onclick = () => A().refreshCharts(true);
    const loadMoreBtn = root.querySelector("#ch-load-more");
    if (loadMoreBtn) loadMoreBtn.onclick = async () => {
      state.chartsLimit = (state.chartsLimit || 50) + 50;
      loadMoreBtn.disabled = true;
      loadMoreBtn.textContent = "Загружаем...";
      await A().refreshCharts(false);
    };
    root.querySelectorAll("[data-ch-cat]").forEach(b => b.onclick = () => {
      state.chartsCat = b.dataset.chCat;
      state.chartsLimit = 50;
      A().refreshCharts(false);
    });
    root.querySelector("#ch-search").oninput = (e) => {
      state.chartsQuery = e.target.value;
      state.chartsLimit = 50;
      clearTimeout(searchTimer);
      searchTimer = setTimeout(() => A().refreshCharts(false), 220);
    };

    const byId = new Map(games.map(g => [g.placeId, g]));
    root.querySelectorAll("[data-ch-open]").forEach(row => {
      row.onclick = () => openGame(parseInt(row.dataset.chOpen, 10));
    });
    root.querySelectorAll("[data-ch-graph]").forEach(btn => {
      btn.onclick = (e) => { e.stopPropagation(); openGame(parseInt(btn.dataset.chGraph, 10)); };
    });
    root.querySelectorAll("[data-ch-srv]").forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        state.serverBrowsePlaceId = String(btn.dataset.chSrv);
        state.serverSubTab = "browse";
        A().switchTab("servers");
      };
    });
    root.querySelectorAll("[data-ch-play]").forEach(btn => {
      btn.onclick = (e) => { e.stopPropagation(); A().launchRoblox({ placeId: parseInt(btn.dataset.chPlay, 10) }); };
    });
    root.querySelectorAll("[data-ch-fav]").forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        const pid = parseInt(btn.dataset.chFav, 10);
        const g = byId.get(pid);
        const arr = state.config.favorites || (state.config.favorites = []);
        const idx = arr.findIndex(f => f.placeId === pid);
        if (idx >= 0) { arr.splice(idx, 1); A().toast("Убрано из избранного", "info"); }
        else if (g) { arr.unshift({ placeId: g.placeId, name: g.name, creator: g.creator || "", thumbnailUrl: g.iconUrl || "" }); A().toast(`«${g.name}» в избранном`, "ok"); }
        A().saveConfig(true);
        A().renderView();
      };
    });
  }

  return { charts, openGame };
})();
