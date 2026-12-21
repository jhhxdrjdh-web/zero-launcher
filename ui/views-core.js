// Views 1-5: Home, Sorted Versions, My PC & Boost, FastFlags, Font Studio (with Pre-Download Previews)
window.ViewsCore = (() => {
  const A = () => window.Aether;
  const esc = (s) => A().esc(s);

  // Shared Fix & Quick Utilities Hub (Home + My PC)
  function renderFixHubHtml() {
    const cfg = A().state.config;
    const ovOn = !!(cfg.overlay && cfg.overlay.enabled);
    const afkOn = !!cfg.integrations.antiAfkEnabled;
    const oofOn = !!(cfg.mods && cfg.mods.enabled && cfg.mods.deathSoundMode === "oof");
    return `
      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-wrench"/></svg>Центр фиксов и быстрых утилит</div>
          <div class="flex-row" style="gap:7px">
            <button class="btn btn-sm" data-fix-act="oof-play" title="Прослушать звук смерти Oof"><svg class="ic-sm"><use href="#i-vol"/></svg>Слушать Oof</button>
            <button class="btn btn-sm" data-fix-act="uistudio"><svg class="ic-sm"><use href="#i-palette"/></svg>UI Studio Roblox</button>
            <button class="btn btn-sm btn-primary" data-fix-act="all"><svg class="ic-sm"><use href="#i-bolt"/></svg>Починить ВСЁ (1 клик)</button>
          </div>
        </div>
        <div class="fix-grid">
          <button class="fix-tile" data-fix-act="images">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-eye"/></svg></span>
              <div class="fix-body"><div class="fix-title">Фикс картинок</div><div class="fix-sub">HTTP-кэш, hosts, DNS</div></div>
            </div>
            <span class="fix-chev">›</span>
          </button>
          <button class="fix-tile" data-fix-act="network">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-globe"/></svg></span>
              <div class="fix-body"><div class="fix-title">Фикс сети и VPN</div><div class="fix-sub">Диагностика и DNS</div></div>
            </div>
            <span class="fix-chev">›</span>
          </button>
          <button class="fix-tile" data-fix-act="crashes">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-shield"/></svg></span>
              <div class="fix-body"><div class="fix-title">Фикс крашей</div><div class="fix-sub">Логи и процессы</div></div>
            </div>
            <span class="fix-chev">›</span>
          </button>
          <div class="fix-tile" data-fix-act="oof" role="button">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-vol"/></svg></span>
              <div class="fix-body"><div class="fix-title">Звук «Oof»</div><div class="fix-sub">Старый звук смерти</div></div>
            </div>
            <label class="switch sm" onclick="event.stopPropagation()"><input type="checkbox" ${oofOn ? "checked" : ""} onchange="this.closest('[data-fix-act]').click()"><span></span></label>
          </div>
          <div class="fix-tile" data-fix-act="overlay" role="button">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-bolt"/></svg></span>
              <div class="fix-body"><div class="fix-title">HUD Оверлей</div><div class="fix-sub">FPS, пинг, CPU, RAM</div></div>
            </div>
            <label class="switch sm" onclick="event.stopPropagation()"><input type="checkbox" ${ovOn ? "checked" : ""} onchange="this.closest('[data-fix-act]').click()"><span></span></label>
          </div>
          <div class="fix-tile" data-fix-act="antiafk" role="button">
            <div class="flex-row" style="gap:9px;min-width:0">
              <span class="fix-ico"><svg class="ic-sm"><use href="#i-play"/></svg></span>
              <div class="fix-body"><div class="fix-title">Anti-AFK <span class="tag-risk" title="Отправляет WM_MOUSEMOVE раз в 14 мин">ОСТОРОЖНО</span></div><div class="fix-sub">Защита от кика</div></div>
            </div>
            <label class="switch sm" onclick="event.stopPropagation()"><input type="checkbox" ${afkOn ? "checked" : ""} onchange="this.closest('[data-fix-act]').click()"><span></span></label>
          </div>
        </div>
      </div>`;
  }

  function bindFixHub(root) {
    const cfg = A().state.config;
    root.querySelectorAll("[data-fix-act]").forEach(btn => {
      btn.onclick = async () => {
        const act = btn.dataset.fixAct;
        if (act === "images") {
          const r = await A().invoke("optimizer.fixImages", { flushDns: true });
          A().toast(r.message || "Кэш картинок очищен", "ok");
          A().openModal(`
            <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Современный фикс картинок (tr.rbxcdn.com)</div></div>
            <div class="stack">
              <div class="card-desc">Локальный кэш HTTP и DNS уже очищены. Если миниатюры всё равно серые — часто виноват старый блок <code>rbxcdn.com</code> в файле <b>hosts</b>.</div>
              <button class="btn btn-primary w-full" id="hf-pin">Привязать только tr.rbxcdn.com к лучшему IP (UAC)</button>
              <button class="btn w-full" id="hf-clean">Очистить старые записи rbxcdn из hosts (UAC)</button>
              <div class="flex-row" style="justify-content:flex-end;margin-top:4px"><button class="btn btn-sm" id="hf-cls">Закрыть</button></div>
            </div>`);
          document.getElementById("hf-cls").onclick = A().closeModal;
          document.getElementById("hf-pin").onclick = async () => {
            const hr = await A().invoke("optimizer.fixHostsCdn", { mode: "pin" });
            A().toast(hr.message || "Готово", hr.ok ? "ok" : "warn"); A().closeModal();
          };
          document.getElementById("hf-clean").onclick = async () => {
            const hr = await A().invoke("optimizer.fixHostsCdn", { mode: "clean" });
            A().toast(hr.message || "Готово", hr.ok ? "ok" : "warn"); A().closeModal();
          };
        } else if (act === "network") {
          A().toast("Проверяем VPN, DNS и скорость API Roblox...", "info");
          const r = await A().invoke("optimizer.diagnoseNetwork");
          const rows = (r.endpoints || []).map(ep => `
            <div class="set-row">
              <span>${esc(ep.name)}</span>
              <span class="badge ${ep.ms > 0 && ep.ms < 250 ? "badge-live" : ep.ms > 0 && ep.ms < 500 ? "badge-warn" : "badge-err"}">${ep.ms > 0 ? ep.ms + " ms" : "TIMEOUT"}</span>
            </div>`).join("");
          A().openModal(`
            <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-globe"/></svg>Диагностика сети, VPN и картинок</div></div>
            <div class="stack">
              <div style="padding:10px 12px;border-radius:10px;border:1px solid ${r.vpnDetected ? "rgba(250,204,21,0.45)" : "rgba(52,211,153,0.45)"};background:var(--bg-elev);font-size:12px">
                <strong>${r.vpnDetected ? "Обнаружен активный VPN / Прокси" : "Прямое соединение (VPN не обнаружен)"}</strong>
                <div class="set-sub" style="margin-top:4px">${esc(r.recommendation || "")}</div>
              </div>
              <div class="stack" style="gap:4px">${rows}</div>
              <div class="card-desc">DNS сброшен, HTTP-ускорение и FFlags для быстрой загрузки картинок и профилей применены.</div>
              <div class="flex-row" style="justify-content:flex-end"><button class="btn btn-primary" id="m-net-ok">Готово</button></div>
            </div>`);
          document.getElementById("m-net-ok").onclick = A().closeModal;
        } else if (act === "uistudio") {
          A().state.fflagSubTab = "ui";
          A().switchTab("fflags");
        } else if (act === "crashes") {
          const r = await A().invoke("optimizer.fixCrashes");
          A().toast(r.message || "Краш-фикс выполнен", "ok");
        } else if (act === "oof") {
          const nextOn = !(cfg.mods.enabled && cfg.mods.deathSoundMode === "oof");
          cfg.mods.enabled = true;
          cfg.mods.deathSoundMode = nextOn ? "oof" : "default";
          await A().saveConfig(true);
          await A().invoke("mods.apply");
          A().toast(nextOn ? "Старый звук «Oof» (2006) включён!" : "Стандартный звук смерти возвращён", "ok");
          A().renderView();
        } else if (act === "oof-play") {
          const prevMode = cfg.mods.deathSoundMode;
          cfg.mods.deathSoundMode = "oof";
          await A().saveConfig(true);
          const r = await A().invoke("mods.previewDeathSound");
          cfg.mods.deathSoundMode = prevMode;
          await A().saveConfig(true);
          if (!r.ok) return A().toast(r.message || "Не удалось загрузить Oof", "warn");
          try { new Audio(r.url).play(); A().toast("Воспроизведение «Oof»...", "info"); } catch {}
        } else if (act === "ram") {
          const r = await A().invoke("optimizer.trimRam");
          A().toast(`Освобождено ${r.freedMb || 0} МБ (процессов: ${r.count || 0})`, "ok");
        } else if (act === "all") {
          const r = await A().invoke("optimizer.fixAll");
          A().toast(r.message || "Все фиксы выполнены", "ok");
          if (A().state.tab === "pc") A().refreshCache();
        } else if (act === "overlay") {
          if (!cfg.overlay) cfg.overlay = { enabled: false };
          cfg.overlay.enabled = !cfg.overlay.enabled;
          await A().saveConfig(true);
          await A().invoke("overlay.sync", { preview: A().getOverlayPreview() });
          A().toast(cfg.overlay.enabled ? "Игровой HUD-оверлей включён" : "Игровой HUD-оверлей выключен", "ok");
          A().renderView();
        } else if (act === "antiafk") {
          cfg.integrations.antiAfkEnabled = !cfg.integrations.antiAfkEnabled;
          await A().saveConfig(true);
          A().toast(cfg.integrations.antiAfkEnabled ? "Anti-AFK защита включена" : "Anti-AFK защита выключена", "ok");
          A().renderView();
        }
      };
    });
  }

  // 1. HOME
  function home(root) {
    const { state, fmtDur, sparkSvg } = A();
    const cfg = state.config, sp = state.specs || {}, tel = state.telemetry, ses = state.session || {};
    const activeVer = cfg.version.activeVersionHash || "Не выбрана";
    const ptGames = (state.playtimeData?.games || []).length
      ? state.playtimeData.games
      : Object.values(cfg.playtime || {}).filter(g => g && g.placeId > 0 && g.name !== "Roblox");
    const totalPlaySec = state.playtimeData?.summary?.totalSec ?? ptGames.reduce((acc, g) => acc + (g.totalSeconds || 0), 0);
    const hl = state.robloxHealth;
    const healthBadge = hl
      ? `<span class="status-inline" id="home-health" title="Нажмите для перепроверки"><span class="sdot ${hl.overall === "online" ? "" : hl.overall === "degraded" ? "warn" : "err"}"></span><span>Roblox ${hl.overall === "online" ? "Online" : hl.overall}${hl.avgMs > 0 ? " · <span class='mono'>" + Math.round(hl.avgMs) + "ms</span>" : ""}</span></span>`
      : `<span class="status-inline" id="home-health"><span class="sdot"></span><span>Roblox ...</span></span>`;

    // Recent real games (sorted by lastPlayedAt) + Hero cover
    const recentGames = ptGames.slice().sort((a, b) => (b.lastPlayedAt || "").localeCompare(a.lastPlayedAt || "")).slice(0, 5);
    const fmtPt = (sec) => window.ViewsPlaytime?.fmtHuman ? window.ViewsPlaytime.fmtHuman(sec) : fmtDur(sec);
    const heroCover = ses.thumbnailUrl || (state.activeSessions || []).find(s => s.gameIconUrl)?.gameIconUrl || recentGames.find(g => g.bannerUrl || g.iconUrl)?.bannerUrl || recentGames.find(g => g.iconUrl)?.iconUrl || (cfg.favorites || []).find(f => f.thumbnailUrl)?.thumbnailUrl || "";

    root.innerHTML = `
      <div class="card accent-frame hero-card" style="padding:18px 20px">
        ${heroCover ? `<div class="card-bg-clip"><div class="hero-cover" style="background-image:url('${esc(heroCover)}')"></div></div>` : ""}
        <div class="hero-inner">
        <div class="flex-between" style="flex-wrap:wrap;gap:14px">
          <div style="display:flex;flex-direction:column;gap:7px;flex:1;min-width:260px">
            <div class="flex-row" style="gap:10px;align-items:center">
              ${healthBadge}
              <span class="mono" style="font-size:11px;color:var(--text-3)">${esc(activeVer)}</span>
              ${cfg.fonts.enabled ? `<span style="font-size:11px;color:var(--text-3)">· ${esc(cfg.fonts.globalFontName || "Custom")}</span>` : ""}
            </div>
            <div style="font-size:21px;font-weight:800;letter-spacing:-0.025em">
              ${ses.isRunning && ses.gameName ? `В игре: ${esc(ses.gameName)}` : "Готов к запуску Roblox"}
            </div>
            <div class="card-desc">
              ${ses.isRunning && ses.serverCity
                ? `Сервер: ${esc(ses.serverCity)}, ${esc(ses.serverCountry)} · IP ${esc(ses.serverIp)} · Пинг ${ses.serverPingMs > 0 ? ses.serverPingMs + "ms" : "—"}`
                : `${esc(sp.gpuName || "GPU")} · ${sp.monitorRefreshHz || 60}Hz · Цель ${cfg.fFlags.presets.fpsCap} FPS · Наиграно ${fmtDur(totalPlaySec)}`}
            </div>
          </div>

          <div class="stack" style="min-width:220px;flex:1 1 240px">
            <div class="flex-row" style="gap:8px">
              <button class="btn btn-primary btn-lg btn-launch" id="home-launch" style="flex:1">
                <svg class="ic"><use href="#i-play"/></svg>${esc(t("launchBtn"))}
              </button>
              ${tel.isRunning ? `<button class="btn btn-danger btn-lg" id="home-kill" title="${esc(t("killAll"))}"><svg class="ic"><use href="#i-stop"/></svg></button>` : ""}
            </div>
            <div class="flex-row" style="gap:6px">
              <input class="input mono" id="home-place-in" style="flex:1" placeholder="${esc(t("placePlaceholder"))}" />
              <button class="btn" id="home-join-btn">${esc(t("join"))}</button>
            </div>
          </div>
        </div>

        <div class="flex-row" style="margin-top:13px;padding-top:12px;border-top:1px solid var(--border);justify-content:space-between">
          <div class="flex-row" style="gap:7px">
            <button class="btn btn-sm btn-ok" id="home-auto-opt"><svg class="ic-sm"><use href="#i-bolt"/></svg>${esc(t("autoOptNow"))}</button>
            <button class="btn btn-sm" id="home-safe-launch" title="Запустить Roblox без модов, шрифтов и кастомных FFlags"><svg class="ic-sm"><use href="#i-shield"/></svg>Чистый запуск</button>
            <button class="btn btn-sm" id="home-apply-all"><svg class="ic-sm"><use href="#i-check"/></svg>${esc(t("applyAll"))}</button>
            <button class="btn btn-sm" id="home-go-ver"><svg class="ic-sm"><use href="#i-versions"/></svg>Прошлые версии</button>
            <button class="btn btn-sm" id="home-go-pc"><svg class="ic-sm"><use href="#i-cpu"/></svg>Что на ПК</button>
          </div>
          <span class="mono" style="font-size:11px;color:var(--text-3)">Версий на ПК: ${state.installedVersions.length}</span>
        </div>
        </div>
      </div>

      ${renderFixHubHtml()}

      <div class="status-strip">
        <div class="ss-item">
          <span class="sdot ${tel.isRunning ? "" : "warn"}" style="width:7px;height:7px;border-radius:50%;background:${tel.isRunning ? "var(--ok)" : "var(--text-3)"}"></span>
          <span>Roblox:</span>
          <span class="ss-val" id="ss-rbx">${tel.isRunning ? `${tel.instanceCount} proc · ${tel.rbxRamMb} MB` : "Ожидание"}</span>
          ${tel.timerResActive ? `<span class="badge badge-accent">0.5ms</span>` : ""}
        </div>
        <div class="ss-sep"></div>
        <div class="ss-item">
          <span>Сессия:</span>
          <span class="ss-val" id="ss-ses">${tel.isRunning ? fmtDur(tel.sessionSec) : "IDLE"}</span>
          <span class="mono" style="font-size:11px;color:var(--text-3)" id="ss-ping">${tel.pingMs > 0 ? `· ${tel.pingMs} ms` : (tel.discordConnected ? "· Discord RPC" : "")}</span>
        </div>
        <div class="ss-sep"></div>
        <div class="ss-item">
          <span>Кэш Roblox:</span>
          <span class="ss-val" id="ss-cache">${state.cacheInfo ? A().fmtBytes(state.cacheInfo.totalBytes) : "—"}</span>
          <button class="btn btn-sm" id="home-clean-cache" style="height:24px;padding:0 8px;font-size:11px">Очистить</button>
        </div>
      </div>

      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-play"/></svg>Избранные игры</div>
            <button class="btn btn-sm" id="home-add-fav"><svg class="ic-sm"><use href="#i-plus"/></svg>Добавить</button>
          </div>
          <div class="stack" style="max-height:255px;overflow-y:auto">
            ${(cfg.favorites || []).map((g, idx) => `
              <div class="game-card">
                ${g.thumbnailUrl ? `<img class="game-thumb" src="${esc(g.thumbnailUrl)}"/>` : `<div class="game-thumb">${esc((g.name || "R")[0])}</div>`}
                <div style="flex:1;min-width:0">
                  <div style="font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(g.name)}</div>
                  <div class="mono" style="font-size:11px;color:var(--text-3)">ID ${g.placeId}${g.creator ? " · " + esc(g.creator) : ""}</div>
                </div>
                <button class="btn btn-sm btn-primary" data-fav-play="${g.placeId}"><svg class="ic-sm"><use href="#i-play"/></svg></button>
                <button class="btn btn-sm btn-danger" data-fav-del="${idx}" title="Удалить"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
              </div>`).join("") || `<div class="card-desc">Добавьте любимые игры по PlaceId или ссылке.</div>`}
          </div>
        </div>

        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-clock"/></svg>Недавние игры</div>
            <button class="btn btn-sm" id="home-go-playtime">Вся статистика →</button>
          </div>
          <div class="stack" style="max-height:255px;overflow-y:auto">
            ${recentGames.map(g => `
              <div class="game-card">
                ${g.iconUrl ? `<img class="game-thumb" src="${esc(g.iconUrl)}"/>` : `<div class="game-thumb">${esc((g.name || "G")[0])}</div>`}
                <div style="flex:1;min-width:0">
                  <div style="font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(g.name)}</div>
                  <div class="mono" style="font-size:11px;color:var(--text-3)">${fmtPt(g.totalSeconds)}${g.lastPlayedAt ? " · " + esc(g.lastPlayedAt) : ""}</div>
                </div>
                <button class="btn btn-sm btn-primary" data-fav-play="${g.placeId}"><svg class="ic-sm"><use href="#i-play"/></svg></button>
              </div>`).join("") || `<div class="card-desc">Зайдите в любой плейс Roblox — здесь появятся ваши реальные недавние игры и время в них.</div>`}
          </div>
        </div>
      </div>`;

    root.querySelector("#home-launch").onclick = () => A().launchRoblox();
    const kb = root.querySelector("#home-kill");
    if (kb) kb.onclick = async () => { const r = await A().invoke("launcher.killAll"); A().toast(`Закрыто процессов: ${r.killed}`, "warn"); };
    root.querySelector("#home-join-btn").onclick = () => {
      const pid = A().parsePlaceInput(root.querySelector("#home-place-in").value);
      if (!pid) return A().toast("Введите PlaceId или ссылку на игру Roblox", "warn");
      A().launchRoblox({ placeId: pid });
    };
    root.querySelector("#home-auto-opt").onclick = async () => {
      const r = await A().invoke("optimizer.autoProfile", { profile: "auto" });
      if (r.ok) { state.config = r.config; await A().invoke("fflags.apply"); A().toast(`Автооптимизация: ${r.profile.toUpperCase()} (${r.targetFps} FPS)`, "ok"); A().renderView(); }
    };
    root.querySelector("#home-safe-launch").onclick = async () => {
      A().toast("Чистый запуск без модов и шрифтов...", "info");
      await A().invoke("launcher.play", { safeMode: true });
    };
    root.querySelector("#home-apply-all").onclick = async () => {
      await A().invoke("fflags.apply"); await A().invoke("fonts.apply"); await A().invoke("mods.apply"); await A().invoke("optimizer.applyLive");
      A().toast("Конфиг, шрифты, моды и оптимизация применены!", "ok");
    };
    const hb = root.querySelector("#home-health");
    if (hb) hb.onclick = async () => { A().toast("Проверяем доступность серверов Roblox...", "info"); await A().refreshHealth(); };
    root.querySelector("#home-go-ver").onclick = () => A().switchTab("versions");
    root.querySelector("#home-go-pc").onclick = () => A().switchTab("pc");
    const hgp = root.querySelector("#home-go-playtime");
    if (hgp) hgp.onclick = () => A().switchTab("playtime");
    const hcc = root.querySelector("#home-clean-cache");
    if (hcc) hcc.onclick = async () => {
      const r = await A().invoke("optimizer.cleanCache");
      A().toast(`Кэш очищен (${A().fmtBytes(r.freedBytes)})`, "ok");
      A().refreshCache();
    };
    if (!state.cacheInfo) A().refreshCache();
    // Resolve & cache real game names by PlaceId for recent sessions
    if (!state._placeLookupDone) {
      const unnamed = (cfg.history || []).slice(0, 12).filter(h => h.placeId > 0 && (!h.gameName || h.gameName === "Roblox" || h.gameName.startsWith("Place ")));
      if (unnamed.length) {
        state._placeLookupDone = true;
        const uniqPids = [...new Set(unnamed.map(h => h.placeId))];
        Promise.all(uniqPids.map(async pid => {
          try {
            const g = await A().invoke("servers.lookupGame", { placeId: pid });
            if (g?.name && g.name !== "Roblox") {
              (cfg.history || []).forEach(h => { if (h.placeId === pid && (!h.gameName || h.gameName === "Roblox" || h.gameName.startsWith("Place "))) h.gameName = g.name; });
              return true;
            }
          } catch {}
          return false;
        })).then(res => {
          if (res.some(Boolean)) { A().saveConfig(true); if (state.tab === "home") A().renderView(); }
        });
      }
    }
    bindFixHub(root);
    root.querySelector("#home-add-fav").onclick = () => {
      A().openModal(`
        <div class="card-head"><div class="card-title">Найти и добавить игру Roblox</div></div>
        <div class="stack">
          <div class="flex-row" style="gap:6px">
            <input class="input" id="m-q" style="flex:1" placeholder="Название игры (Doors, Blox Fruits) или PlaceId..." />
            <button class="btn btn-primary" id="m-search">Найти</button>
          </div>
          <div id="m-results" class="stack" style="max-height:260px;overflow-y:auto">
            <div class="card-desc">Введите название любой игры Roblox — найдём её с обложкой и онлайном, или вставьте PlaceId/ссылку.</div>
          </div>
          <div class="flex-row" style="justify-content:flex-end"><button class="btn" id="m-cancel">Закрыть</button></div>
        </div>`);
      document.getElementById("m-cancel").onclick = A().closeModal;
      const runSearch = async () => {
        const raw = document.getElementById("m-q").value.trim();
        if (!raw) return;
        const box = document.getElementById("m-results");
        const directPid = A().parsePlaceInput(raw);
        if (directPid) {
          box.innerHTML = `<div class="card-desc">Загрузка PlaceId ${directPid}...</div>`;
          const g = await A().invoke("servers.lookupGame", { placeId: directPid });
          cfg.favorites.unshift({ placeId: directPid, name: g.name || `Place ${directPid}`, creator: g.creator || "", thumbnailUrl: g.thumbnailUrl || "" });
          A().saveConfig(true); A().closeModal(); A().renderView(); A().toast(`Добавлено: ${g.name}`, "ok");
          return;
        }
        box.innerHTML = `<div class="card-desc">Ищем «${esc(raw)}» в Roblox...</div>`;
        const r = await A().invoke("servers.searchGames", { query: raw });
        const list = r.games || [];
        if (!list.length) { box.innerHTML = `<div class="card-desc">Игры не найдены.</div>`; return; }
        box.innerHTML = list.map((g, i) => `
          <div class="game-card" style="padding:8px 10px">
            ${g.thumbnailUrl ? `<img class="game-thumb" style="width:40px;height:40px" src="${esc(g.thumbnailUrl)}"/>` : `<div class="game-thumb" style="width:40px;height:40px">R</div>`}
            <div style="flex:1;min-width:0"><div style="font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(g.name)}</div><div class="mono" style="font-size:10.5px;color:var(--text-3)">${esc(g.creator)} · ${(g.playing||0).toLocaleString()} онлайн</div></div>
            <button class="btn btn-sm btn-primary" data-pick-sr="${i}">+</button>
          </div>`).join("");
        box.querySelectorAll("[data-pick-sr]").forEach(b => b.onclick = () => {
          const g = list[parseInt(b.dataset.pickSr, 10)];
          cfg.favorites.unshift({ placeId: g.placeId, name: g.name, creator: g.creator, thumbnailUrl: g.thumbnailUrl });
          A().saveConfig(true); A().closeModal(); A().renderView(); A().toast(`Добавлено: ${g.name}`, "ok");
        });
      };
      document.getElementById("m-search").onclick = runSearch;
      document.getElementById("m-q").onkeydown = (e) => { if (e.key === "Enter") runSearch(); };
      document.getElementById("m-q").focus();
    };
    root.querySelectorAll("[data-fav-play]").forEach(b => b.onclick = () => A().launchRoblox({ placeId: parseInt(b.dataset.favPlay, 10) }));
    root.querySelectorAll("[data-fav-del]").forEach(b => b.onclick = () => { cfg.favorites.splice(parseInt(b.dataset.favDel, 10), 1); A().saveConfig(true); A().renderView(); });
  }

  function patchHomeTelemetry() {
    const { state, fmtDur } = A();
    const tel = state.telemetry;
    const set = (id, v) => { const e = document.getElementById(id); if (e) e.textContent = v; };
    set("ss-rbx", tel.isRunning ? `${tel.instanceCount} proc · ${tel.rbxRamMb} MB` : "Ожидание");
    set("ss-ses", tel.isRunning ? fmtDur(tel.sessionSec) : "IDLE");
    set("ss-ping", tel.pingMs > 0 ? `· ${tel.pingMs} ms` : (tel.discordConnected ? "· Discord RPC" : ""));
    if (state.cacheInfo) set("ss-cache", A().fmtBytes(state.cacheInfo.totalBytes));
  }

  // 2. VERSIONS VAULT (STRICTLY ORDERED NEW -> OLD + 1-CLICK PAST DOWNLOAD)
  function versions(root) {
    const { state, fmtBytes } = A();
    const cfg = state.config.version;
    const cat = state.versionCatalog;
    const all = cat?.catalog || [];
    const installed = state.installedVersions || [];
    const partials = cat?.partialDownloads || [];

    // Find immediate previous version (#2 or tag === 'past')
    const pastBuild = all.find(v => v.tag === "past") || all[1];

    // Unique major.minor branches (e.g. 0.751, 0.712, 0.711...)
    const branches = Array.from(new Set(all.map(v => {
      const m = (v.fileVersion || "").match(/^(\d+\.\d+)/);
      return m ? m[1] : "";
    }).filter(Boolean))).slice(0, 28);

    const filtered = all.filter(v => {
      if (state.versionFilter === "installed" && !v.isInstalled) return false;
      if (state.versionFilter === "past" && v.tag === "live") return false;
      if (state.versionBranch !== "all" && !(v.fileVersion || "").startsWith(state.versionBranch + ".")) return false;
      if (state.versionSearch) {
        const q = state.versionSearch.toLowerCase();
        if (!(v.hash || "").toLowerCase().includes(q) && !(v.fileVersion || "").toLowerCase().includes(q) && !(v.date || "").toLowerCase().includes(q)) return false;
      }
      return true;
    });
    const visible = filtered.slice(0, state.versionPageLimit);

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-versions"/></svg>Версии Roblox</div>
          <div class="page-sub">Реестр Windows Roblox: <span class="mono" style="color:${state.systemRegisteredHash?.toLowerCase() === (cfg.activeVersionHash||"").toLowerCase() ? "var(--ok)" : "var(--warn)"}">${esc(state.systemRegisteredHash || "—")}</span> · ${all.length} билдов в архиве</div>
        </div>
        <div class="page-actions">
          ${pastBuild ? `<button class="btn btn-ok" id="ver-dl-past"><svg class="ic-sm"><use href="#i-dl"/></svg>Скачать прошлую (${esc(pastBuild.fileVersion || pastBuild.hash.slice(0,14))})</button>` : ""}
          <button class="btn btn-sm" id="ver-repair"><svg class="ic-sm"><use href="#i-wrench"/></svg>Починить</button>
          <button class="btn btn-sm" id="ver-ping"><svg class="ic-sm"><use href="#i-globe"/></svg>Пинг CDN</button>
          <button class="btn btn-sm btn-primary" id="ver-refresh"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить</button>
        </div>
      </div>

      ${partials.length ? `
      <div class="card accent-frame" style="padding:12px 15px">
        <div class="card-head" style="margin-bottom:8px"><div class="card-title"><svg class="ic"><use href="#i-dl"/></svg>Незавершённые загрузки (продолжить с места обрыва)</div></div>
        <div class="stack" style="gap:7px">
          ${partials.map(p => `
            <div class="flex-between" style="padding:8px 11px;background:var(--bg-elev);border:1px solid var(--border);border-radius:10px">
              <div><strong class="mono">${esc(p.hash)}</strong> <span class="badge badge-warn">Сохранено ${fmtBytes(p.cachedBytes)}</span></div>
              <div class="flex-row" style="gap:6px">
                <button class="btn btn-sm btn-primary" data-v-dl="${esc(p.hash)}"><svg class="ic-sm"><use href="#i-play"/></svg>Продолжить докачку</button>
                <button class="btn btn-sm btn-danger" data-v-clrpart="${esc(p.hash)}" title="Удалить кэш"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
              </div>
            </div>`).join("")}
        </div>
      </div>` : ""}

      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-folder"/></svg>Установлено на ПК (${installed.length})</div>
            <div class="flex-row" style="gap:6px">
              ${installed.length ? `<button class="btn btn-sm btn-danger" id="ver-del-all"><svg class="ic-sm"><use href="#i-trash"/></svg>Удалить все</button>` : ""}
              <button class="btn btn-sm" id="ver-open-vault"><svg class="ic-sm"><use href="#i-folder"/></svg>Папка</button>
            </div>
          </div>
          <div class="stack" style="max-height:178px;overflow-y:auto">
            ${installed.map(v => {
              const isAct = v.hash.toLowerCase() === (cfg.activeVersionHash || "").toLowerCase();
              return `<div class="flex-between" style="padding:8px 11px;border:1px solid ${isAct ? "var(--accent)" : "var(--border)"};background:var(--bg-elev);border-radius:10px">
                <div style="min-width:0">
                  <div class="flex-row" style="gap:6px">
                    <strong class="mono">${esc(v.fileVersion || v.hash)}</strong>
                    <span class="badge ${v.source === "aether" ? "badge-accent" : ""}">${esc(v.source)}</span>
                    ${isAct ? `<span class="badge badge-live">АКТИВНА</span>` : ""}
                  </div>
                  <div class="mono" style="font-size:10.5px;color:var(--text-3)">${esc(v.hash)} · ${fmtBytes(v.sizeBytes)}</div>
                </div>
                <div class="flex-row" style="gap:5px">
                  ${!isAct ? `<button class="btn btn-sm btn-primary" data-v-act="${esc(v.hash)}" data-v-src="${esc(v.source)}">Выбрать</button>` : `<button class="btn btn-sm btn-ok" id="ver-play-act"><svg class="ic-sm"><use href="#i-play"/></svg></button>`}
                  <button class="btn btn-sm btn-danger" data-v-del="${esc(v.hash)}" data-v-src="${esc(v.source)}"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
                </div>
              </div>`;
            }).join("") || `<div style="padding:14px;border-radius:10px;border:1px dashed rgba(var(--accent-rgb),0.4);background:rgba(var(--accent-rgb),0.06);font-size:12px;color:var(--text-2)">На ПК нет установленных версий Roblox. Выберите нужную версию из списка ниже и нажмите <strong>«Скачать»</strong> — она сразу станет единственной активной и пропишется в реестре!</div>`}
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-dl"/></svg>Загрузка по хешу и настройки</div></div>
          <div class="flex-row" style="gap:7px;margin-bottom:9px">
            <input class="input mono" id="ver-custom-hash" style="flex:1" placeholder="Вставьте хеш: version-b130242ed064436f" />
            <button class="btn btn-primary" id="ver-dl-custom"><svg class="ic-sm"><use href="#i-dl"/></svg>Скачать</button>
          </div>
          <div class="set-row">
            <div><div class="set-name">Блокировать автообновление Roblox</div><div class="set-sub">Отключает RobloxPlayerInstaller.exe, чтобы версия не слетала</div></div>
            <label class="switch"><input type="checkbox" id="ver-block-inst" ${state.installerBlocked ? "checked" : ""}><span></span></label>
          </div>
          <div class="set-row">
            <div><div class="set-name">Закрепить версию в лаунчере (Pin)</div><div class="set-sub">Запускать строго выбранный билд</div></div>
            <label class="switch"><input type="checkbox" id="ver-pin" ${cfg.pinActiveVersion ? "checked" : ""}><span></span></label>
          </div>
          <div class="set-row">
            <div><div class="set-name">Сервер CDN и потоки</div></div>
            <div class="flex-row" style="gap:6px">
              <select class="select" id="ver-mirror">
                ${["https://setup-ak.rbxcdn.com","https://setup.rbxcdn.com","https://setup-cf.rbxcdn.com","https://roblox-setup.cachefly.net"].map(m =>
                  `<option value="${m}" ${cfg.cdnMirror === m ? "selected" : ""}>${m.replace("https://","")}</option>`).join("")}
              </select>
              <select class="select" id="ver-threads" style="width:72px">
                ${[4,8,12,16].map(n => `<option value="${n}" ${cfg.downloadThreads === n ? "selected" : ""}>${n}x</option>`).join("")}
              </select>
            </div>
          </div>
          ${state.mirrors.length ? `<div class="flex-row" style="margin-top:8px;gap:5px">${state.mirrors.map(m =>
            `<span class="badge ${m.ok ? "badge-live" : "badge-err"}">${m.url.replace("https://","").split(".")[0]}: ${m.ok ? m.latencyMs + "ms" : "ERR"}</span>`).join("")}</div>` : ""}
        </div>
      </div>

      <div class="card">
        <div class="flex-between" style="margin-bottom:11px;flex-wrap:wrap;gap:9px">
          <div class="seg-bar">
            ${[["all", `Все по порядку (${all.length})`],["past","Только прошлые"],["installed","На ПК"]].map(([id,lbl]) =>
              `<button class="seg-btn ${state.versionFilter === id ? "active" : ""}" data-vf="${id}">${lbl}</button>`).join("")}
          </div>
          <div class="flex-row" style="gap:7px">
            <select class="select mono" id="ver-branch">
              <option value="all">Все ветки (0.751 → 0.5xx)</option>
              ${branches.map(b => `<option value="${b}" ${state.versionBranch === b ? "selected" : ""}>Ветка ${b}.x</option>`).join("")}
            </select>
            <input class="input mono" id="ver-search" style="width:210px" value="${esc(state.versionSearch)}" placeholder="Поиск 0.712 или хеш..." />
          </div>
        </div>

        ${!cat ? `<div class="card-desc" style="padding:22px;text-align:center">Загружаем хронологию версий с setup.rbxcdn.com...</div>` : `
        <div class="tbl-wrap">
          <table class="tbl">
            <thead><tr><th>№</th><th>Версия</th><th>Дата релиза</th><th>Хеш билда</th><th>Статус</th><th style="text-align:right">Действие</th></tr></thead>
            <tbody>
              ${visible.map((v, idx) => {
                const isAct = v.hash.toLowerCase() === (cfg.activeVersionHash || "").toLowerCase();
                const labelBadge = v.tag === "live"
                  ? `<span class="badge badge-live">LIVE</span>`
                  : v.tag === "past" ? `<span class="badge badge-warn">ПРОШЛАЯ</span>`
                  : v.tag === "future" ? `<span class="badge badge-accent">FUTURE</span>`
                  : `<span class="badge">АРХИВ</span>`;
                return `<tr>
                  <td class="mono" style="color:var(--text-3)">#${idx + 1}</td>
                  <td><strong class="mono" style="font-size:12.5px">${esc(v.fileVersion || "—")}</strong> ${labelBadge}</td>
                  <td class="mono nowrap" style="color:var(--text-2)">${esc(v.date)}</td>
                  <td class="mono nowrap" style="color:var(--text-3);font-size:11.5px">
                    <span class="hash-cell" title="${esc(v.hash)}">
                      <span>${esc(v.hash.length > 12 ? v.hash.slice(0, 12) + "…" : v.hash)}</span>
                      <button class="hash-copy" data-copy-hash="${esc(v.hash)}" title="Копировать полный хэш"><svg class="ic-sm" style="width:12px;height:12px"><use href="#i-copy"/></svg></button>
                    </span>
                  </td>
                  <td>${isAct ? `<span class="badge badge-live">АКТИВНА</span>` : v.isInstalled ? `<span class="badge badge-accent">НА ПК</span>` : `<span style="color:var(--text-3);font-size:11px">Доступна</span>`}</td>
                  <td style="text-align:right">
                    ${isAct ? `<button class="btn btn-sm btn-ok" data-v-play><svg class="ic-sm"><use href="#i-play"/></svg>Запуск</button>`
                      : v.isInstalled ? `<button class="btn btn-sm btn-primary" data-v-act="${esc(v.hash)}" data-v-src="aether">Выбрать</button>`
                      : `<button class="btn btn-sm btn-primary" data-v-dl="${esc(v.hash)}"><svg class="ic-sm"><use href="#i-dl"/></svg>Скачать</button>`}
                  </td>
                </tr>`;
              }).join("")}
            </tbody>
          </table>
        </div>
        ${filtered.length > visible.length ? `<div style="margin-top:10px;text-align:center"><button class="btn btn-sm" id="ver-more">Показать ещё (${filtered.length - visible.length})</button></div>` : ""}`}
      </div>`;

    root.querySelector("#ver-refresh").onclick = () => A().refreshVersions(true);
    root.querySelector("#ver-repair").onclick = async () => {
      const r = await A().invoke("versions.repair");
      A().toast((r.actions || []).join(" · "), r.ok ? "ok" : "err");
      A().refreshVersions(false);
    };
    root.querySelector("#ver-block-inst").onchange = async (e) => {
      const r = await A().invoke("versions.installerBlock", { block: e.target.checked });
      state.installerBlocked = !!r.blocked;
      A().toast(r.blocked ? "Автообновление Roblox заблокировано" : "Автообновление Roblox разрешено", "ok");
    };
    const dlPast = root.querySelector("#ver-dl-past");
    if (dlPast && pastBuild) dlPast.onclick = () => A().invoke("versions.download", { hash: pastBuild.hash, activate: true });
    const delAll = root.querySelector("#ver-del-all");
    if (delAll) delAll.onclick = async () => {
      const r = await A().invoke("versions.deleteAll");
      cfg.activeVersionHash = "";
      A().toast(r.message || "Все версии удалены", "ok");
      await A().refreshVersions(false);
    };
    root.querySelector("#ver-open-vault").onclick = () => A().invoke("system.openPath", { path: "versions" });
    const pa = root.querySelector("#ver-play-act"); if (pa) pa.onclick = () => A().launchRoblox();
    root.querySelector("#ver-pin").onchange = (e) => { cfg.pinActiveVersion = e.target.checked; A().saveConfig(); A().updateTitlebar(); };
    root.querySelector("#ver-mirror").onchange = (e) => { cfg.cdnMirror = e.target.value; A().saveConfig(); };
    root.querySelector("#ver-threads").onchange = (e) => { cfg.downloadThreads = parseInt(e.target.value, 10); A().saveConfig(); };
    root.querySelector("#ver-ping").onclick = async () => { A().toast("Пингуем зеркала CDN...", "info"); state.mirrors = await A().invoke("versions.pingMirrors"); A().renderView(); };
    root.querySelector("#ver-dl-custom").onclick = () => {
      const h = root.querySelector("#ver-custom-hash").value.trim();
      if (!h) return A().toast("Введите хеш вида version-...", "warn");
      A().invoke("versions.download", { hash: h, activate: true });
    };
    root.querySelectorAll("[data-vf]").forEach(b => b.onclick = () => { state.versionFilter = b.dataset.vf; A().renderView(); });
    root.querySelector("#ver-branch").onchange = (e) => { state.versionBranch = e.target.value; A().renderView(); };
    let verSearchTimer = null;
    root.querySelector("#ver-search").oninput = (e) => {
      state.versionSearch = e.target.value;
      clearTimeout(verSearchTimer);
      verSearchTimer = setTimeout(() => A().renderView(), 140);
    };
    const more = root.querySelector("#ver-more"); if (more) more.onclick = () => { state.versionPageLimit += 150; A().renderView(); };
    root.querySelectorAll("[data-v-dl]").forEach(b => b.onclick = () => A().invoke("versions.download", { hash: b.dataset.vDl, activate: true }));
    root.querySelectorAll("[data-v-clrpart]").forEach(b => b.onclick = async () => {
      await A().invoke("versions.clearPartial", { hash: b.dataset.vClrpart });
      A().toast("Кэш недокачанной версии очищен", "info");
      A().refreshVersions(false);
    });
    root.querySelectorAll("[data-v-play]").forEach(b => b.onclick = () => A().launchRoblox());
    root.querySelectorAll("[data-v-act]").forEach(b => b.onclick = async () => {
      const r = await A().invoke("versions.setActive", { hash: b.dataset.vAct, source: b.dataset.vSrc });
      if (r.ok) {
        cfg.activeVersionHash = b.dataset.vAct; cfg.activeVersionSource = "roblox"; cfg.pinActiveVersion = true;
        state.systemRegisteredHash = r.systemRegisteredHash || b.dataset.vAct;
        A().toast(r.message || `Системный Roblox переключён на ${b.dataset.vAct}`, "ok");
        await A().refreshVersions(false);
      } else { A().toast(r.message || "Не удалось переключить версию", "err"); }
    });
    root.querySelectorAll("[data-v-del]").forEach(b => b.onclick = async () => {
      const r = await A().invoke("versions.delete", { hash: b.dataset.vDel, source: b.dataset.vSrc });
      A().toast(r.message, r.ok ? "ok" : "err"); A().refreshVersions(false);
    });
    root.querySelectorAll("[data-copy-hash]").forEach(b => b.onclick = (e) => {
      e.stopPropagation();
      navigator.clipboard.writeText(b.dataset.copyHash);
      A().toast("Полный хэш скопирован", "ok");
    });
  }

  // 3. MY PC INSPECTOR & DEEP VARIATIVE OPTIMIZER
  function pc(root) {
    const { state, fmtBytes } = A();
    const opt = state.config.optimizer, ff = state.config.fFlags.presets, sp = state.specs || {}, eco = state.ecosystem, cache = state.cacheInfo;
    const cores = Math.min(32, sp.logicalCores || 8);
    const hz = Math.max(60, sp.monitorRefreshHz || 60);
    const mask = BigInt(opt.affinityMask || 0);
    const texLabels = ["Авто", "Минимум", "Низкое", "Среднее", "Высокое"];
    const profiles = [
      { id: "weak_laptop", name: "Слабый ноутбук / iGPU", desc: "4–8 ГБ ОЗУ · сон лаунчера, прозрачность выкл, Wi-Fi Max Perf, безопасные FFlags" },
      { id: "balanced", name: "Баланс", desc: `${hz} FPS под монитор, чистая графика без нагрева и фризов` },
      { id: "potato", name: "Максимум FPS", desc: "High Priority, парковка ядер выкл (нагрев/батарея), Voxel, 0x MSAA" },
      { id: "esports", name: "Низкая задержка", desc: `${hz >= 120 ? hz - 3 : hz} FPS, 0.5ms таймер, минимум input lag` },
      { id: "quiet", name: "Тихий / Батарея", desc: "До 60 FPS, тихие вентиляторы и экономия заряда" }
    ];

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-cpu"/></svg>Мой ПК и Оптимизация</div>
          <div class="page-sub">Инспектор железа, дисков, установленных лаунчеров и тонкая настройка производительности Roblox</div>
        </div>
        <div class="page-actions">
          <button class="btn btn-sm" id="pc-rescan"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить скан</button>
          <button class="btn btn-primary" id="pc-apply-all"><svg class="ic-sm"><use href="#i-check"/></svg>Применить всё</button>
        </div>
      </div>

      <div class="seg-bar">
        <button class="seg-btn ${state.pcSubTab === "boost" ? "active" : ""}" data-pcsub="boost">Пресеты и Система</button>
        <button class="seg-btn ${state.pcSubTab === "inspect" ? "active" : ""}" data-pcsub="inspect">Что установлено на ПК</button>
      </div>

      ${state.pcSubTab === "inspect" ? `
      <div class="card accent-frame">
        <div class="grid-4">
          <div><div class="label">Процессор</div><div class="mono" style="margin-top:4px;font-size:12px">${esc(sp.cpuName || "—")}</div><div class="set-sub">${sp.physicalCores || 0} ядер / ${sp.logicalCores || 0} потоков</div></div>
          <div><div class="label">Видеокарта</div><div class="mono" style="margin-top:4px;font-size:12px">${esc(sp.gpuName || "—")}</div><div class="set-sub">${sp.gpuVramMb ? Math.round(sp.gpuVramMb/1024) + " GB VRAM" : "GPU"}</div></div>
          <div><div class="label">Память RAM</div><div class="mono" style="margin-top:4px;font-size:12px">${Math.round((sp.totalRamMb||0)/1024)} GB</div><div class="set-sub">Свободно: ${Math.round((sp.availableRamMb||0)/1024)} GB</div></div>
          <div><div class="label">Дисплей и Питание</div><div class="mono" style="margin-top:4px;font-size:12px">${esc(sp.monitorResolution || "")} @ ${sp.monitorRefreshHz || 60}Hz</div><div class="set-sub">${esc(sp.activePowerPlan || "Balanced")}</div></div>
        </div>
      </div>

      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-versions"/></svg>Установленные клиенты и лаунчеры Roblox</div>
            <span class="badge">${(eco?.launchers || []).filter(l => l.installed).length} найдено</span>
          </div>
          <div class="stack">
            ${(eco?.launchers || []).map(l => `
              <div class="flex-between" style="padding:9px 11px;border-radius:10px;border:1px solid ${l.installed ? "var(--border-strong)" : "var(--border)"};background:var(--bg-elev);opacity:${l.installed ? "1" : "0.52"}">
                <div style="min-width:0">
                  <div class="flex-row" style="gap:6px">
                    <strong>${esc(l.name)}</strong>
                    <span class="badge ${l.installed ? "badge-live" : ""}">${l.installed ? "УСТАНОВЛЕН" : "НЕТ"}</span>
                    ${l.hasFFlags ? `<span class="badge badge-accent">FFlags</span>` : ""}
                  </div>
                  ${l.installed ? `<div class="mono" style="font-size:10.5px;color:var(--text-3)">${fmtBytes(l.sizeBytes)} · Версий: ${l.versionCount}${l.modFileCount ? ` · Модов: ${l.modFileCount}` : ""}</div>` : ""}
                </div>
                <div class="flex-row" style="gap:5px">
                  ${l.canImport ? `<button class="btn btn-sm btn-primary" data-imp-ext="${esc(l.name)}">Импорт</button>` : ""}
                  ${l.installed ? `<button class="btn btn-sm" data-open-abs="${esc(l.path)}"><svg class="ic-sm"><use href="#i-folder"/></svg></button>` : ""}
                </div>
              </div>`).join("") || `<div class="card-desc">Сканируем установленные лаунчеры...</div>`}
          </div>
        </div>

        <div class="stack">
          <div class="card">
            <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-disk"/></svg>Диски на компьютере</div></div>
            <div class="stack">
              ${(eco?.drives || []).map(d => `
                <div>
                  <div class="flex-between" style="font-size:12px;margin-bottom:4px">
                    <strong>${esc(d.name)} <span style="color:var(--text-3);font-weight:500">${esc(d.label)} (${esc(d.format)})</span></strong>
                    <span class="mono" style="font-size:11px">Свободно ${fmtBytes(d.freeBytes)} / ${fmtBytes(d.totalBytes)}</span>
                  </div>
                  <div class="meter-bar"><div class="meter-fill ${d.usedPct > 88 ? "err" : d.usedPct > 72 ? "warn" : ""}" style="width:${d.usedPct}%"></div></div>
                </div>`).join("")}
            </div>
          </div>

          <div class="card">
            <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-shield"/></svg>Инспектор активного Roblox</div></div>
            ${eco?.activeInspect ? `
              <div class="set-row"><span class="set-sub">Билд / Exe</span><span class="mono">${esc(eco.activeInspect.exeVersion || "—")} (${esc(eco.activeInspect.hash)})</span></div>
              <div class="set-row"><span class="set-sub">Размер клиента</span><span class="mono">${fmtBytes(eco.activeInspect.sizeBytes)}</span></div>
              <div class="set-row"><span class="set-sub">Записано FastFlags на диске</span><span class="badge badge-accent">${eco.activeInspect.activeFlags} флагов</span></div>
              <div class="set-row"><span class="set-sub">Шрифты (Windows / Кастомные)</span><span class="mono">${eco.activeInspect.winFontCount} в системе · ${eco.activeInspect.customFonts} в Roblox</span></div>
            ` : `<div class="card-desc">Нет активной версии</div>`}
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-bolt"/></svg>Запущенные процессы Roblox (${(eco?.processes || []).length})</div>
          <button class="btn btn-sm" id="pc-proc-ref"><svg class="ic-sm"><use href="#i-refresh"/></svg>Обновить</button>
        </div>
        ${(eco?.processes || []).length ? `
        <div class="tbl-wrap" style="max-height:200px">
          <table class="tbl">
            <thead><tr><th>Процесс</th><th>PID</th><th>RAM</th><th>Потоки</th><th>Приоритет</th><th>Старт</th><th style="text-align:right">Управление</th></tr></thead>
            <tbody>
              ${eco.processes.map(pr => `<tr>
                <td><strong>${esc(pr.name)}</strong></td>
                <td class="mono">${pr.pid}</td>
                <td class="mono">${pr.ramMb} MB</td>
                <td class="mono">${pr.threads}</td>
                <td><span class="badge">${esc(pr.priority)}</span></td>
                <td class="mono">${esc(pr.started)}</td>
                <td style="text-align:right">
                  <button class="btn btn-sm btn-ok" data-proc-act="boost" data-pid="${pr.pid}">Boost</button>
                  <button class="btn btn-sm btn-danger" data-proc-act="kill" data-pid="${pr.pid}">Kill</button>
                </td>
              </tr>`).join("")}
            </tbody>
          </table>
        </div>` : `<div class="card-desc">Сейчас процессы Roblox не запущены.</div>`}
      </div>` : (() => {
        const boostOn = !!(state.telemetry?.boostActive || (state.telemetry?.isRunning && opt.enabled));
        const sh = state.shaderCache;
        const dns = state.dnsBench || [];
        const profNames = { none: "Без буста", weak_laptop: "Слабый ноутбук / iGPU", quiet: "Тихий / Батарея", potato: "Максимум FPS", esports: "Низкая задержка", balanced: "Баланс", ultra: "Максимум графики" };
        const grouped = {};
        (state.config.history || []).forEach(h => {
          if (!h.avgPingMs && !h.avgRamMb && !h.avgCpuPct && !h.avgFps) return;
          const pk = h.optimizerProfile || "balanced";
          if (!grouped[pk]) grouped[pk] = { count: 0, fps: 0, low1: 0, fpsN: 0, ping: 0, p95: 0, jitter: 0, maxPing: 0, pingN: 0, ram: 0, ramN: 0, cpu: 0, cpuN: 0 };
          grouped[pk].count++;
          if (h.avgFps > 0) { grouped[pk].fps += h.avgFps; grouped[pk].low1 += (h.low1Fps || 0); grouped[pk].fpsN++; }
          if (h.avgPingMs > 0) {
            grouped[pk].ping += h.avgPingMs;
            grouped[pk].p95 += (h.p95PingMs || h.avgPingMs);
            grouped[pk].jitter += (h.jitterMs || Math.max(0, (h.p95PingMs || h.avgPingMs) - h.avgPingMs));
            grouped[pk].maxPing = Math.max(grouped[pk].maxPing, h.maxPingMs || h.p95PingMs || h.avgPingMs);
            grouped[pk].pingN++;
          }
          if (h.avgRamMb > 0) { grouped[pk].ram += h.avgRamMb; grouped[pk].ramN++; }
          if (h.avgCpuPct > 0) { grouped[pk].cpu += h.avgCpuPct; grouped[pk].cpuN++; }
        });
        const compRows = Object.entries(grouped).map(([k, g]) => ({
          name: profNames[k] || k,
          count: g.count,
          fps: g.fpsN > 0 ? Math.round(g.fps / g.fpsN) : 0,
          low1: g.fpsN > 0 ? Math.round(g.low1 / g.fpsN) : 0,
          ping: g.pingN > 0 ? Math.round(g.ping / g.pingN) : 0,
          jitter: g.pingN > 0 ? Math.round(g.jitter / g.pingN) : 0,
          maxPing: g.maxPing,
          ram: g.ramN > 0 ? Math.round(g.ram / g.ramN) : 0,
          cpu: g.cpuN > 0 ? Math.round(g.cpu / g.cpuN) : 0
        }));
        const pauseAppsList = ["Discord", "Spotify", "OneDrive", "Steam", "Telegram"];
        const activePauseApps = new Set((opt.sessionPauseApps || []).map(x => String(x).toLowerCase()));
        const snaps = state.sysBackups || [];
        const isAdm = !!state.sysIsAdmin;
        const curDnsStr = (state.sysCurrentDns || []).length ? state.sysCurrentDns.join(", ") : "Авто (DHCP)";
        return `
      <!-- 0. Snapshots & Rollback Bar -->
      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-shield"/></svg>Снапшоты и безопасный откат <span class="badge">${snaps.length} сохр.</span></div>
          <span class="badge ${isAdm ? "badge-live" : "badge-warn"}">${isAdm ? "Администратор" : "Обычные права"}</span>
        </div>
        <div class="flex-row" style="gap:8px;flex-wrap:wrap;align-items:center">
          <select class="select" id="opt-snap-sel" style="flex:1;min-width:210px;max-width:100%">
            ${snaps.length ? snaps.map(sn => `<option value="${esc(sn.id)}">${esc(sn.createdAt)} · ${esc(sn.label)}${sn.powerPlanName ? ` (${esc(sn.powerPlanName)})` : ""}</option>`).join("") : `<option value="">Снапшотов пока нет — создадутся автоматически перед применением</option>`}
          </select>
          <button class="btn btn-sm" id="opt-snap-create">Снапшот</button>
          <button class="btn btn-sm btn-primary" id="opt-snap-rollback" ${snaps.length ? "" : "disabled"}>Откатить</button>
          <button class="btn btn-sm" id="opt-win-defaults">Восстановить Windows</button>
          <button class="btn btn-sm" id="opt-win-rp" title="Требуются права администратора">Точка восстановления</button>
        </div>
      </div>

      <!-- 1. Smart Auto Game Mode -->
      <div class="card accent-frame">
        <div class="card-head">
          <div class="card-title">
            <svg class="ic"><use href="#i-bolt"/></svg>Автоматический Game Mode
            <span class="badge ${boostOn ? "badge-live" : ""}" id="gm-status-badge">${boostOn ? "Буст активен" : "Ожидание Roblox"}</span>
          </div>
          <div class="flex-row" style="gap:8px">
            <button class="btn btn-sm btn-ok" id="pc-auto-magic">Подобрать под мой ПК</button>
            <label class="switch"><input type="checkbox" id="opt-en" ${opt.enabled ? "checked" : ""}><span></span></label>
          </div>
        </div>
        <div class="card-desc" style="margin-bottom:10px">Перед применением любого профиля автоматически создаётся снапшот. После закрытия всех окон Roblox схема питания, таймер и приоритеты возвращаются обратно.</div>
        <div class="grid-3" style="grid-template-columns:repeat(auto-fill,minmax(168px,1fr));margin-bottom:12px">
          ${profiles.map(p => `
            <div class="opt-card ${opt.profile === p.id ? "selected" : ""}" data-opt-prof="${p.id}">
              <div class="flex-between"><strong style="font-size:12.5px">${p.name}</strong>${sp.recommendedProfile === p.id ? `<span class="badge badge-live">REC</span>` : ""}</div>
              <div class="card-desc" style="font-size:11px">${p.desc}</div>
            </div>`).join("")}
        </div>
        <div class="grid-2" style="gap:0 20px">
          <div>
            <div class="set-row">
              <div><div class="set-name">Приоритет RobloxPlayerBeta <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Без перезагрузки · повышается при запуске</div></div>
              <select class="select" id="opt-prio">${[["Normal","Обычный"],["AboveNormal","Выше среднего"],["High","Высокий (High)"]].map(([v,l]) => `<option value="${v}" ${opt.processPriority === v ? "selected" : ""}>${l}</option>`).join("")}</select>
            </div>
            <div class="set-row">
              <div><div class="set-name">Таймер Windows 0.5ms <span class="badge badge-warn">Средний</span></div><div class="set-sub">Без перезагрузки · выше расход батареи на ноутбуках</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="timerResolution05Ms" ${opt.timerResolution05Ms ? "checked" : ""}><span></span></label>
            </div>
          </div>
          <div>
            <div class="set-row">
              <div><div class="set-name">Питание High / Ultimate <span class="badge badge-warn">Средний</span></div><div class="set-sub">Без перезагрузки · авто-возврат схемы после игры</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="switchPowerPlan" ${opt.switchPowerPlan ? "checked" : ""}><span></span></label>
            </div>
            <div class="set-row">
              <div><div class="set-name">Усыплять лаунчер во время игры <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Паузит CSS-анимации, прячет в трей и усыпляет WebView2 (~0% CPU/GPU)</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="sleepLauncherInGame" ${opt.sleepLauncherInGame ? "checked" : ""}><span></span></label>
            </div>
            <div class="set-row">
              <div><div class="set-name">Понижать приоритет браузеров <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Без перезагрузки · Chrome/Edge/Opera → BelowNormal</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="lowerBrowserPriority" ${opt.lowerBrowserPriority ? "checked" : ""}><span></span></label>
            </div>
          </div>
        </div>
        <div class="set-row" style="margin-top:8px;padding-top:8px;border-top:1px solid var(--border)">
          <div><div class="set-name">Режим игровой сессии (притормаживать на матч)</div><div class="set-sub">Понижает приоритет выбранных фоновых программ и возвращает после выхода</div></div>
          <div class="flex-row" style="gap:6px;flex-wrap:wrap">
            ${pauseAppsList.map(app => `<button class="btn btn-sm ${activePauseApps.has(app.toLowerCase()) ? "btn-primary" : ""}" data-pause-app="${app}">${app}</button>`).join("")}
          </div>
        </div>
      </div>

      <!-- 1.5 Dedicated RAM Auto-Cleaner & Multi-Roblox Anti-Lag -->
      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-cpu"/></svg>ОЗУ и защита ПК при мульти-окнах</div>
          <div class="flex-row" style="gap:6px;flex-wrap:wrap">
            ${opt.totalFreedRamMb > 0 ? `<span class="badge badge-live">Всего освобождено: ${Math.round(opt.totalFreedRamMb)} МБ</span>` : ""}
            <button class="btn btn-sm btn-primary" id="opt-trim-ram-card">Очистить ОЗУ сейчас</button>
          </div>
        </div>
        <div class="grid-2" style="gap:0 20px">
          <div>
            <div class="set-row">
              <div><div class="set-name">Авто-очиститель ОЗУ у Roblox <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Подрезает лишний Working Set у запущенных окон по таймеру</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="autoRamCleanEnabled" ${opt.autoRamCleanEnabled !== false ? "checked" : ""}><span></span></label>
            </div>
            <div class="set-row">
              <div><div class="set-name">Интервал и порог ОЗУ</div><div class="set-sub">Не чистит зря, пока памяти достаточно</div></div>
              <div class="flex-row" style="gap:6px">
                <select class="select" id="opt-ram-int">${[[30,"30 сек"],[60,"1 мин"],[120,"2 мин"],[300,"5 мин"]].map(([v,l]) => `<option value="${v}" ${(opt.autoRamCleanIntervalSec || 60) === v ? "selected" : ""}>${l}</option>`).join("")}</select>
                <select class="select" id="opt-ram-thr">${[[0,"Всегда"],[65,"≥ 65%"],[75,"≥ 75%"],[85,"≥ 85%"]].map(([v,l]) => `<option value="${v}" ${(opt.autoRamCleanThresholdPct ?? 75) === v ? "selected" : ""}>${l}</option>`).join("")}</select>
              </div>
            </div>
            <div class="set-row">
              <div><div class="set-name">Не трогать активное окно игры</div><div class="set-sub">Чистит только фоновые окна без микрофризов в текущей игре</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="skipFocusedRamTrim" ${opt.skipFocusedRamTrim !== false ? "checked" : ""}><span></span></label>
            </div>
          </div>
          <div>
            <div class="set-row">
              <div><div class="set-name">Защита от лагов при мульти-окнах <span class="badge badge-live">Анти-фриз</span></div><div class="set-sub">Не даёт 2+ окнам Roblox захватить High приоритет и подвесить ПК</div></div>
              <label class="switch sm"><input type="checkbox" data-opt-b="multiRobloxAntiLagEnabled" ${opt.multiRobloxAntiLagEnabled !== false ? "checked" : ""}><span></span></label>
            </div>
            <div class="set-row">
              <div><div class="set-name">Приоритет фоновых окон Roblox</div><div class="set-sub">Активное окно — AboveNormal, остальные автоматически ниже</div></div>
              <select class="select" id="opt-multi-bgprio">${[["BelowNormal","Ниже среднего"],["Idle","Минимум (Idle)"]].map(([v,l]) => `<option value="${v}" ${(opt.multiRobloxBgPriority || "BelowNormal") === v ? "selected" : ""}>${l}</option>`).join("")}</select>
            </div>
          </div>
        </div>
      </div>

      <!-- 2. Windows, GPU, MMCSS & Weak Laptop -->
      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-cpu"/></svg>Windows, iGPU и MMCSS</div>
            <button class="btn btn-sm" id="opt-reset-compat" title="Удалить записи из AppCompatFlags и UserGpuPreferences">Откатить</button>
          </div>
          <div class="set-row"><div><div class="set-name">Отключить Fullscreen Optimizations <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Нужен перезапуск игры · привязывается к выбранной версии</div></div><label class="switch sm"><input type="checkbox" data-opt-b="disableFullscreenOptimizations" ${opt.disableFullscreenOptimizations ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Оптимизации для оконных игр <span class="badge badge-live">Безопасно</span></div><div class="set-sub">SwapEffectUpgradeEnable (Win 11) · откат по кнопке «Откатить»</div></div><label class="switch sm"><input type="checkbox" data-opt-b="windowedGameOptimizations" ${opt.windowedGameOptimizations ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">High-DPI Scaling Override <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Нужен перезапуск игры · чёткий рендер без мыла</div></div><label class="switch sm"><input type="checkbox" data-opt-b="highDpiOverride" ${opt.highDpiOverride !== false ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Дискретная GPU (High-Performance) <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Авто-перепривязка при обновлении версии Roblox</div></div><label class="switch sm"><input type="checkbox" data-opt-b="highPerfGpuRegistry" ${opt.highPerfGpuRegistry ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Отключить Xbox Game DVR <span class="badge badge-live">Безопасно</span></div><div class="set-sub">Без перезагрузки · убирает фоновый захват экрана</div></div><label class="switch sm"><input type="checkbox" data-opt-b="disableGameDvr" ${opt.disableGameDvr ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Отключить прозрачность Windows <span class="badge badge-live">iGPU</span></div><div class="set-sub">Снижает нагрузку DWM на слабых ноутбуках</div></div><label class="switch sm"><input type="checkbox" id="opt-weak-transp" ${opt.disableWinTransparency ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Парковка ядер CPU выкл <span class="badge badge-warn">Нагрев/Батарея</span></div><div class="set-sub">Рекомендуется только для «Максимум FPS» от сети</div></div><label class="switch sm"><input type="checkbox" id="opt-core-park" ${opt.disableCoreParking ? "checked" : ""}><span></span></label></div>
          <div class="set-row">
            <div><div class="set-name">MMCSS Games High + NetworkThrottling <span class="badge badge-warn">Админ</span></div><div class="set-sub">GPU Priority=8, Priority=6, SystemResponsiveness=10</div></div>
            <button class="btn btn-sm" id="opt-mmcss-apply">Применить</button>
          </div>
          <div class="set-row">
            <div><div class="set-name">Очистка Working Set (RAM) <span class="badge badge-live">Вручную</span></div><div class="set-sub">Без фонового тримминга во время игры — только по клику</div></div>
            <button class="btn btn-sm" id="opt-trim-ram-now">Сжать RAM</button>
          </div>
        </div>

        <div class="stack">
          <div class="card">
            <div class="card-head">
              <div class="card-title"><svg class="ic"><use href="#i-trash"/></svg>Глубокая очистка кэша шейдеров GPU</div>
              <span class="badge badge-accent" id="sh-total">${sh ? fmtBytes(sh.totalBytes) : "Сканирование..."}</span>
            </div>
            <div class="stack" style="gap:4px;margin-bottom:10px">
              ${(sh?.items || []).filter(i => i.bytes > 0).map(c => `<div class="flex-between" style="font-size:11.5px"><span style="color:var(--text-2)">${esc(c.name)}</span><span class="mono">${fmtBytes(c.bytes)}</span></div>`).join("") || `<div class="set-sub">DirectX (D3DSCache), NVIDIA DXCache/GLCache, AMD DxCache</div>`}
            </div>
            <div class="flex-row" style="gap:7px">
              <button class="btn btn-primary btn-sm" style="flex:1" id="opt-clean-shaders"><svg class="ic-sm"><use href="#i-trash"/></svg>Очистить шейдеры GPU</button>
              <button class="btn btn-sm" id="opt-clean-cache" title="Обычный HTTP-кэш Roblox (${cache ? fmtBytes(cache.totalBytes) : "—"})">Кэш Roblox (${cache ? fmtBytes(cache.totalBytes) : "—"})</button>
            </div>
          </div>

          <div class="card">
            <div class="card-head">
              <div class="card-title"><svg class="ic"><use href="#i-cpu"/></svg>Ядра CPU (Affinity) <span class="badge badge-warn">Средний</span></div>
              <label class="switch sm"><input type="checkbox" id="opt-aff-en" ${opt.customAffinity ? "checked" : ""}><span></span></label>
            </div>
            <div class="flex-row" style="margin-bottom:8px;gap:6px">
              <button class="btn btn-sm" id="aff-all">Все</button>
              <button class="btn btn-sm" id="aff-no0">Без Core 0</button>
              <button class="btn btn-sm" id="aff-even">Чётные</button>
            </div>
            <div class="core-grid">
              ${Array.from({ length: cores }, (_, i) => {
                const on = opt.customAffinity ? ((mask & (1n << BigInt(i))) !== 0n) : true;
                return `<div class="core-cell ${on ? "on" : ""}" data-core="${i}">C${i}</div>`;
              }).join("")}
            </div>
          </div>
        </div>
      </div>

      <!-- 3. Ping, Wi-Fi, QoS & Safe DNS -->
      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-globe"/></svg>Пинг, Wi-Fi и сеть (без поломки VPN)</div>
            <span class="mono" style="font-size:10.5px;color:var(--text-3)">${esc(curDnsStr)}</span>
          </div>
          <div class="set-row"><div><div class="set-name">Wi-Fi: Максимальная производительность <span class="badge badge-live">Ноутбук</span></div><div class="set-sub">Убирает лаги энергосбережения Wi-Fi в схеме питания</div></div><label class="switch sm"><input type="checkbox" id="opt-wifi-max" ${opt.wifiMaxPerf ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Пауза фонового скана Wi-Fi на матч <span class="badge badge-live">Сессия</span></div><div class="set-sub">Через wlanapi.dll с авто-возвратом после выхода из Roblox</div></div><label class="switch sm"><input type="checkbox" data-opt-b="wifiDisableBgScan" ${opt.wifiDisableBgScan ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Политика QoS DSCP 46 для Roblox <span class="badge badge-warn">Админ</span></div><div class="set-sub">Приоритет трафика RobloxPlayerBeta.exe без вмешательства в VPN</div></div><label class="switch sm"><input type="checkbox" id="opt-qos-dscp" ${opt.robloxQosDscp46 ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Отключить Delivery Optimization P2P <span class="badge badge-warn">Админ</span></div><div class="set-sub">Windows не раздаёт обновления другим ПК во время игры</div></div><label class="switch sm"><input type="checkbox" id="opt-do-p2p" ${opt.disableDeliveryOptP2p ? "checked" : ""}><span></span></label></div>
          <div class="flex-row" style="gap:6px;flex-wrap:wrap;margin:10px 0 8px">
            ${[["auto","DNS Авто"],["cloudflare","Cloudflare 1.1.1.1"],["google","Google 8.8.8.8"],["quad9","Quad9 9.9.9.9"]].map(([k,l]) => `<button class="btn btn-sm" data-dns-set="${k}">${l}</button>`).join("")}
          </div>
          <div class="flex-row" style="gap:7px;flex-wrap:wrap">
            <button class="btn btn-sm" id="opt-flush-dns"><svg class="ic-sm"><use href="#i-refresh"/></svg>Сбросить кэш DNS</button>
            <button class="btn btn-sm" id="opt-tcp-apply" title="Опционально, только вручную">TCPNoDelay (вручную)</button>
            <button class="btn btn-sm" id="opt-tcp-reset">Сбросить TCP</button>
          </div>
        </div>

        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-globe"/></svg>Тест DNS (до www.roblox.com)</div>
            <button class="btn btn-sm btn-primary" id="opt-dns-bench"><svg class="ic-sm"><use href="#i-bolt"/></svg>Проверить лучший DNS</button>
          </div>
          ${dns.length ? `
            <div class="tbl-wrap" style="max-height:170px">
              <table class="tbl">
                <thead><tr><th>DNS-сервер</th><th>Адрес</th><th style="text-align:right">Задержка</th></tr></thead>
                <tbody>
                  ${dns.map(d => `<tr style="${d.fastest ? "background:rgba(var(--accent-rgb),0.09)" : ""}">
                    <td><strong>${esc(d.name)}</strong> ${d.fastest ? `<span class="badge badge-live">ЛУЧШИЙ</span>` : ""}</td>
                    <td class="mono nowrap" style="color:var(--text-3)">${esc(d.ip)}</td>
                    <td class="mono nowrap" style="text-align:right;color:${d.pingMs > 0 && d.pingMs < 40 ? "var(--ok)" : d.pingMs > 0 && d.pingMs < 100 ? "var(--warn)" : "var(--err)"}">${d.pingMs > 0 ? d.pingMs + " ms" : "TIMEOUT"}</td>
                  </tr>`).join("")}
                </tbody>
              </table>
            </div>` : `<div class="card-desc">Замеряет реальную задержку DNS-запросов до <code>www.roblox.com</code> через текущий DNS, Cloudflare (1.1.1.1), Google (8.8.8.8) и Quad9 (9.9.9.9).</div>`}
        </div>
      </div>

      <!-- 4. Honest Optimization Effect (Before / After) -->
      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Эффект оптимизации (До / После)</div>
          <div class="flex-row" style="gap:6px;flex-wrap:wrap">
            ${opt.lastFreedRamMb > 0 ? `<span class="badge badge-live">Освобождено ОЗУ: ${opt.lastFreedRamMb} МБ</span>` : ""}
            <span class="badge">${snaps.length ? `Снапшот: ${esc(snaps[0].label)}` : "Нет снапшота"}</span>
          </div>
        </div>
        ${compRows.length ? `
          <div class="tbl-wrap" style="max-height:200px">
            <table class="tbl">
              <thead><tr><th>Пресет</th><th>Источник</th><th>FPS / 1% Low</th><th>Пинг</th><th>Джиттер / Макс</th><th>RAM Roblox</th><th style="text-align:right">CPU</th></tr></thead>
              <tbody>
                ${compRows.map(r => `<tr>
                  <td><strong>${esc(r.name)}</strong> <span class="set-sub">(${r.count})</span></td>
                  <td><span class="badge badge-live">Сессия</span></td>
                  <td class="mono">${r.fps > 0 ? `${r.fps}${r.low1 > 0 ? ` / ${r.low1}` : ""}` : "—"}</td>
                  <td class="mono" style="color:${r.ping > 0 && r.ping < 80 ? "var(--ok)" : "var(--text-2)"};font-weight:700">${r.ping > 0 ? r.ping + " ms" : "—"}</td>
                  <td class="mono">${r.maxPing > 0 ? `±${r.jitter} / ${r.maxPing} ms` : "—"}</td>
                  <td class="mono">${r.ram > 0 ? r.ram + " МБ" : "—"}</td>
                  <td class="mono" style="text-align:right">${r.cpu > 0 ? r.cpu + "%" : "—"}</td>
                </tr>`).join("")}
              </tbody>
            </table>
          </div>` : `<div class="card-desc">Сравнение появится автоматически после завершённых игровых сессий в Roblox — лаунчер покажет FPS / 1% Low, пинг, джиттер, освобождённую ОЗУ и активный снапшот.</div>`}
      </div>`;
      })()}`;

    root.querySelectorAll("[data-pcsub]").forEach(b => b.onclick = () => { state.pcSubTab = b.dataset.pcsub; A().renderView(); });
    root.querySelector("#pc-rescan").onclick = async () => {
      state.specs = await A().invoke("optimizer.scan", { force: true });
      await Promise.all([A().refreshEcosystem(), A().refreshCache()]);
      A().toast("Данные ПК обновлены", "ok");
    };
    root.querySelector("#pc-apply-all").onclick = async () => {
      await A().saveConfig(true);
      await A().invoke("fflags.apply");
      const r = await A().invoke("optimizer.applyLive");
      A().toast(`Настройки оптимизации применены (процессов: ${r.appliedProcesses})`, "ok");
    };

    if (state.pcSubTab === "inspect") {
      const pr = root.querySelector("#pc-proc-ref"); if (pr) pr.onclick = () => A().refreshEcosystem();
      root.querySelectorAll("[data-open-abs]").forEach(b => b.onclick = () => A().invoke("system.openPath", { path: b.dataset.openAbs }));
      root.querySelectorAll("[data-imp-ext]").forEach(b => b.onclick = async () => {
        const r = await A().invoke("optimizer.importExternal", { source: b.dataset.impExt });
        if (r.ok) { state.config = r.config; A().refreshMods(); A().refreshEcosystem(); }
        A().toast(r.message, r.ok ? "ok" : "err");
      });
      root.querySelectorAll("[data-proc-act]").forEach(b => b.onclick = async () => {
        const ok = (await A().invoke("optimizer.procAction", { pid: parseInt(b.dataset.pid, 10), action: b.dataset.procAct })).ok;
        A().toast(ok ? `Выполнено (${b.dataset.procAct})` : "Не удалось выполнить", ok ? "ok" : "err");
        setTimeout(() => A().refreshEcosystem(), 400);
      });
    } else {
      const snapCreate = root.querySelector("#opt-snap-create");
      if (snapCreate) snapCreate.onclick = async () => {
        const r = await A().invoke("backup.create", { label: "Ручной снапшот" });
        state.sysBackups = r.snapshots || [];
        A().toast("Снапшот сохранён", "ok");
        A().renderView();
      };
      const snapRb = root.querySelector("#opt-snap-rollback");
      if (snapRb) snapRb.onclick = async () => {
        const id = root.querySelector("#opt-snap-sel")?.value;
        if (!id) return;
        const r = await A().invoke("backup.rollback", { id });
        state.sysBackups = r.snapshots || [];
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
        A().renderView();
      };
      const winDef = root.querySelector("#opt-win-defaults");
      if (winDef) winDef.onclick = async () => {
        const r = await A().invoke("backup.restoreDefaults");
        state.sysBackups = r.snapshots || [];
        A().toast(r.message || "Восстановлено", r.ok ? "ok" : "warn");
        A().renderView();
      };
      const winRp = root.querySelector("#opt-win-rp");
      if (winRp) winRp.onclick = async () => {
        A().toast("Создаём точку восстановления Windows...", "info");
        const r = await A().invoke("backup.createRestorePoint", { description: "Lumi Launcher Backup" });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const trimCardBtn = root.querySelector("#opt-trim-ram-card");
      if (trimCardBtn) trimCardBtn.onclick = async () => {
        const r = await A().invoke("optimizer.trimRam");
        if (r.count > 0) { opt.lastFreedRamMb = r.freedMb; opt.totalFreedRamMb = r.totalFreedMb ?? opt.totalFreedRamMb; A().renderView(); }
        A().toast(r.count > 0 ? `Освобождено ${r.freedMb} МБ у ${r.count} окон Roblox` : "Roblox сейчас не запущен", r.count > 0 ? "ok" : "info");
      };
      const ramInt = root.querySelector("#opt-ram-int");
      if (ramInt) ramInt.onchange = (e) => { opt.autoRamCleanIntervalSec = parseInt(e.target.value, 10) || 60; A().saveConfig(true); };
      const ramThr = root.querySelector("#opt-ram-thr");
      if (ramThr) ramThr.onchange = (e) => { opt.autoRamCleanThresholdPct = parseInt(e.target.value, 10); A().saveConfig(true); };
      const bgPrio = root.querySelector("#opt-multi-bgprio");
      if (bgPrio) bgPrio.onchange = (e) => { opt.multiRobloxBgPriority = e.target.value; A().saveConfig(true); };
      const trimBtn = root.querySelector("#opt-trim-ram-now");
      if (trimBtn) trimBtn.onclick = async () => {
        const r = await A().invoke("optimizer.trimRam");
        if (r.count > 0) { opt.lastFreedRamMb = r.freedMb; A().renderView(); }
        A().toast(r.count > 0 ? `Освобождено ${r.freedMb} МБ у ${r.count} окон Roblox` : "Roblox сейчас не запущен", r.count > 0 ? "ok" : "info");
      };
      const weakTr = root.querySelector("#opt-weak-transp");
      if (weakTr) weakTr.onchange = async (e) => {
        opt.disableWinTransparency = e.target.checked;
        const r = await A().invoke("optimizer.weakVisuals", { disable: e.target.checked });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const corePark = root.querySelector("#opt-core-park");
      if (corePark) corePark.onchange = async (e) => {
        opt.disableCoreParking = e.target.checked;
        const r = await A().invoke("optimizer.coreParking", { disable: e.target.checked });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const mmcssBtn = root.querySelector("#opt-mmcss-apply");
      if (mmcssBtn) mmcssBtn.onclick = async () => {
        const r = await A().invoke("optimizer.mmcss");
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const wifiMax = root.querySelector("#opt-wifi-max");
      if (wifiMax) wifiMax.onchange = async (e) => {
        opt.wifiMaxPerf = e.target.checked;
        const r = await A().invoke("optimizer.wifiPower", { enabled: e.target.checked });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const qosDscp = root.querySelector("#opt-qos-dscp");
      if (qosDscp) qosDscp.onchange = async (e) => {
        opt.robloxQosDscp46 = e.target.checked;
        const r = await A().invoke("optimizer.qos", { enabled: e.target.checked });
        if (!r.ok) { e.target.checked = !e.target.checked; opt.robloxQosDscp46 = e.target.checked; }
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const doP2p = root.querySelector("#opt-do-p2p");
      if (doP2p) doP2p.onchange = async (e) => {
        opt.disableDeliveryOptP2p = e.target.checked;
        const r = await A().invoke("optimizer.deliveryOpt", { disable: e.target.checked });
        if (!r.ok) { e.target.checked = !e.target.checked; opt.disableDeliveryOptP2p = e.target.checked; }
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      root.querySelectorAll("[data-pause-app]").forEach(b => b.onclick = () => {
        const app = b.dataset.pauseApp;
        opt.sessionPauseApps = Array.isArray(opt.sessionPauseApps) ? opt.sessionPauseApps : [];
        const idx = opt.sessionPauseApps.findIndex(x => x.toLowerCase() === app.toLowerCase());
        if (idx >= 0) opt.sessionPauseApps.splice(idx, 1); else opt.sessionPauseApps.push(app);
        A().saveConfig(true);
        A().renderView();
      });
      root.querySelectorAll("[data-dns-set]").forEach(b => b.onclick = async () => {
        const r = await A().invoke("optimizer.setDns", { preset: b.dataset.dnsSet });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
        if (r.ok) {
          const bl = await A().invoke("backup.list");
          state.sysBackups = bl.snapshots || [];
          state.sysCurrentDns = bl.currentDns || [];
          state.sysIsAdmin = !!bl.isAdmin;
          A().renderView();
        }
      });
      if (!state.sysBackupsLoaded) {
        state.sysBackupsLoaded = true;
        A().invoke("backup.list").then(bl => {
          state.sysBackups = bl.snapshots || [];
          state.sysCurrentDns = bl.currentDns || [];
          state.sysIsAdmin = !!bl.isAdmin;
          if (state.tab === "pc" && state.pcSubTab === "boost") A().renderView();
        }).catch(() => {});
      }
      root.querySelector("#pc-auto-magic").onclick = async () => {
        const r = await A().invoke("optimizer.autoProfile", { profile: "auto" });
        if (r.ok) { state.config = r.config; if (r.snapshot) state.sysBackups = [r.snapshot, ...(state.sysBackups || [])]; await A().invoke("fflags.apply"); A().renderView(); A().toast(`Подобран режим (${r.targetFps} FPS), снапшот сохранён`, "ok"); }
      };
      root.querySelectorAll("[data-opt-prof]").forEach(c => c.onclick = async () => {
        const r = await A().invoke("optimizer.autoProfile", { profile: c.dataset.optProf });
        if (r.ok) { state.config = r.config; if (r.snapshot) state.sysBackups = [r.snapshot, ...(state.sysBackups || [])]; await A().invoke("fflags.apply"); A().renderView(); A().toast(`Режим применён (${r.targetFps} FPS), снапшот сохранён`, "ok"); }
      });
      root.querySelector("#opt-en").onchange = (e) => { opt.enabled = e.target.checked; A().saveConfig(); };
      root.querySelector("#opt-prio").onchange = (e) => { opt.processPriority = e.target.value; A().saveConfig(); };
      root.querySelectorAll("[data-opt-b]").forEach(el => el.onchange = () => { opt[el.dataset.optB] = el.checked; A().saveConfig(); });

      root.querySelector("#opt-aff-en").onchange = (e) => { opt.customAffinity = e.target.checked; if (opt.customAffinity && !opt.affinityMask) opt.affinityMask = Number((1n << BigInt(cores)) - 1n); A().saveConfig(); A().renderView(); };
      root.querySelector("#aff-all").onclick = () => { opt.customAffinity = true; opt.affinityMask = Number((1n << BigInt(cores)) - 1n); A().saveConfig(); A().renderView(); };
      root.querySelector("#aff-no0").onclick = () => { opt.customAffinity = true; opt.affinityMask = Number(((1n << BigInt(cores)) - 1n) & ~1n); A().saveConfig(); A().renderView(); };
      root.querySelector("#aff-even").onclick = () => { opt.customAffinity = true; let m = 0n; for (let i = 0; i < cores; i += 2) m |= (1n << BigInt(i)); opt.affinityMask = Number(m); A().saveConfig(); A().renderView(); };
      root.querySelectorAll("[data-core]").forEach(c => c.onclick = () => {
        const bit = 1n << BigInt(parseInt(c.dataset.core, 10));
        let cur = opt.customAffinity ? BigInt(opt.affinityMask || 0) : ((1n << BigInt(cores)) - 1n);
        cur ^= bit; if (cur === 0n) return A().toast("Оставьте хотя бы 1 ядро", "warn");
        opt.customAffinity = true; opt.affinityMask = Number(cur); A().saveConfig(); A().renderView();
      });
      root.querySelector("#opt-clean-cache").onclick = async () => {
        const r = await A().invoke("optimizer.cleanCache");
        A().toast(`Очищено ${r.filesDeleted} файлов (${fmtBytes(r.freedBytes)})`, "ok"); A().refreshCache();
      };
      root.querySelector("#opt-reset-compat").onclick = async () => {
        const r = await A().invoke("optimizer.resetCompat");
        A().toast(r.message || "Сброшено", r.ok ? "ok" : "warn");
      };
      root.querySelector("#opt-clean-shaders").onclick = async () => {
        const r = await A().invoke("optimizer.cleanShaders");
        A().toast(`Шейдерный кэш очищен: освобождено ${fmtBytes(r.freedBytes)} (${r.filesDeleted} файлов)`, "ok");
        state.shaderCache = await A().invoke("optimizer.scanShaders");
        A().renderView();
      };
      root.querySelector("#opt-tcp-apply").onclick = async () => {
        const r = await A().invoke("optimizer.tcpTweaks", { reset: false });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      root.querySelector("#opt-tcp-reset").onclick = async () => {
        const r = await A().invoke("optimizer.tcpTweaks", { reset: true });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      root.querySelector("#opt-flush-dns").onclick = async () => {
        const r = await A().invoke("optimizer.flushDns");
        A().toast(r.message || "DNS сброшен", "ok");
      };
      root.querySelector("#opt-dns-bench").onclick = async () => {
        A().toast("Тестируем задержку DNS до www.roblox.com...", "info");
        const r = await A().invoke("optimizer.benchDns");
        state.dnsBench = r.dns || [];
        A().renderView();
      };
      if (!state.shaderCache) {
        A().invoke("optimizer.scanShaders").then(sc => {
          state.shaderCache = sc;
          if (state.tab === "pc" && state.pcSubTab === "boost") A().renderView();
        }).catch(() => {});
      }
    }
  }

  // 4. FASTFLAGS STUDIO (SEARCHABLE CATALOG, DIFF & BLOXSTRAP/FISHSTRAP IMPORT)
  function fflags(root) {
    const { state } = A();
    const ff = state.config.fFlags, p = ff.presets, sp = state.specs || {};
    const hz = Math.max(60, sp.monitorRefreshHz || 60);
    const cat = state.fflagCat || "all";
    const q = (state.fflagSearch || "").trim().toLowerCase();

    const DEFAULTS = {
      graySky: false, disableTextures: false, textureQuality: -1, msaaLevel: "auto",
      disableParticles: false, disableGrass: false, grassDistance: 150, disableWind: false,
      disablePostFx: false, disableFog: false, renderDistance: 0, meshLodBias: 0,
      lightingMode: "default", disablePlayerShadows: false, shadowIntensity: 100, pauseVoxelizer: false,
      renderingApi: "auto", unlockFps: true, fpsCap: 240, disableVsync: false, altEnterFullscreen: true,
      disableTelemetry: true, disableAds: true, betterDpiScaling: true, menuStyle: "default",
      compactTopBar: false, showDebugFps: false, enableMicroProfiler: false,
      mtuSize: 0, rakNetResendRtt: 0, maxPacketsScaling: 0, packetTimeoutMs: 0
    };

    const STATUS = {
      stable: { cls: "ff-st-ok", lbl: "Стабильный", tip: "Стабильно работает в актуальном клиенте Roblox" },
      restricted: { cls: "ff-st-warn", lbl: "Ограничен Roblox", tip: "Может игнорироваться allowlist'ом клиента Roblox в новых билдах" },
      exp: { cls: "ff-st-exp", lbl: "Эксперимент", tip: "Экспериментальный флаг — эффект зависит от плейса и GPU" }
    };

    const CATALOG = [
      // Графика и FPS
      { key: "graySky", cat: "gfx", type: "bool", st: "restricted", name: "Gray Sky / No Skybox", desc: "Пустое серое небо для максимального FPS", tech: "FFlagDebugSkyGray" },
      { key: "disableTextures", cat: "gfx", type: "bool", st: "restricted", name: "Отключение текстур (Potato)", desc: "Убирает детализацию материалов до минимума", tech: "FIntRenderMaxTextureSize · DFIntTextureQualityOverride" },
      { key: "textureQuality", cat: "gfx", type: "numsel", st: "restricted", name: "Качество текстур (0–3)", desc: "Принудительный уровень детализации текстур", tech: "DFIntTextureQualityOverride", opts: [[-1,"Авто"],[0,"0 — Potato"],[1,"1 — Low"],[2,"2 — Medium"],[3,"3 — Ultra"]] },
      { key: "msaaLevel", cat: "gfx", type: "sel", st: "stable", name: "Сглаживание MSAA", desc: "Убирает лесенки на краях (0x = макс FPS)", tech: "FIntDebugForceMSAASamples", opts: [["auto","Авто"],["0","0x (Выкл)"],["1","1x"],["2","2x"],["4","4x"]] },
      { key: "disableParticles", cat: "gfx", type: "bool", st: "restricted", name: "Отключить частицы", desc: "Убирает дым, искры и эффекты частиц", tech: "FFlagDebugDisableParticles" },
      { key: "disableGrass", cat: "gfx", type: "bool", st: "restricted", name: "Убрать 3D-траву и листву", desc: "Полностью отключает рендер травы", tech: "FIntFRMMaxGrassDistance · FIntRenderGrassDetailStrands" },
      { key: "grassDistance", cat: "gfx", type: "range", st: "restricted", name: "Дальность 3D-травы", desc: "0 = выкл, 150 = стандарт, до 300", tech: "FIntFRMMaxGrassDistance", min: 0, max: 300, step: 15, fmt: v => v === 0 ? "Выкл" : v },
      { key: "disableWind", cat: "gfx", type: "bool", st: "stable", name: "Отключить ветер", desc: "Останавливает физику ветра на листве и ткани", tech: "FFlagGlobalWindActivated" },
      { key: "disablePostFx", cat: "gfx", type: "bool", st: "stable", name: "Убрать PostFX (Bloom / Blur / DoF)", desc: "Отключает постобработку, свечение и размытие", tech: "FFlagDisablePostFx" },
      { key: "disableFog", cat: "gfx", type: "bool", st: "restricted", name: "Убрать туман и Motion Blur", desc: "Чистая видимость вдали без размытия движения", tech: "FIntRenderFogEnd · FFlagDebugDisableMotionBlur" },
      { key: "renderDistance", cat: "gfx", type: "range", st: "restricted", name: "Дальность прорисовки (FRM)", desc: "0 = авто, 1–21 = ручной уровень прорисовки", tech: "DFIntDebugFRMQualityLevelOverride", min: 0, max: 21, step: 1, fmt: v => v ? "Lvl " + v : "Авто" },
      { key: "meshLodBias", cat: "gfx", type: "range", st: "exp", name: "Упрощение моделей (Mesh LOD)", desc: "0 = оригинал, 3 = максимальное упрощение вдали", tech: "DFIntRenderClampRoughnessMax · CSG LOD", min: 0, max: 3, step: 1, fmt: v => v },
      // Освещение и тени
      { key: "lightingMode", cat: "light", type: "sel", st: "stable", name: "Технология освещения", desc: "Принудительный движок освещения в плейсах", tech: "DFFlagDebugRenderForceTechnologyVoxel · Phase1/2/3", opts: [["default","Авто"],["voxel","Voxel (Макс FPS)"],["shadowmap","ShadowMap"],["future","Future (Ultra)"],["compatibility","Compatibility"]] },
      { key: "disablePlayerShadows", cat: "light", type: "bool", st: "restricted", name: "Полностью отключить тени", desc: "Убирает тени от персонажей и объектов", tech: "FIntRenderShadowIntensity = 0" },
      { key: "shadowIntensity", cat: "light", type: "range", st: "restricted", name: "Интенсивность теней", desc: "0% = без теней, 100% = стандарт", tech: "FIntRenderShadowIntensity", min: 0, max: 100, step: 5, fmt: v => v + "%" },
      { key: "pauseVoxelizer", cat: "light", type: "bool", st: "exp", name: "Пауза вокселизатора (Pause Voxelizer)", desc: "Останавливает пересчёт объёмного света", tech: "DFFlagDebugPauseVoxelizer" },
      // Движок и рендер
      { key: "renderingApi", cat: "engine", type: "sel", st: "stable", name: "Графический API", desc: "Выбор рендера под вашу видеокарту", tech: "FFlagDebugGraphicsPreferD3D11 / Vulkan / OpenGL / D3D10", opts: [["auto","Авто"],["d3d11","Direct3D 11"],["vulkan","Vulkan"],["opengl","OpenGL"],["d3d10","Direct3D 10"]] },
      { key: "fpsCap", cat: "engine", type: "fps", st: "stable", name: "Анлок FPS и лимит кадров", desc: "Снятие лимита 60 FPS с пресетами под ваш монитор", tech: "DFIntTaskSchedulerTargetFps" },
      { key: "disableVsync", cat: "engine", type: "bool", st: "exp", name: "Отключить VSync", desc: "Убирает вертикальную синхронизацию и задержку ввода", tech: "FFlagDebugGraphicsDisableVSync" },
      { key: "altEnterFullscreen", cat: "engine", type: "bool", st: "stable", name: "Эксклюзивный Fullscreen (Alt+Enter)", desc: "Настоящий полноэкранный режим без DWM", tech: "FFlagHandleAltEnterFullscreenManually" },
      // UI и телеметрия
      { key: "disableTelemetry", cat: "ui", type: "bool", st: "stable", name: "Отключить телеметрию и аналитику", desc: "Блокирует фоновую отправку логов и метрик Roblox", tech: "FFlagDebugDisableTelemetry*" },
      { key: "disableAds", cat: "ui", type: "bool", st: "stable", name: "Отключить рекламу Roblox", desc: "Скрывает встроенные рекламные баннеры", tech: "FFlagAdServiceEnabled" },
      { key: "betterDpiScaling", cat: "ui", type: "bool", st: "stable", name: "Масштаб интерфейса (DPI Scale)", desc: "Убирает мыльный апскейл UI на экранах 125–150%", tech: "DFFlagDisableDPIScale" },
      { key: "menuStyle", cat: "ui", type: "sel", st: "restricted", name: "Стиль верхнего меню (Topbar / ESC)", desc: "Переключение между Classic V1, V2 и Chrome V4", tech: "FFlagEnableInGameMenuChrome · FFlagDisableNewIGMinDUA", opts: [["default","Авто"],["v1","Classic V1"],["v2","Modern V2"],["chrome","Chrome V4"]] },
      { key: "compactTopBar", cat: "ui", type: "bool", st: "restricted", name: "Компактный Topbar", desc: "Убирает лишние экспериментальные кнопки вверху", tech: "FFlagEnableInGameMenuChromeABTest2" },
      { key: "showDebugFps", cat: "ui", type: "bool", st: "stable", name: "Встроенный Debug FPS", desc: "Показывает нативный счётчик FPS от движка Roblox", tech: "FFlagDebugDisplayFPS" },
      { key: "enableMicroProfiler", cat: "ui", type: "bool", st: "exp", name: "Быстрый доступ к MicroProfiler", desc: "Активирует профилировщик кадров (Ctrl+Alt+F6)", tech: "FFlagDebugMicroProfiler" },
      // Сеть (RakNet)
      { key: "mtuSize", cat: "net", type: "numsel", st: "stable", name: "Размер пакета MTU", desc: "Снижает фрагментацию пакетов (1400 оптимально, 1200 для VPN)", tech: "DFIntConnectionMTUSize", opts: [[0,"Авто (безопасно)"],[1200,"1200 (VPN)"],[1360,"1360"],[1400,"1400 (Оптимально)"],[1492,"1492 (Макс)"]] },
      { key: "rakNetResendRtt", cat: "net", type: "numsel", st: "exp", name: "Повторная отправка RakNet (RTT)", desc: "Ускоряет повтор потерянных пакетов в онлайне", tech: "DFIntRakNetResendRttMultiple", opts: [[0,"Авто"],[1,"1 (Мин. задержка)"],[2,"2 (Баланс)"],[3,"3 (Стабильный)"]] },
      { key: "maxPacketsScaling", cat: "net", type: "numsel", st: "exp", name: "Буфер обработки пакетов", desc: "Увеличивает пропускную способность сетевых задач", tech: "DFIntMaxProcessPacketsJobScaling", opts: [[0,"Авто"],[100,"100"],[200,"200 (Буст)"],[350,"350 (Макс)"]] },
      { key: "packetTimeoutMs", cat: "net", type: "numsel", st: "stable", name: "Таймаут соединения RakNet", desc: "Время ожидания ответа сервера до разрыва", tech: "DFIntRakNetConnectionTimeoutMs", opts: [[0,"Авто"],[10000,"10 000 ms"],[15000,"15 000 ms"],[30000,"30 000 ms"]] }
    ];

    const isChanged = (it) => {
      if (it.key === "fpsCap") return (p.fpsCap !== DEFAULTS.fpsCap) || (p.unlockFps !== DEFAULTS.unlockFps);
      const val = p[it.key] ?? DEFAULTS[it.key];
      return val !== DEFAULTS[it.key];
    };
    const changedPresets = CATALOG.filter(isChanged);
    const customEntries = Object.entries(ff.customFlags || {});
    const totalChanged = changedPresets.length + customEntries.length;

    const filteredItems = CATALOG.filter(it => {
      if (cat === "diff") return isChanged(it);
      if (cat !== "all" && it.cat !== cat) return false;
      if (q && !`${it.name} ${it.desc} ${it.tech}`.toLowerCase().includes(q)) return false;
      return true;
    });

    const renderCtrl = (it) => {
      const val = p[it.key] ?? DEFAULTS[it.key];
      if (it.type === "bool") return `<label class="switch sm"><input type="checkbox" data-ffb="${it.key}" ${val ? "checked" : ""}><span></span></label>`;
      if (it.type === "sel") return `<select class="select" data-ffp="${it.key}">${it.opts.map(([v, l]) => `<option value="${v}" ${val === v ? "selected" : ""}>${l}</option>`).join("")}</select>`;
      if (it.type === "numsel") return `<select class="select" data-ffn="${it.key}">${it.opts.map(([v, l]) => `<option value="${v}" ${Number(val) === v ? "selected" : ""}>${l}</option>`).join("")}</select>`;
      if (it.type === "range") return `<div class="flex-row" style="gap:7px"><input type="range" data-ffr="${it.key}" min="${it.min}" max="${it.max}" step="${it.step}" value="${val}" style="width:95px"/><span class="mono badge" data-ffrv="${it.key}">${it.fmt(val)}</span></div>`;
      if (it.type === "fps") return `
        <div class="flex-row" style="gap:6px;flex-wrap:wrap;justify-content:flex-end">
          <label class="switch sm"><input type="checkbox" data-ffb="unlockFps" ${p.unlockFps ? "checked" : ""}><span></span></label>
          ${[60, hz, 240, 999].filter((v, i, a) => a.indexOf(v) === i).map(v => `<button class="btn btn-sm ${p.fpsCap === v ? "btn-primary" : ""}" data-ff-fpsq="${v}" style="height:24px;padding:0 7px;font-size:11px">${v === hz ? hz + "Hz" : v}</button>`).join("")}
          <input class="input mono" id="ff-fps-num" type="number" min="30" max="9999" value="${p.fpsCap}" style="width:68px;height:26px;padding:0 8px"/>
        </div>`;
      return "";
    };

    const renderRow = (it) => {
      const st = STATUS[it.st] || STATUS.stable;
      const chg = isChanged(it);
      return `
        <div class="ff-row ${chg ? "changed" : ""}">
          <div style="min-width:0;flex:1">
            <div class="flex-row" style="gap:6px;flex-wrap:wrap">
              <span class="set-name">${it.name}</span>
              <span class="ff-st ${st.cls}" title="${st.tip}">${st.lbl}</span>
            </div>
            <div class="set-sub">${it.desc}</div>
            <div class="mono" style="font-size:10px;color:var(--text-3);margin-top:2px">${it.tech}</div>
          </div>
          <div class="flex-row" style="gap:7px;flex-shrink:0">
            ${renderCtrl(it)}
            ${chg ? `<button class="btn btn-sm" data-ff-rst="${it.key}" title="Сбросить к значению по умолчанию" style="height:26px;padding:0 7px">↺</button>` : ""}
          </div>
        </div>`;
    };

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-flags"/></svg>FastFlags Studio</div>
          <div class="page-sub">Каталог флагов движка Roblox, импорт Bloxstrap/Fishstrap, Diff и автобэкап ClientAppSettings.json</div>
        </div>
        <div class="page-actions">
          <label class="flex-row" style="gap:7px;font-size:12px"><span>Активны</span><label class="switch"><input type="checkbox" id="ff-master" ${ff.enabled ? "checked" : ""}><span></span></label></label>
          <button class="btn btn-sm" id="ff-import-btn"><svg class="ic-sm"><use href="#i-dl"/></svg>Импорт JSON</button>
          <button class="btn btn-primary" id="ff-apply-now"><svg class="ic-sm"><use href="#i-check"/></svg>Применить в Roblox</button>
        </div>
      </div>

      <div class="seg-bar">
        ${[["presets","Каталог флагов"],["ui","Интерфейс Roblox"],["profiles","Профили и Игры"],["json","JSON Редактор"]].map(([id,l]) =>
          `<button class="seg-btn ${state.fflagSubTab === id ? "active" : ""}" data-ffsub="${id}">${l}</button>`).join("")}
      </div>

      ${state.fflagSubTab === "presets" ? `
      <div class="card" style="padding:14px 16px">
        <div class="flex-row" style="gap:10px;margin-bottom:10px;flex-wrap:wrap">
          <div style="position:relative;flex:1;min-width:220px">
            <input class="input w-full" id="ff-search" value="${esc(state.fflagSearch || "")}" placeholder="Поиск по названию, описанию или FFlag / DFInt..."/>
          </div>
          ${totalChanged > 0 ? `<button class="btn btn-sm btn-danger" id="ff-reset-all"><svg class="ic-sm"><use href="#i-trash"/></svg>Сбросить все (${totalChanged})</button>` : ""}
        </div>
        <div class="ff-pills">
          ${[
            ["all", "Все"],
            ["gfx", "Графика и FPS"],
            ["light", "Освещение и тени"],
            ["engine", "Движок и рендер"],
            ["net", "Сеть (RakNet)"],
            ["ui", "UI и телеметрия"],
            ["diff", `Изменённые (${totalChanged})`]
          ].map(([id, lbl]) => `<button class="ff-pill ${cat === id ? "active" : ""}" data-ffcat="${id}">${lbl}</button>`).join("")}
        </div>
      </div>

      <div class="card" style="padding:14px 16px">
        ${cat === "diff" ? `
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-flags"/></svg>Diff — только изменённые флаги (${totalChanged})</div>
            ${totalChanged > 0 ? `<button class="btn btn-sm btn-danger" id="ff-reset-all-2">Сбросить все флаги</button>` : ""}
          </div>
          ${filteredItems.length ? `<div class="stack" style="gap:0">${filteredItems.map(renderRow).join("")}</div>` : ""}
          ${customEntries.length ? `
            <div class="label" style="margin:12px 0 6px">Пользовательские флаги из JSON / импорта (${customEntries.length})</div>
            <div class="stack" style="gap:6px">
              ${customEntries.map(([k, v]) => `
                <div class="flex-between" style="padding:7px 10px;background:var(--bg-elev);border:1px solid var(--border);border-radius:8px">
                  <div style="min-width:0"><span class="mono" style="font-size:12px;color:var(--text)">${esc(k)}</span> <span class="mono" style="font-size:11.5px;color:var(--accent)">= ${esc(JSON.stringify(v))}</span></div>
                  <button class="btn btn-sm btn-danger" data-ff-delc="${esc(k)}" style="height:24px;padding:0 8px">Сбросить</button>
                </div>`).join("")}
            </div>` : ""}
          ${!totalChanged ? `<div class="card-desc">Все флаги сейчас стоят в значениях по умолчанию.</div>` : ""}
        ` : `
          <div class="stack" style="gap:0">
            ${filteredItems.length ? filteredItems.map(renderRow).join("") : `<div class="card-desc" style="padding:14px 0;text-align:center">По запросу «${esc(state.fflagSearch || "")}» ничего не найдено.</div>`}
          </div>
        `}
      </div>` : state.fflagSubTab === "profiles" ? `
      <div class="grid-2">
        <div class="card">
          <div class="card-head"><div class="card-title">Профили FFlags</div><button class="btn btn-sm btn-primary" id="ff-save-prof"><svg class="ic-sm"><use href="#i-plus"/></svg>Сохранить текущий</button></div>
          <div class="stack">
            ${(ff.profiles || []).map(pr => `
              <div class="flex-between" style="padding:10px 12px;border:1px solid ${ff.activeProfileId === pr.id ? "var(--accent)" : "var(--border)"};background:var(--bg-elev);border-radius:10px">
                <div><strong>${esc(pr.name)}</strong> ${ff.activeProfileId === pr.id ? `<span class="badge badge-live">ACTIVE</span>` : ""}<div class="set-sub">${esc(pr.description || "")}</div></div>
                <div class="flex-row" style="gap:5px">
                  <button class="btn btn-sm btn-primary" data-prof-load="${esc(pr.id)}">Выбрать</button>
                  ${!["default","esports","potato","cinematic"].includes(pr.id) ? `<button class="btn btn-sm btn-danger" data-prof-del="${esc(pr.id)}"><svg class="ic-sm"><use href="#i-trash"/></svg></button>` : ""}
                </div>
              </div>`).join("")}
          </div>
        </div>
        <div class="card">
          <div class="card-head"><div class="card-title">Пер-игровые профили</div></div>
          <div class="flex-row" style="gap:6px;margin-bottom:10px">
            <input class="input mono" id="pg-pid" placeholder="PlaceId или ссылка" style="flex:1"/>
            <select class="select" id="pg-prof">${(ff.profiles || []).map(pr => `<option value="${esc(pr.id)}">${esc(pr.name)}</option>`).join("")}</select>
            <button class="btn btn-primary" id="pg-add">Привязать</button>
          </div>
          <div class="stack">
            ${Object.entries(ff.perGameProfiles || {}).map(([pid, prId]) => {
              const pr = (ff.profiles || []).find(x => x.id === prId);
              return `<div class="flex-between" style="padding:8px 10px;background:var(--bg-elev);border:1px solid var(--border);border-radius:10px"><span class="mono">Place ${esc(pid)} → <strong style="color:var(--accent)">${esc(pr?.name || prId)}</strong></span><button class="btn btn-sm btn-danger" data-pg-del="${esc(pid)}"><svg class="ic-sm"><use href="#i-trash"/></svg></button></div>`;
            }).join("") || `<div class="card-desc">Привяжите профиль к конкретной игре — он применится автоматически.</div>`}
          </div>
        </div>
      </div>` : state.fflagSubTab === "ui" ? (() => {
        const uiPresets = [
          { id: "default", name: "Стандарт Roblox", sub: "Заводской интерфейс" },
          { id: "classic", name: "Классика 2015 (V1)", sub: "Старое меню + старый чат" },
          { id: "esports", name: "Киберспорт / HUD", sub: "Компактный TopBar, без рекламы" },
          { id: "chrome", name: "Modern Chrome V4", sub: "Новый интерфейс + современный чат" },
          { id: "minimal", name: "Минимал (Стрим)", sub: "Чистый экран + Ctrl+Shift+G" }
        ];
        const menuLabel = p.menuStyle === "v1" ? "Classic V1" : p.menuStyle === "v2" ? "Modern V2" : p.menuStyle === "chrome" ? "Chrome V4" : "Default";
        const chatLabel = p.chatStyle === "legacy" ? "Legacy Chat" : p.chatStyle === "modern" ? "TextChatService" : "Default";
        return `
      <div class="grid-2">
        <div class="card accent-frame">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-palette"/></svg>Пресеты интерфейса внутри Roblox</div>
            <button class="btn btn-sm btn-primary" id="ui-apply-now">Применить UI</button>
          </div>
          <div class="grid-2" style="gap:8px;margin-bottom:12px">
            ${uiPresets.map(up => `
              <button class="fix-tile ${p.uiPreset === up.id ? "active" : ""}" data-uipres="${up.id}">
                <div class="fix-body"><div class="fix-title">${up.name}</div><div class="fix-sub">${up.sub}</div></div>
              </button>`).join("")}
          </div>
          <div class="set-row"><div><div class="set-name">Стиль меню (Esc)</div></div>
            <select class="select" data-ffp="menuStyle">${[["default","По умолчанию"],["v1","Classic V1 (2015)"],["v2","Modern V2 (2020)"],["chrome","Chrome V4 (Новый)"]].map(([v,l]) => `<option value="${v}" ${p.menuStyle===v?"selected":""}>${l}</option>`).join("")}</select>
          </div>
          <div class="set-row"><div><div class="set-name">Стиль игрового чата</div></div>
            <select class="select" data-ffp="chatStyle">${[["default","По умолчанию"],["legacy","Старый Legacy чат"],["modern","Новый Modern чат"]].map(([v,l]) => `<option value="${v}" ${p.chatStyle===v?"selected":""}>${l}</option>`).join("")}</select>
          </div>
          <div class="set-row"><div><div class="set-name">Компактный TopBar</div><div class="set-sub">Убирает лишние A/B элементы вверху</div></div><label class="switch sm"><input type="checkbox" data-ffb="compactTopBar" ${p.compactTopBar?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Скрыть иконку микрофона / Voice</div></div><label class="switch sm"><input type="checkbox" data-ffb="hideVoiceIndicator" ${p.hideVoiceIndicator?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Скрыть новый список игроков</div></div><label class="switch sm"><input type="checkbox" data-ffb="disablePlayerList" ${p.disablePlayerList?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Скрытие HUD по Ctrl+Shift+G</div><div class="set-sub">Для чистых скриншотов и видео</div></div><label class="switch sm"><input type="checkbox" id="ui-hide-gui" ${p.hideGuiGroupId > 0 ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Чёткий масштаб (Better DPI)</div></div><label class="switch sm"><input type="checkbox" data-ffb="betterDpiScaling" ${p.betterDpiScaling?"checked":""}><span></span></label></div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Превью интерфейса Roblox</div><span class="badge badge-accent">${esc(menuLabel)}</span></div>
          <div style="position:relative;height:230px;border-radius:14px;border:1px solid var(--border-strong);background:linear-gradient(155deg,#121318,#08090C);overflow:hidden;padding:12px">
            <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:10px">
              <div style="display:flex;gap:6px;align-items:center">
                <div style="padding:${p.compactTopBar ? "3px 8px" : "5px 11px"};border-radius:${p.menuStyle==="v1"?"4px":"99px"};background:rgba(255,255,255,0.12);border:1px solid rgba(255,255,255,0.2);font-size:10.5px;font-weight:700">☰ ${esc(menuLabel)}</div>
                ${!p.hideVoiceIndicator ? `<div style="padding:4px 7px;border-radius:99px;background:rgba(255,255,255,0.08);font-size:10px">MIC</div>` : ""}
              </div>
              <div style="font-family:var(--font-mono);font-size:10px;color:var(--text-3)">${p.hideGuiGroupId > 0 ? "Ctrl+Shift+G ON" : "HUD ON"}</div>
            </div>
            <div style="display:flex;justify-content:space-between;gap:10px;height:150px">
              <div style="width:170px;padding:8px;border-radius:${p.chatStyle==="legacy"?"4px":"10px"};background:rgba(0,0,0,0.45);border:1px solid rgba(255,255,255,0.1);font-size:10.5px;color:#d4d4d8">
                <div style="font-size:9px;color:#71717a;margin-bottom:5px">${esc(chatLabel)}</div>
                <div><b>Player:</b> Привет!</div>
                <div style="margin-top:3px;color:#a1a1aa"><b>Zero:</b> FPS ${p.fpsCap}</div>
              </div>
              ${!p.disablePlayerList ? `<div style="width:118px;padding:8px;border-radius:10px;background:rgba(0,0,0,0.45);border:1px solid rgba(255,255,255,0.1);font-size:10px;color:#e4e4e7">
                <div style="font-size:9px;color:#71717a;margin-bottom:5px">Игроки</div>
                <div>• You</div>
                <div style="margin-top:3px;color:#a1a1aa">• Friend</div>
              </div>` : ""}
            </div>
          </div>
          <div class="card-desc" style="margin-top:10px">Изменения записываются в <code>ClientAppSettings.json</code> и применяются мгновенно при следующем запуске Roblox (включая запуск из браузера).</div>
        </div>
      </div>`;
      })() : `
      <div class="grid-2">
        <div class="card">
          <div class="card-head"><div class="card-title">Свои FastFlags (JSON) <span class="tag-risk" title="Осторожно — не вставляйте сомнительные флаги из интернета, часть из них ограничена allowlist Roblox">ОСТОРОЖНО</span></div><div class="flex-row" style="gap:6px"><button class="btn btn-sm" id="ff-val-btn">Проверить</button><button class="btn btn-sm btn-primary" id="ff-save-json">Сохранить</button></div></div>
          <textarea class="textarea w-full" id="ff-raw-ed" rows="15" spellcheck="false">${esc(state.fflagRawText || JSON.stringify(ff.customFlags || {}, null, 2))}</textarea>
          ${state.fflagValidation ? `<div style="margin-top:8px;padding:8px 10px;border-radius:9px;font-size:11.5px;border:1px solid ${state.fflagValidation.valid ? "rgba(52,211,153,0.45)" : "rgba(240,90,90,0.5)"};background:var(--bg-elev)">
            ${state.fflagValidation.valid ? `<span style="color:var(--ok)">Валидно (${state.fflagValidation.count} флагов)</span>` + (state.fflagValidation.warnings?.length ? `<div style="color:var(--warn);margin-top:4px">${state.fflagValidation.warnings.map(esc).join(" · ")}</div>` : "") : `<span style="color:var(--err)">${esc(state.fflagValidation.error)}</span>`}
          </div>` : ""}
        </div>
        <div class="card">
          <div class="card-head"><div class="card-title">Итоговый ClientAppSettings.json</div><button class="btn btn-sm" id="ff-copy-comp"><svg class="ic-sm"><use href="#i-copy"/></svg>Копировать</button></div>
          <textarea class="textarea w-full" rows="15" readonly>${esc(state.fflagCompiledPreview || "{}")}</textarea>
        </div>
      </div>`}`;

    root.querySelector("#ff-master").onchange = (e) => { ff.enabled = e.target.checked; A().saveConfig(); };
    root.querySelector("#ff-apply-now").onclick = async () => {
      await A().saveConfig(true);
      const r = await A().invoke("fflags.apply");
      A().toast(r.ok ? `Применено ${r.count} FastFlags (бэкап сохранён)` : "Активная версия не найдена", r.ok ? "ok" : "err");
      A().refreshCompiledFlags();
    };
    root.querySelector("#ff-import-btn").onclick = () => {
      let parsedObj = null;
      A().openModal(`
        <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-dl"/></svg>Импорт FastFlags (Bloxstrap / Fishstrap)</div></div>
        <div class="stack">
          <div id="ffi-drop" class="ff-drop">Перетащите файл <b>ClientAppSettings.json</b> сюда или вставьте JSON ниже</div>
          <textarea class="textarea w-full" id="ffi-txt" rows="6" placeholder='{\n  "DFIntTaskSchedulerTargetFps": 240,\n  "FFlagDisablePostFx": true\n}'></textarea>
          <div id="ffi-prev" class="stack" style="max-height:150px;overflow-y:auto;gap:4px"></div>
          <div class="flex-between">
            <span id="ffi-stat" class="set-sub">Ожидание JSON...</span>
            <div class="flex-row" style="gap:6px">
              <button class="btn" id="ffi-cancel">Отмена</button>
              <button class="btn btn-primary" id="ffi-apply" disabled>Импортировать</button>
            </div>
          </div>
        </div>`);
      const ta = document.getElementById("ffi-txt");
      const prev = document.getElementById("ffi-prev");
      const stat = document.getElementById("ffi-stat");
      const okBtn = document.getElementById("ffi-apply");
      const drop = document.getElementById("ffi-drop");
      const parseNow = () => {
        const raw = ta.value.trim();
        parsedObj = null; okBtn.disabled = true; prev.innerHTML = "";
        if (!raw) { stat.textContent = "Ожидание JSON..."; return; }
        try {
          const obj = JSON.parse(raw);
          if (!obj || typeof obj !== "object" || Array.isArray(obj)) throw new Error("Корень должен быть JSON-объектом {}");
          const entries = Object.entries(obj);
          if (!entries.length) throw new Error("JSON пустой");
          parsedObj = obj;
          okBtn.disabled = false;
          okBtn.textContent = `Импортировать (${entries.length})`;
          stat.textContent = `Валидный JSON · флагов: ${entries.length}`;
          prev.innerHTML = entries.slice(0, 30).map(([k, v]) =>
            `<div class="flex-between" style="padding:4px 8px;background:var(--bg-elev);border-radius:6px;font-size:11px"><span class="mono">${esc(k)}</span><span class="mono" style="color:var(--accent)">${esc(JSON.stringify(v))}</span></div>`
          ).join("") + (entries.length > 30 ? `<div class="set-sub">...и ещё ${entries.length - 30}</div>` : "");
        } catch (err) {
          stat.textContent = "Ошибка JSON: " + err.message;
        }
      };
      ta.oninput = parseNow;
      drop.ondragover = (e) => { e.preventDefault(); drop.classList.add("over"); };
      drop.ondragleave = () => drop.classList.remove("over");
      drop.ondrop = (e) => {
        e.preventDefault(); drop.classList.remove("over");
        const file = e.dataTransfer?.files?.[0];
        if (!file) return;
        const reader = new FileReader();
        reader.onload = () => { ta.value = String(reader.result || ""); parseNow(); };
        reader.readAsText(file);
      };
      document.getElementById("ffi-cancel").onclick = A().closeModal;
      okBtn.onclick = async () => {
        if (!parsedObj) return;
        Object.assign(ff.customFlags, parsedObj);
        state.fflagRawText = JSON.stringify(ff.customFlags, null, 2);
        await A().saveConfig(true);
        await A().refreshCompiledFlags();
        A().closeModal();
        A().toast(`Импортировано флагов: ${Object.keys(parsedObj).length}`, "ok");
        A().renderView();
      };
    };
    root.querySelectorAll("[data-ffsub]").forEach(b => b.onclick = () => { state.fflagSubTab = b.dataset.ffsub; A().renderView(); if (state.fflagSubTab === "json") A().refreshCompiledFlags(); });

    if (state.fflagSubTab === "presets") {
      const sIn = root.querySelector("#ff-search");
      if (sIn) {
        let ffTimer = null;
        sIn.oninput = (e) => {
          state.fflagSearch = e.target.value;
          const pos = e.target.selectionStart;
          clearTimeout(ffTimer);
          ffTimer = setTimeout(() => {
            A().renderView();
            const ni = document.getElementById("ff-search");
            if (ni) { ni.focus(); ni.setSelectionRange(pos, pos); }
          }, 120);
        };
      }
      root.querySelectorAll("[data-ffcat]").forEach(b => b.onclick = () => { state.fflagCat = b.dataset.ffcat; A().renderView(); });
      root.querySelectorAll("[data-ffp]").forEach(s => s.onchange = () => { p[s.dataset.ffp] = s.value; A().saveConfig(); A().renderView(); });
      root.querySelectorAll("[data-ffn]").forEach(s => s.onchange = () => { p[s.dataset.ffn] = parseInt(s.value, 10); A().saveConfig(); A().renderView(); });
      root.querySelectorAll("[data-ffb]").forEach(c => c.onchange = () => {
        p[c.dataset.ffb] = c.checked;
        if (c.dataset.ffb === "disableFog") p.disableMotionBlur = c.checked;
        A().saveConfig(); A().renderView();
      });
      root.querySelectorAll("[data-ffr]").forEach(r => r.oninput = () => {
        const k = r.dataset.ffr, v = parseInt(r.value, 10);
        p[k] = v;
        if (k === "shadowIntensity") p.disablePlayerShadows = (v === 0);
        if (k === "grassDistance") p.disableGrass = (v === 0);
        const it = CATALOG.find(x => x.key === k);
        const b = root.querySelector(`[data-ffrv="${k}"]`);
        if (b && it) b.textContent = it.fmt(v);
        A().saveConfig();
      });
      root.querySelectorAll("[data-ff-fpsq]").forEach(b => b.onclick = () => {
        p.unlockFps = true; p.fpsCap = parseInt(b.dataset.ffFpsq, 10); A().saveConfig(); A().renderView();
      });
      const fn = root.querySelector("#ff-fps-num");
      if (fn) fn.onchange = () => { p.unlockFps = true; p.fpsCap = Math.max(30, parseInt(fn.value, 10) || 240); A().saveConfig(); A().renderView(); };
      root.querySelectorAll("[data-ff-rst]").forEach(b => b.onclick = () => {
        const k = b.dataset.ffRst;
        if (k === "fpsCap") { p.fpsCap = DEFAULTS.fpsCap; p.unlockFps = DEFAULTS.unlockFps; }
        else { p[k] = DEFAULTS[k]; if (k === "disableFog") p.disableMotionBlur = false; }
        A().saveConfig(true); A().renderView();
      });
      root.querySelectorAll("[data-ff-delc]").forEach(b => b.onclick = () => {
        delete ff.customFlags[b.dataset.ffDelc];
        state.fflagRawText = JSON.stringify(ff.customFlags, null, 2);
        A().saveConfig(true); A().renderView();
      });
      const resetAll = () => {
        Object.assign(p, DEFAULTS); p.disableMotionBlur = false;
        ff.customFlags = {};
        state.fflagRawText = "{}";
        A().saveConfig(true); A().renderView();
        A().toast("Все FastFlags сброшены к дефолту", "ok");
      };
      const ra1 = root.querySelector("#ff-reset-all"); if (ra1) ra1.onclick = resetAll;
      const ra2 = root.querySelector("#ff-reset-all-2"); if (ra2) ra2.onclick = resetAll;
    } else if (state.fflagSubTab === "profiles") {
      root.querySelector("#ff-save-prof").onclick = () => {
        A().openModal(`<div class="card-head"><div class="card-title">Новый профиль FFlags</div></div><div class="stack"><input class="input w-full" id="np-name" placeholder="Название"/><input class="input w-full" id="np-desc" placeholder="Описание"/><div class="flex-row" style="justify-content:flex-end"><button class="btn" id="np-c">Отмена</button><button class="btn btn-primary" id="np-ok">Сохранить</button></div></div>`);
        document.getElementById("np-c").onclick = A().closeModal;
        document.getElementById("np-ok").onclick = () => {
          const name = document.getElementById("np-name").value.trim(); if (!name) return;
          const id = "p_" + Date.now().toString(36);
          ff.profiles.push({ id, name, description: document.getElementById("np-desc").value.trim(), presets: JSON.parse(JSON.stringify(ff.presets)), customFlags: JSON.parse(JSON.stringify(ff.customFlags)) });
          ff.activeProfileId = id; A().saveConfig(true); A().closeModal(); A().renderView(); A().toast(`Профиль "${name}" сохранён`, "ok");
        };
      };
      root.querySelectorAll("[data-prof-load]").forEach(b => b.onclick = () => {
        const pr = ff.profiles.find(x => x.id === b.dataset.profLoad); if (!pr) return;
        ff.activeProfileId = pr.id; ff.presets = JSON.parse(JSON.stringify(pr.presets)); ff.customFlags = JSON.parse(JSON.stringify(pr.customFlags || {}));
        state.fflagRawText = JSON.stringify(ff.customFlags, null, 2); A().saveConfig(true); A().renderView(); A().toast(`Загружен: ${pr.name}`, "ok");
      });
      root.querySelectorAll("[data-prof-del]").forEach(b => b.onclick = () => { ff.profiles = ff.profiles.filter(x => x.id !== b.dataset.profDel); A().saveConfig(true); A().renderView(); });
      root.querySelector("#pg-add").onclick = () => {
        const pid = A().parsePlaceInput(root.querySelector("#pg-pid").value); if (!pid) return A().toast("Некорректный PlaceId", "warn");
        ff.perGameProfiles[String(pid)] = root.querySelector("#pg-prof").value; A().saveConfig(true); A().renderView();
      };
      root.querySelectorAll("[data-pg-del]").forEach(b => b.onclick = () => { delete ff.perGameProfiles[b.dataset.pgDel]; A().saveConfig(true); A().renderView(); });
    } else if (state.fflagSubTab === "ui") {
      root.querySelectorAll("[data-ffp]").forEach(s => s.onchange = () => { p[s.dataset.ffp] = s.value; A().saveConfig(); A().renderView(); });
      root.querySelectorAll("[data-ffb]").forEach(c => c.onchange = () => { p[c.dataset.ffb] = c.checked; A().saveConfig(); A().renderView(); });
      root.querySelector("#ui-hide-gui").onchange = (e) => { p.hideGuiGroupId = e.target.checked ? 32380007 : 0; A().saveConfig(); A().renderView(); };
      root.querySelector("#ui-apply-now").onclick = async () => {
        await A().saveConfig(true);
        const r = await A().invoke("fflags.apply");
        A().toast(r.ok ? `Интерфейс Roblox применён (${r.count} флагов)!` : "Активная версия не найдена", r.ok ? "ok" : "err");
      };
      root.querySelectorAll("[data-uipres]").forEach(b => b.onclick = async () => {
        const id = b.dataset.uipres;
        p.uiPreset = id;
        if (id === "default") { p.menuStyle = "default"; p.chatStyle = "default"; p.compactTopBar = false; p.hideVoiceIndicator = false; p.disablePlayerList = false; p.hideGuiGroupId = 0; }
        else if (id === "classic") { p.menuStyle = "v1"; p.chatStyle = "legacy"; p.compactTopBar = true; p.hideVoiceIndicator = true; p.disablePlayerList = false; }
        else if (id === "esports") { p.menuStyle = "v2"; p.chatStyle = "legacy"; p.compactTopBar = true; p.hideVoiceIndicator = true; p.disablePlayerList = false; p.disableAds = true; }
        else if (id === "chrome") { p.menuStyle = "chrome"; p.chatStyle = "modern"; p.compactTopBar = false; p.hideVoiceIndicator = false; p.disablePlayerList = false; }
        else if (id === "minimal") { p.menuStyle = "v2"; p.chatStyle = "modern"; p.compactTopBar = true; p.hideVoiceIndicator = true; p.disablePlayerList = true; p.hideGuiGroupId = 32380007; }
        await A().saveConfig(true);
        await A().invoke("fflags.apply");
        A().toast(`Пресет интерфейса «${id.toUpperCase()}» применён!`, "ok");
        A().renderView();
      });
    } else {
      const ed = root.querySelector("#ff-raw-ed"); ed.oninput = () => { state.fflagRawText = ed.value; };
      root.querySelector("#ff-val-btn").onclick = async () => { state.fflagValidation = await A().invoke("fflags.validate", { json: ed.value }); A().renderView(); };
      root.querySelector("#ff-save-json").onclick = async () => {
        const v = await A().invoke("fflags.validate", { json: ed.value }); state.fflagValidation = v;
        if (!v.valid) { A().renderView(); return A().toast("Ошибка JSON", "err"); }
        ff.customFlags = JSON.parse(ed.value); await A().saveConfig(true); await A().refreshCompiledFlags(); A().toast(`Сохранено ${v.count} флагов`, "ok");
      };
      root.querySelector("#ff-copy-comp").onclick = () => { navigator.clipboard.writeText(state.fflagCompiledPreview || "{}"); A().toast("Скопировано!", "ok"); };
    }
  }

  // 5. FONT STUDIO WITH LIVE PRE-DOWNLOAD PREVIEWS
  function fonts(root) {
    if (!document.getElementById("zero-catalog-fonts")) {
      const lnk = document.createElement("link");
      lnk.id = "zero-catalog-fonts";
      lnk.rel = "stylesheet";
      lnk.href = "https://fonts.googleapis.com/css2?family=Comfortaa:wght@600&family=Exo+2:wght@600&family=Fira+Code:wght@500&family=Jura:wght@600&family=Manrope:wght@600&family=Montserrat:wght@600&family=Nunito:wght@700&family=Orbitron:wght@600&family=Poppins:wght@500;600&family=Press+Start+2P&family=Roboto+Condensed:wght@600&family=Rubik:wght@500;600&family=Russo+One&family=Silkscreen&family=Space+Grotesk:wght@500;600&family=Unbounded:wght@500;600&display=swap";
      document.head.appendChild(lnk);
    }
    const { state } = A();
    const fc = state.config.fonts;
    const fd = state.fontsData;
    const installed = fd?.installed || [];
    const online = fd?.online || [];
    const families = fd?.families || [];

    const filteredOnline = online.filter(o => state.fontCat === "all" || o.category === state.fontCat);
    const filteredLocal = installed.filter(f => !state.fontSearch || f.name.toLowerCase().includes(state.fontSearch.toLowerCase()) || f.fileName.toLowerCase().includes(state.fontSearch.toLowerCase()));

    const selectedItem = installed.find(f => f.fullPath === fc.globalFontPath);
    const stagePrev = state.fontStagePreview; // { name, cssFamily, onlineId? }
    const stageCssFamily = stagePrev ? stagePrev.cssFamily : (selectedItem ? `'${A().ensureFontFace(selectedItem)}'` : "inherit");
    const stageTitle = stagePrev ? `${stagePrev.name} (предпросмотр до скачивания)` : (fc.globalFontName || "Стандарт Roblox");

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-font"/></svg>Font Studio — Шрифты Roblox</div>
          <div class="page-sub">Живое превью шрифтов ДО скачивания, 18 онлайн-шрифтов и все шрифты Windows</div>
        </div>
        <div class="page-actions">
          <button class="btn btn-sm" id="fnt-import"><svg class="ic-sm"><use href="#i-plus"/></svg>Свой .TTF/.OTF</button>
          <button class="btn btn-sm btn-danger" id="fnt-restore">Сбросить</button>
          <button class="btn btn-primary" id="fnt-apply"><svg class="ic-sm"><use href="#i-check"/></svg>Установить в Roblox</button>
        </div>
      </div>

      <div class="card accent-frame">
        <div class="flex-between" style="margin-bottom:10px;flex-wrap:wrap;gap:10px">
          <div class="flex-row" style="gap:10px">
            <label class="switch"><input type="checkbox" id="fnt-en" ${fc.enabled ? "checked" : ""}><span></span></label>
            <div>
              <div style="font-weight:700">Предпросмотр: <span style="color:var(--accent)">${esc(stageTitle)}</span></div>
              <div class="set-sub">${stagePrev ? "Нажмите «Скачать и установить», чтобы сразу применить этот шрифт в Roblox" : "Автобэкап оригинальных шрифтов перед заменой"}</div>
            </div>
          </div>
          <div class="flex-row" style="gap:7px">
            ${stagePrev?.onlineId ? `<button class="btn btn-sm btn-ok" id="fnt-stage-dl" data-fnt-dl="${esc(stagePrev.onlineId)}"><svg class="ic-sm"><use href="#i-dl"/></svg>Скачать и установить</button>` : ""}
            <div class="seg-bar">
              <button class="seg-btn ${fc.mode === "global" ? "active" : ""}" data-fmode="global">Все сразу</button>
              <button class="seg-btn ${fc.mode === "per-family" ? "active" : ""}" data-fmode="per-family">По семействам</button>
            </div>
          </div>
        </div>
        <div class="font-stage" id="fnt-stage" style="font-family:${stageCssFamily},sans-serif;font-size:${state.fontPreviewSize}px">
          ${esc(fc.previewText)}
        </div>
        <div class="flex-row" style="margin-top:10px;gap:9px">
          <input class="input" id="fnt-preview-in" style="flex:1" value="${esc(fc.previewText)}" placeholder="Напишите любой текст для примерки шрифта..."/>
          <span class="mono" style="font-size:11px;color:var(--text-2)">${state.fontPreviewSize}px</span>
          <input type="range" id="fnt-size" min="13" max="44" value="${state.fontPreviewSize}" style="width:110px"/>
        </div>
      </div>

      ${fc.mode === "per-family" ? `
      <div class="card">
        <div class="card-head"><div class="card-title">Отдельные семейства шрифтов Roblox</div></div>
        <div class="grid-2" style="max-height:240px;overflow-y:auto">
          ${families.slice(0, 30).map(fam => `
            <div class="flex-between" style="padding:7px 10px;background:var(--bg-elev);border:1px solid var(--border);border-radius:10px">
              <span class="mono" style="font-size:12px">${esc(fam)}</span>
              <select class="select" style="width:175px" data-fam-sel="${esc(fam)}">
                <option value="">Оригинал</option>
                ${installed.slice(0, 80).map(fi => `<option value="${esc(fi.fullPath)}" ${fc.familyOverrides?.[fam] === fi.fullPath ? "selected" : ""}>${esc(fi.name)}</option>`).join("")}
              </select>
            </div>`).join("")}
        </div>
      </div>` : ""}

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Онлайн-каталог с живым превью ДО скачивания (${online.length})</div>
          <div class="seg-bar">
            ${[["all","Все"],["UI","UI"],["Gaming","Игровые"],["Mono","Mono"],["Rounded","Мягкие"],["Pixel","Пиксель"]].map(([c,l]) =>
              `<button class="seg-btn ${state.fontCat === c ? "active" : ""}" data-fcat="${c}">${l}</button>`).join("")}
          </div>
        </div>
        <div class="grid-3">
          ${filteredOnline.map(o => {
            const isPrev = stagePrev?.onlineId === o.id;
            const alreadyLocal = installed.some(x => x.fileName.toLowerCase() === o.fileName.toLowerCase());
            return `<div class="font-tile ${isPrev ? "selected" : ""}" data-fnt-try="${esc(o.id)}" data-fnt-gf="${esc(o.googleFamily)}" data-fnt-nm="${esc(o.name)}">
              <div class="flex-between">
                <strong style="font-size:12.5px">${esc(o.name)}</strong>
                <span class="badge ${alreadyLocal ? "badge-live" : ""}">${alreadyLocal ? "СКАЧАН" : esc(o.category)}</span>
              </div>
              <div class="font-sample" style="font-family:'${esc(o.googleFamily)}',sans-serif">Roblox 123 · Привет!</div>
              <div class="set-sub">${esc(o.style)}</div>
              <div class="flex-row" style="margin-top:4px;gap:6px">
                <button class="btn btn-sm" style="flex:1" data-fnt-try="${esc(o.id)}" data-fnt-gf="${esc(o.googleFamily)}" data-fnt-nm="${esc(o.name)}"><svg class="ic-sm"><use href="#i-eye"/></svg>Примерить</button>
                <button class="btn btn-sm btn-primary" style="flex:1" data-fnt-dl="${esc(o.id)}"><svg class="ic-sm"><use href="#i-dl"/></svg>Установить</button>
              </div>
            </div>`;
          }).join("")}
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-font"/></svg>Шрифты на вашем ПК (${installed.length})</div>
          <input class="input" id="fnt-search" style="width:220px" value="${esc(state.fontSearch)}" placeholder="Поиск системного шрифта..." />
        </div>
        <div class="font-grid">
          ${filteredLocal.slice(0, 80).map(fi => {
            const ffName = A().ensureFontFace(fi);
            const sel = !stagePrev && fc.globalFontPath === fi.fullPath;
            return `<div class="font-tile ${sel ? "selected" : ""}" data-fnt-pick="${esc(fi.fullPath)}" data-fnt-name="${esc(fi.name)}">
              <div class="flex-between">
                <span style="font-size:11.5px;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(fi.name)}</span>
                <span class="badge">${esc(fi.source)}</span>
              </div>
              <div class="font-sample" style="font-family:'${ffName}',sans-serif;font-size:16px">AaBb 0123 Привет</div>
            </div>`;
          }).join("")}
        </div>
      </div>`;

    root.querySelector("#fnt-en").onchange = (e) => { fc.enabled = e.target.checked; A().saveConfig(); };
    root.querySelectorAll("[data-fmode]").forEach(b => b.onclick = () => { fc.mode = b.dataset.fmode; A().saveConfig(); A().renderView(); });
    root.querySelectorAll("[data-fcat]").forEach(b => b.onclick = () => { state.fontCat = b.dataset.fcat; A().renderView(); });
    root.querySelector("#fnt-preview-in").oninput = (e) => { fc.previewText = e.target.value; root.querySelector("#fnt-stage").textContent = e.target.value; A().saveConfig(); };
    root.querySelector("#fnt-size").oninput = (e) => { state.fontPreviewSize = parseInt(e.target.value, 10); root.querySelector("#fnt-stage").style.fontSize = state.fontPreviewSize + "px"; };
    let fntSearchTimer = null;
    root.querySelector("#fnt-search").oninput = (e) => {
      state.fontSearch = e.target.value;
      clearTimeout(fntSearchTimer);
      fntSearchTimer = setTimeout(() => A().renderView(), 140);
    };
    root.querySelector("#fnt-import").onclick = async () => {
      const r = await A().invoke("fonts.import");
      if (r.ok && r.item) {
        state.fontStagePreview = null; fc.enabled = true; fc.globalFontPath = r.item.fullPath; fc.globalFontName = r.item.name;
        await A().saveConfig(true); await A().refreshFonts(); A().toast(`Импортирован: ${r.item.name}`, "ok");
      } else if (!r.cancelled) A().toast(r.error || "Ошибка", "err");
    };
    root.querySelector("#fnt-apply").onclick = async () => {
      await A().saveConfig(true);
      const r = await A().invoke("fonts.apply");
      A().toast(r.ok ? `Шрифт применён (${r.patchedCount} семейств)` : r.message, r.ok ? "ok" : "err");
    };
    root.querySelector("#fnt-restore").onclick = async () => {
      const r = await A().invoke("fonts.restore");
      state.fontStagePreview = null; fc.enabled = false; A().renderView(); A().toast(r.message, r.ok ? "ok" : "err");
    };
    root.querySelectorAll("[data-fnt-try]").forEach(el => el.onclick = (ev) => {
      if (ev.target.closest("[data-fnt-dl]")) return;
      state.fontStagePreview = { onlineId: el.dataset.fntTry, cssFamily: `'${el.dataset.fntGf}'`, name: el.dataset.fntNm };
      A().renderView();
    });
    root.querySelectorAll("[data-fnt-dl]").forEach(b => b.onclick = async (ev) => {
      ev.stopPropagation();
      b.disabled = true; b.textContent = "Загрузка...";
      const r = await A().invoke("fonts.download", { id: b.dataset.fntDl });
      if (r.ok && r.item) {
        state.fontStagePreview = null; fc.enabled = true; fc.globalFontPath = r.item.fullPath; fc.globalFontName = r.item.name;
        await A().saveConfig(true);
        const ap = await A().invoke("fonts.apply");
        await A().refreshFonts();
        A().toast(`${r.item.name} скачан и установлен в Roblox (${ap.patchedCount} семейств)!`, "ok");
      } else { A().toast(r.error || "Ошибка загрузки", "err"); A().renderView(); }
    });
    root.querySelectorAll("[data-fnt-pick]").forEach(tile => tile.onclick = () => {
      state.fontStagePreview = null; fc.enabled = true; fc.globalFontPath = tile.dataset.fntPick; fc.globalFontName = tile.dataset.fntName;
      A().saveConfig(); A().renderView();
    });
    root.querySelectorAll("[data-fam-sel]").forEach(s => s.onchange = () => {
      if (!fc.familyOverrides) fc.familyOverrides = {};
      if (s.value) fc.familyOverrides[s.dataset.famSel] = s.value; else delete fc.familyOverrides[s.dataset.famSel];
      fc.enabled = true; A().saveConfig();
    });
  }

  return { home, patchHomeTelemetry, versions, pc, fflags, fonts };
})();
