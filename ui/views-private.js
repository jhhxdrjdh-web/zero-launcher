// Private Servers Catalog (rbxservers.xyz open discovery + in-app browser)
window.ViewsPrivate = (() => {
  const A = () => window.Aether;
  const esc = (s) => A().esc(s);
  let searchTimer = null;

  function renderGameDetail(root) {
    const { state } = A();
    const d = state.privDetail;
    const loading = state.privDetailLoading;

    if (loading || !d) {
      root.innerHTML = `
        <div class="page-head">
          <button class="btn btn-sm" id="ps-back">← Назад к играм</button>
          <div class="page-title">Загрузка серверов...</div>
        </div>
        <div class="card" style="padding:36px;text-align:center;color:var(--text-2)">Загружаем список приватных серверов с rbxservers.xyz...</div>`;
      root.querySelector("#ps-back").onclick = () => { state.privDetail = null; state.privDetailLoading = false; A().renderView(); };
      return;
    }

    const g = d.game || {};
    const servers = d.servers || [];
    const pageUrl = d.pageUrl || `https://rbxservers.xyz/games/${g.placeId || ""}`;
    const bannerStyle = g.thumbnailUrl
      ? `background-image:url('${esc(g.thumbnailUrl)}')`
      : `background:radial-gradient(circle at 20% 25%, rgba(var(--accent-rgb), 0.3), transparent 65%), var(--bg-elev)`;

    root.innerHTML = `
      <div class="page-head">
        <div class="flex-row" style="gap:10px">
          <button class="btn btn-sm" id="ps-back">← Назад к играм</button>
          ${g.placeId ? `<span class="mono" style="font-size:11.5px;color:var(--text-3)">PlaceId ${g.placeId}</span>` : ""}
        </div>
        <div class="page-actions">
          <button class="btn btn-sm" id="ps-det-ext">В браузере ↗</button>
          <button class="btn btn-sm btn-primary" id="ps-det-open">Открыть страницу игры</button>
        </div>
      </div>

      <div class="card ch-det-hero">
        <div class="card-bg-clip"><div class="ch-det-banner" style="${bannerStyle}"></div></div>
        <div class="ch-det-hero-inner">
          ${g.iconUrl ? `<img class="ch-det-ico" src="${esc(g.iconUrl)}"/>` : `<div class="ch-det-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
          <div style="flex:1;min-width:0">
            <div class="ch-det-title">${esc(g.name || "Игра Roblox")}</div>
            <div class="ch-det-sub">Приватных серверов на rbxservers.xyz: <strong>${g.serverCount || servers.length}</strong></div>
          </div>
          ${g.placeId ? `<button class="btn btn-sm btn-launch" id="ps-det-play"><svg class="ic-sm"><use href="#i-play"/></svg>Обычный вход</button>` : ""}
        </div>
      </div>

      <div class="card" style="padding:12px 16px">
        <div class="card-desc">Нажмите <strong>«Открыть»</strong> — страница сервера откроется во встроенном окне Lumi Launcher. Нажмите Join на сайте, и лаунчер сам перехватит запуск Roblox.</div>
      </div>

      <div class="stack" style="gap:8px">
        ${servers.map((s, idx) => `
          <div class="card ps-srv-row">
            <div class="ps-srv-num">#${idx + 1}</div>
            <div style="flex:1;min-width:0">
              <div class="ch-name" style="font-size:13px">${esc(s.name)}</div>
              <div class="ch-meta mono">rbxservers.xyz/servers/${esc((s.uuid || "").slice(0, 8))}…</div>
            </div>
            <div class="flex-row" style="gap:6px;flex-shrink:0">
              <button class="btn btn-sm btn-primary" data-ps-srv-open="${esc(s.url)}" data-ps-srv-name="${esc(s.name)}">Открыть</button>
              <button class="btn btn-sm" data-ps-srv-ext="${esc(s.url)}" title="Открыть в браузере">↗</button>
            </div>
          </div>`).join("") || `
          <div class="card" style="padding:30px;text-align:center;color:var(--text-2)">
            <div style="font-weight:600;margin-bottom:6px">Список серверов не найден в разметке страницы</div>
            <div class="card-desc" style="margin-bottom:12px">Откройте страницу игры на rbxservers.xyz — все серверы доступны там.</div>
            <button class="btn btn-sm btn-primary" id="ps-empty-open">Открыть страницу игры</button>
          </div>`}
      </div>`;

    root.querySelector("#ps-back").onclick = () => { state.privDetail = null; A().renderView(); };
    root.querySelector("#ps-det-open").onclick = () => A().invoke("privateServers.open", { url: pageUrl, title: g.name || "rbxservers.xyz" });
    root.querySelector("#ps-det-ext").onclick = () => A().invoke("system.openPath", { path: pageUrl });
    const eo = root.querySelector("#ps-empty-open");
    if (eo) eo.onclick = () => A().invoke("privateServers.open", { url: pageUrl, title: g.name || "rbxservers.xyz" });
    const dp = root.querySelector("#ps-det-play");
    if (dp) dp.onclick = () => A().launchRoblox({ placeId: g.placeId });

    root.querySelectorAll("[data-ps-srv-open]").forEach(btn => {
      btn.onclick = () => A().invoke("privateServers.open", { url: btn.dataset.psSrvOpen, title: btn.dataset.psSrvName });
    });
    root.querySelectorAll("[data-ps-srv-ext]").forEach(btn => {
      btn.onclick = () => A().invoke("system.openPath", { path: btn.dataset.psSrvExt });
    });
  }

  async function openGame(placeId, fallbackGame) {
    const { state } = A();
    state.privDetail = null;
    state.privDetailLoading = true;
    A().renderView();
    try {
      const r = await A().invoke("privateServers.game", { placeId });
      if (r?.ok) {
        if (!r.game && fallbackGame) r.game = fallbackGame;
        state.privDetail = r;
      } else {
        state.privDetail = { game: fallbackGame || { placeId, name: `Place ${placeId}` }, servers: [], pageUrl: `https://rbxservers.xyz/games/${placeId}` };
      }
    } catch (e) {
      A().toast("Ошибка загрузки серверов: " + e.message, "err");
      state.privDetail = null;
    } finally {
      state.privDetailLoading = false;
      if (state.tab === "private") A().renderView();
    }
  }

  function view(root) {
    const { state } = A();
    if (state.privDetail || state.privDetailLoading) {
      renderGameDetail(root);
      return;
    }

    const data = state.privData;
    const games = data?.games || [];
    const q = state.privQuery || "";
    const page = state.privPage || 1;
    const hasNext = !!data?.hasNext && !q.trim();

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-lock"/></svg>Приватные сервера</div>
          <div class="page-sub">Каталог игр с бесплатными приватными серверами (rbxservers.xyz)</div>
        </div>
        <div class="page-actions">
          <button class="btn btn-sm" id="ps-site-open">Открыть сайт</button>
          <button class="btn btn-sm" id="ps-refresh"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить</button>
        </div>
      </div>

      <div class="card" style="padding:13px 16px">
        <div class="flex-between" style="flex-wrap:wrap;gap:10px">
          <input class="input" id="ps-search" style="flex:1;min-width:220px" placeholder="Поиск игры на rbxservers.xyz (например, Blox Fruits, Bee Swarm)..." value="${esc(q)}" />
          <div class="flex-row" style="gap:6px">
            <button class="btn btn-sm" id="ps-prev" ${page <= 1 || q.trim() ? "disabled" : ""}>←</button>
            <span class="mono" style="font-size:11.5px;color:var(--text-2);min-width:52px;text-align:center">${q.trim() ? "Поиск" : `Стр. ${page}`}</span>
            <button class="btn btn-sm" id="ps-next" ${!hasNext ? "disabled" : ""}>→</button>
          </div>
        </div>
      </div>

      <div class="ps-grid">
        ${state.privLoading && !games.length ? `
          <div class="card" style="grid-column:1/-1;padding:36px;text-align:center;color:var(--text-2)">Загружаем каталог игр с rbxservers.xyz...</div>
        ` : games.map(g => `
          <div class="card ps-game-card" data-ps-game="${g.placeId}">
            ${g.iconUrl ? `<img class="ps-ico" src="${esc(g.iconUrl)}"/>` : `<div class="ps-ico pt-ico-ph">${esc((g.name || "G")[0])}</div>`}
            <div style="flex:1;min-width:0">
              <div class="ch-name" style="font-size:13px">${esc(g.name)}</div>
              <div class="ch-meta">Серверов: <strong>${g.serverCount || 0}</strong></div>
            </div>
            <button class="btn btn-sm btn-primary" data-ps-open="${g.placeId}">Серверы</button>
            <button class="btn btn-sm" data-ps-ext="${esc(g.pageUrl)}" title="Открыть в браузере">↗</button>
          </div>`).join("") || `
          <div class="card" style="grid-column:1/-1;padding:32px;text-align:center;color:var(--text-2)">Игры не найдены. Попробуйте другой запрос.</div>`}
      </div>`;

    root.querySelector("#ps-refresh").onclick = () => A().refreshPrivateServers(true);
    root.querySelector("#ps-site-open").onclick = () => A().invoke("privateServers.open", { url: "https://rbxservers.xyz/", title: "rbxservers.xyz" });
    root.querySelector("#ps-prev").onclick = () => { if (page > 1) { state.privPage = page - 1; A().refreshPrivateServers(false); } };
    root.querySelector("#ps-next").onclick = () => { if (hasNext) { state.privPage = page + 1; A().refreshPrivateServers(false); } };
    root.querySelector("#ps-search").oninput = (e) => {
      state.privQuery = e.target.value;
      clearTimeout(searchTimer);
      searchTimer = setTimeout(() => A().refreshPrivateServers(false), 300);
    };

    const byId = new Map(games.map(g => [g.placeId, g]));
    root.querySelectorAll("[data-ps-game]").forEach(card => {
      card.onclick = () => {
        const pid = parseInt(card.dataset.psGame, 10);
        openGame(pid, byId.get(pid));
      };
    });
    root.querySelectorAll("[data-ps-open]").forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        const pid = parseInt(btn.dataset.psOpen, 10);
        openGame(pid, byId.get(pid));
      };
    });
    root.querySelectorAll("[data-ps-ext]").forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        A().invoke("system.openPath", { path: btn.dataset.psExt });
      };
    });
  }

  return { view, openGame };
})();
