// Views 6-8: Mods & Assets (with SVG cursor previews), Servers & Discord, Style & System
window.ViewsExtra = (() => {
  const A = () => window.Aether;
  const esc = (s) => A().esc(s);

  // 6. MODS & ASSETS
  function mods(root) {
    const { state, fmtBytes } = A();
    const mc = state.config.mods;
    const list = state.modsData || [];

    const cursors = [
      { id: "default", name: "Стандарт Roblox", sub: "Оригинал", svg: `<svg width="24" height="24" viewBox="0 0 24 24"><polygon points="5,3 5,19 10,15 13,21 16,19.5 13,13.5 18,13.5" fill="#fff" stroke="#111" stroke-width="1.4"/></svg>` },
      { id: "crosshair", name: "Esports Crosshair", sub: "Тонкий прицел", svg: `<svg width="24" height="24" viewBox="0 0 24 24"><path d="M12 4v5M12 15v5M4 12h5M15 12h5" stroke="#5BF5C4" stroke-width="2" stroke-linecap="round"/></svg>` },
      { id: "dot", name: "Precision Dot", sub: "Точка в центре", svg: `<svg width="24" height="24" viewBox="0 0 24 24"><circle cx="12" cy="12" r="4.2" fill="#fff" stroke="#000" stroke-width="1.8"/></svg>` },
      { id: "ring", name: "Minimal Ring", sub: "Кольцо + центр", svg: `<svg width="24" height="24" viewBox="0 0 24 24"><circle cx="12" cy="12" r="7" fill="none" stroke="#fff" stroke-width="1.8"/><circle cx="12" cy="12" r="1.8" fill="var(--accent)"/></svg>` },
      { id: "classic2013", name: "Classic 2013", sub: "Ретро стрелка", svg: `<svg width="24" height="24" viewBox="0 0 24 24"><polygon points="6,3 6,18 10,14.5 12.5,20 15,18.8 12.5,13 17,13" fill="#e5e7eb" stroke="#000" stroke-width="1.8"/></svg>` },
      { id: "custom", name: "Свой PNG", sub: mc.customCursorPath ? mc.customCursorPath.split(/[\\/]/).pop() : "Выбрать файл", svg: `<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="var(--accent)" stroke-width="2"><line x1="12" y1="5" x2="12" y2="19"/><line x1="5" y1="12" x2="19" y2="12"/></svg>` }
    ];
    const skies = [
      { id: "default", name: "Стандарт", grad: "linear-gradient(135deg,#66a6ff,#cfe7ff)" },
      { id: "void", name: "Void Obsidian", grad: "linear-gradient(135deg,#06070a,#192030)" },
      { id: "gray", name: "Pure Gray FPS", grad: "linear-gradient(135deg,#787d87,#a0a6b2)" },
      { id: "twilight", name: "Twilight", grad: "linear-gradient(135deg,#121d42,#683873)" },
      { id: "cybergrid", name: "Cyber Grid", grad: "linear-gradient(135deg,#080d1a,#1b3b70)" },
      { id: "studio", name: "Clean Studio", grad: "linear-gradient(135deg,#99c7f5,#eaf2fc)" }
    ];

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-mods"/></svg>Моды и Ассеты</div>
          <div class="page-sub">Классический «Oof», курсоры с превью, Skybox, FPS-текстуры и слоистые .ZIP модпаки</div>
        </div>
        <div class="page-actions">
          <label class="flex-row" style="gap:7px;font-size:12px"><span>Моды</span><label class="switch"><input type="checkbox" id="mod-master" ${mc.enabled ? "checked" : ""}><span></span></label></label>
          <button class="btn btn-primary" id="mod-apply-now"><svg class="ic-sm"><use href="#i-check"/></svg>Применить моды</button>
        </div>
      </div>

      <div class="card accent-frame">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-mods"/></svg>Библиотека модов (${(state.modsLib || []).length})</div>
          <div class="flex-row" style="gap:6px">
            <button class="btn btn-sm" id="mod-open-gb"><svg class="ic-sm"><use href="#i-globe"/></svg>Каталог GameBanana</button>
          </div>
        </div>
        <div class="flex-row" style="gap:6px;margin-bottom:10px;flex-wrap:wrap">
          ${["Все", "Наборы", "Звуки", "Прицелы", "Текстуры", "Небо"].map(c =>
            `<button class="btn btn-sm ${(state.modLibCat || "Все") === c ? "btn-primary" : ""}" data-mlcat="${c}">${c}</button>`).join("")}
        </div>
        <div class="grid-3" style="gap:9px">
          ${(() => {
            const svgs = {
              oof: `<svg width="36" height="24" viewBox="0 0 36 24" fill="none"><path d="M2 12h4l3-7 4 14 4-11 3 8 3-4h11" stroke="#F4F4F5" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>`,
              retro: `<svg width="36" height="26" viewBox="0 0 36 26"><polygon points="6,3 6,21 11,17 14,23 17,21 14,15 20,15" fill="#fff" stroke="#111" stroke-width="1.5"/><circle cx="27" cy="10" r="4" fill="#FCD34D"/></svg>`,
              fps: `<svg width="36" height="26" viewBox="0 0 36 26" fill="none"><rect x="4" y="6" width="12" height="12" rx="2" fill="#7e838c"/><path d="M26 5v6M26 15v6M19 13h4M29 13h4" stroke="#6EE7B7" stroke-width="2" stroke-linecap="round"/></svg>`,
              pvp: `<svg width="34" height="28" viewBox="0 0 34 28" fill="none"><circle cx="17" cy="14" r="8" stroke="#6EE7B7" stroke-width="1.8"/><path d="M17 2v6M17 20v6M5 14h6M23 14h6" stroke="#6EE7B7" stroke-width="1.8" stroke-linecap="round"/></svg>`,
              cross: `<svg width="28" height="28" viewBox="0 0 28 28"><path d="M14 4v6M14 18v6M4 14h6M18 14h6" stroke="#6EE7B7" stroke-width="2.2" stroke-linecap="round"/></svg>`,
              dot: `<svg width="28" height="28" viewBox="0 0 28 28"><circle cx="14" cy="14" r="5" fill="#fff" stroke="#000" stroke-width="2"/></svg>`,
              ring: `<svg width="28" height="28" viewBox="0 0 28 28"><circle cx="14" cy="14" r="8" fill="none" stroke="#fff" stroke-width="2"/><circle cx="14" cy="14" r="2" fill="#60A5FA"/></svg>`,
              arrow: `<svg width="28" height="28" viewBox="0 0 28 28"><polygon points="6,3 6,21 11,17 14,23 17,21 14,15 20,15" fill="#e5e7eb" stroke="#000" stroke-width="1.8"/></svg>`,
              shift: `<svg width="28" height="28" viewBox="0 0 28 28"><circle cx="14" cy="14" r="9" fill="#0d0d10" stroke="#f4f4f5" stroke-width="2"/><circle cx="14" cy="14" r="2.5" fill="#fff"/></svg>`,
              blocks: `<svg width="34" height="26" viewBox="0 0 34 26"><rect x="3" y="4" width="12" height="8" rx="1.5" fill="#9ca3af"/><rect x="19" y="4" width="12" height="8" rx="1.5" fill="#6b7280"/><rect x="3" y="15" width="12" height="8" rx="1.5" fill="#6b7280"/><rect x="19" y="15" width="12" height="8" rx="1.5" fill="#9ca3af"/></svg>`,
              darkblocks: `<svg width="34" height="26" viewBox="0 0 34 26"><rect x="3" y="4" width="12" height="8" rx="1.5" fill="#2d2f38"/><rect x="19" y="4" width="12" height="8" rx="1.5" fill="#1e1f26"/><rect x="3" y="15" width="12" height="8" rx="1.5" fill="#1e1f26"/><rect x="19" y="15" width="12" height="8" rx="1.5" fill="#2d2f38"/></svg>`,
              stars: `<svg width="38" height="26" viewBox="0 0 38 26"><circle cx="7" cy="7" r="1.4" fill="#fff"/><circle cx="18" cy="5" r="1.8" fill="#dbeafe"/><circle cx="30" cy="9" r="1.2" fill="#fff"/><circle cx="12" cy="18" r="1.5" fill="#fff"/><circle cx="26" cy="20" r="1.6" fill="#bfdbfe"/><circle cx="33" cy="15" r="1" fill="#fff"/></svg>`,
              sunset: `<svg width="38" height="26" viewBox="0 0 38 26"><circle cx="19" cy="18" r="8" fill="#f59e0b" opacity="0.85"/><line x1="2" y1="20" x2="36" y2="20" stroke="#fde68a" stroke-width="1.5" opacity="0.6"/></svg>`
            };
            return (state.modsLib || []).filter(it => (state.modLibCat || "Все") === "Все" || it.cat === state.modLibCat).map(it => {
              const installed = list.some(m => (m.folderName || "").toLowerCase() === `lib_${it.id}`.toLowerCase());
              return `
              <div class="opt-card" style="padding:11px;gap:9px">
                <div style="display:flex;align-items:center;gap:10px">
                  <div style="width:48px;height:44px;border-radius:10px;background:#0D0D11;border:1px solid var(--border-strong);display:grid;place-items:center;flex-shrink:0">${svgs[it.icon] || svgs.fps}</div>
                  <div style="min-width:0;flex:1">
                    <div style="font-size:12px;font-weight:700;display:flex;align-items:center;gap:4px;flex-wrap:wrap">
                      ${esc(it.name)}
                      ${it.safe ? `` : `<span class="tag-risk" title="Меняет файлы текстур клиента">ОСТОРОЖНО</span>`}
                    </div>
                    <div class="set-sub" style="margin-top:2px">${esc(it.desc)}</div>
                  </div>
                </div>
                <button class="btn btn-sm ${installed ? "btn-ok" : "btn-primary"} w-full" data-lib-inst="${esc(it.id)}">${installed ? "Обновить мод" : "Установить"}</button>
              </div>`;
            }).join("") || `<div class="card-desc">Загружаем библиотеку модов...</div>`;
          })()}
        </div>
      </div>

      <div class="grid-2">
        <div class="card">
          <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-mods"/></svg>Звук смерти и Текстуры</div></div>
          <div class="set-row">
            <div><div class="set-name">Звук смерти (ouch.ogg)</div><div class="set-sub">2006 «Oof» или свой файл</div></div>
            <div class="flex-row" style="gap:6px">
              <div class="seg-bar">
                ${[["default","Стандарт"],["oof","Classic Oof"],["custom","Свой"]].map(([id,l]) =>
                  `<button class="seg-btn ${mc.deathSoundMode === id ? "active" : ""}" data-ds="${id}">${l}</button>`).join("")}
              </div>
              ${mc.deathSoundMode !== "default" ? `<button class="btn btn-sm btn-ok" id="mod-play-snd" title="Прослушать звук"><svg class="ic-sm"><use href="#i-vol"/></svg></button>` : ""}
            </div>
          </div>
          ${mc.deathSoundMode === "custom" ? `
            <div class="flex-row" style="margin:8px 0;gap:7px">
              <input class="input mono" style="flex:1" readonly value="${esc(mc.customDeathSoundPath || "Не выбран")}"/>
              <button class="btn btn-sm" id="mod-pick-sound">Выбрать</button>
            </div>` : ""}
          <div class="set-row">
            <div><div class="set-name">Smooth Plastic (без текстур) <span class="tag-risk" title="Осторожно — скрывает папку PlatformContent/pc/textures клиента">ОСТОРОЖНО</span></div><div class="set-sub">Убирает тяжёлые материалы для макс FPS</div></div>
            <label class="switch"><input type="checkbox" id="mod-notex" ${mc.smoothNoTextures ? "checked" : ""}><span></span></label>
          </div>
          <div class="set-row">
            <div><div class="set-name">Свой ShiftLock курсор</div><div class="set-sub">${esc(mc.customShiftlockPath ? mc.customShiftlockPath.split(/[\\/]/).pop() : "Стандартный")}</div></div>
            <div class="flex-row" style="gap:6px">
              <button class="btn btn-sm" id="mod-pick-sl">PNG</button>
              ${mc.customShiftlockPath ? `<button class="btn btn-sm btn-danger" id="mod-clr-sl">×</button>` : ""}
            </div>
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-palette"/></svg>Небо (Skybox Studio)</div></div>
          <div class="grid-3">
            ${skies.map(s => `
              <div class="opt-card ${mc.skyboxPreset === s.id ? "selected" : ""}" data-sky="${s.id}" style="padding:9px">
                <div style="height:30px;border-radius:8px;background:${s.grad};border:1px solid rgba(255,255,255,0.14)"></div>
                <div style="font-size:11.5px;font-weight:600">${s.name}</div>
              </div>`).join("")}
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Студия курсоров</div></div>
        <div class="grid-3">
          ${cursors.map(c => `
            <div class="opt-card ${mc.cursorPreset === c.id ? "selected" : ""}" data-cur="${c.id}" style="flex-direction:row;align-items:center;gap:11px">
              <div class="cursor-preview">${c.svg}</div>
              <div style="min-width:0"><div style="font-weight:600;font-size:12.5px">${c.name}</div><div class="set-sub">${esc(c.sub)}</div></div>
            </div>`).join("")}
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-folder"/></svg>Слоистые модпаки (${list.length})</div>
          <div class="flex-row" style="gap:7px">
            <button class="btn btn-sm" id="mod-open-dir"><svg class="ic-sm"><use href="#i-folder"/></svg>Папка</button>
            <button class="btn btn-sm" id="mod-import-zip"><svg class="ic-sm"><use href="#i-dl"/></svg>Импорт .ZIP</button>
            <button class="btn btn-sm btn-primary" id="mod-create"><svg class="ic-sm"><use href="#i-plus"/></svg>Создать</button>
          </div>
        </div>
        <div class="stack">
          ${list.map((m, idx) => `
            <div class="flex-between" style="padding:10px 12px;border:1px solid var(--border);background:var(--bg-elev);border-radius:10px">
              <div class="flex-row" style="gap:10px">
                <label class="switch sm"><input type="checkbox" data-mod-en="${esc(m.id)}" ${m.enabled ? "checked" : ""}><span></span></label>
                <div>
                  <div class="flex-row" style="gap:7px">
                    <strong>${esc(m.name)}</strong>
                    <span class="badge">${m.fileCount} файлов · ${fmtBytes(m.sizeBytes)}</span>
                    ${m.conflicts?.length ? `<span class="badge badge-warn">Конфликт: ${m.conflicts.length}</span>` : ""}
                  </div>
                  <div class="mono" style="font-size:10.5px;color:var(--text-3)">Слой #${idx + 1} · Mods/${esc(m.folderName)}</div>
                </div>
              </div>
              <div class="flex-row" style="gap:5px">
                ${idx > 0 ? `<button class="btn btn-sm" data-mod-mv="${idx}" data-dir="-1">↑</button>` : ""}
                ${idx < list.length - 1 ? `<button class="btn btn-sm" data-mod-mv="${idx}" data-dir="1">↓</button>` : ""}
                <button class="btn btn-sm btn-danger" data-mod-del="${esc(m.id)}"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
              </div>
            </div>`).join("") || `<div class="card-desc">Модпаков пока нет. Импортируйте .ZIP модпак или перенесите моды из Bloxstrap/Fishstrap во вкладке «Мой ПК».</div>`}
        </div>
      </div>`;

    root.querySelector("#mod-master").onchange = (e) => { mc.enabled = e.target.checked; A().saveConfig(); };
    root.querySelectorAll("[data-mlcat]").forEach(b => b.onclick = () => { state.modLibCat = b.dataset.mlcat; A().renderView(); });
    root.querySelector("#mod-open-gb").onclick = () => A().invoke("system.openPath", { path: "https://gamebanana.com/games/5675" });
    root.querySelectorAll("[data-lib-inst]").forEach(b => b.onclick = async () => {
      A().toast("Устанавливаем мод...", "info");
      const r = await A().invoke("mods.installLib", { id: b.dataset.libInst });
      A().toast(r.message || "Готово", r.ok ? "ok" : "err");
      A().refreshMods();
    });
    root.querySelector("#mod-notex").onchange = (e) => { mc.smoothNoTextures = e.target.checked; A().saveConfig(); };
    root.querySelector("#mod-apply-now").onclick = async () => {
      await A().saveConfig(true);
      const r = await A().invoke("mods.apply");
      A().toast(r.ok ? `Моды применены (файлов: ${r.stagedFiles})` : r.message, r.ok ? "ok" : "err");
    };
    root.querySelectorAll("[data-ds]").forEach(b => b.onclick = () => { mc.deathSoundMode = b.dataset.ds; A().saveConfig(); A().renderView(); });
    const playSnd = root.querySelector("#mod-play-snd");
    if (playSnd) playSnd.onclick = async () => {
      await A().saveConfig(true);
      const r = await A().invoke("mods.previewDeathSound");
      if (!r.ok) return A().toast(r.message, "warn");
      try { new Audio(r.url).play(); A().toast("Воспроизведение звука смерти...", "info"); } catch { A().toast("Не удалось воспроизвести формат", "err"); }
    };
    const ps = root.querySelector("#mod-pick-sound");
    if (ps) ps.onclick = async () => { const r = await A().invoke("mods.pickAsset", { kind: "sound" }); if (r.ok) { mc.customDeathSoundPath = r.path; A().saveConfig(); A().renderView(); } };
    root.querySelector("#mod-pick-sl").onclick = async () => { const r = await A().invoke("mods.pickAsset", { kind: "shiftlock" }); if (r.ok) { mc.customShiftlockPath = r.path; A().saveConfig(); A().renderView(); } };
    const csl = root.querySelector("#mod-clr-sl"); if (csl) csl.onclick = () => { mc.customShiftlockPath = ""; A().saveConfig(); A().renderView(); };
    root.querySelectorAll("[data-sky]").forEach(c => c.onclick = () => { mc.skyboxPreset = c.dataset.sky; A().saveConfig(); A().renderView(); });
    root.querySelectorAll("[data-cur]").forEach(c => c.onclick = async () => {
      if (c.dataset.cur === "custom") { const r = await A().invoke("mods.pickAsset", { kind: "cursor" }); if (!r.ok) return; mc.customCursorPath = r.path; }
      mc.cursorPreset = c.dataset.cur; A().saveConfig(); A().renderView();
    });
    root.querySelector("#mod-open-dir").onclick = () => A().invoke("system.openPath", { path: "mods" });
    root.querySelector("#mod-import-zip").onclick = async () => {
      const r = await A().invoke("mods.importZip");
      if (r.ok) { A().toast(r.message, "ok"); A().refreshMods(); } else if (!r.cancelled) A().toast(r.message, "err");
    };
    root.querySelector("#mod-create").onclick = () => {
      A().openModal(`<div class="card-head"><div class="card-title">Новый мод</div></div><div class="stack"><input class="input w-full" id="nm-name" placeholder="Название папки мода"/><div class="flex-row" style="justify-content:flex-end"><button class="btn" id="nm-c">Отмена</button><button class="btn btn-primary" id="nm-ok">Создать</button></div></div>`);
      document.getElementById("nm-c").onclick = A().closeModal;
      document.getElementById("nm-ok").onclick = async () => {
        const n = document.getElementById("nm-name").value.trim(); if (!n) return;
        const r = await A().invoke("mods.create", { name: n });
        A().closeModal(); A().toast(r.ok ? "Мод создан" : r.message, r.ok ? "ok" : "err"); A().refreshMods();
      };
    };
    root.querySelectorAll("[data-mod-en]").forEach(ch => ch.onchange = () => { const e = mc.entries.find(x => x.id === ch.dataset.modEn); if (e) { e.enabled = ch.checked; A().saveConfig(true); A().refreshMods(); } });
    root.querySelectorAll("[data-mod-mv]").forEach(b => b.onclick = () => {
      const i = parseInt(b.dataset.modMv, 10), d = parseInt(b.dataset.dir, 10);
      mc.entries.sort((a, x) => a.priority - x.priority);
      const tmp = mc.entries[i]; mc.entries[i] = mc.entries[i + d]; mc.entries[i + d] = tmp;
      mc.entries.forEach((m, idx) => m.priority = idx); A().saveConfig(true); A().refreshMods();
    });
    root.querySelectorAll("[data-mod-del]").forEach(b => b.onclick = async () => { await A().invoke("mods.delete", { id: b.dataset.modDel }); A().refreshMods(); });
  }

  // 7. SERVERS, MULTI-INSTANCE, DISCORD RPC & LAUNCH HOOKS
  function servers(root) {
    const { state } = A();
    const ses = state.session || {}, tel = state.telemetry, ic = state.config.integrations;
    const sb = state.serverBrowseData;
    const prevDetails = ic.discordCustomDetails || (ic.discordShowGame ? `Playing ${ses.gameName || "Blox Fruits"}` : "Playing Roblox");
    const prevState = ic.discordCustomState || (ic.discordShowServerRegion ? "Frankfurt, Germany (32ms)" : "Lumi Launcher");

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-globe"/></svg>Серверы, Мульти-окна и Discord</div>
          <div class="page-sub">Геолокация сервера, браузер публичных комнат, Multi-Instance, Discord RPC и автозапуск утилит</div>
        </div>
        <div class="page-actions">
          <button class="btn btn-sm btn-ok" id="srv-best-hop" title="Найти и перейти на сервер с самым низким пингом"><svg class="ic-sm"><use href="#i-bolt"/></svg>Лучший пинг</button>
          <button class="btn btn-sm btn-primary" id="srv-spawn-new"><svg class="ic-sm"><use href="#i-plus"/></svg>Новое окно Roblox</button>
          ${tel.isRunning ? `<button class="btn btn-sm btn-danger" id="srv-kill">Закрыть все (${tel.instanceCount})</button>` : ""}
        </div>
      </div>

      <div class="seg-bar">
        <button class="seg-btn ${state.serverSubTab === "live" ? "active" : ""}" data-ssub="live">Сессия и Серверы</button>
        <button class="seg-btn ${state.serverSubTab === "overlay" ? "active" : ""}" data-ssub="overlay">Игровой Оверлей (HUD)</button>
        <button class="seg-btn ${state.serverSubTab === "discord" ? "active" : ""}" data-ssub="discord">Discord RPC и Хуки</button>
      </div>

      ${state.serverSubTab === "live" ? `
      <div class="grid-2">
        <div class="card accent-frame">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-globe"/></svg>Текущая сессия</div>
            <span class="badge ${ses.isRunning ? "badge-live" : ""}">${ses.isRunning ? `ONLINE · PID ${ses.mainPid}` : "OFFLINE"}</span>
          </div>
          ${ses.isRunning ? `
            <div class="flex-row" style="gap:12px;margin-bottom:10px">
              ${ses.thumbnailUrl ? `<img class="game-thumb" style="width:54px;height:54px" src="${esc(ses.thumbnailUrl)}"/>` : `<div class="game-thumb" style="width:54px;height:54px">R</div>`}
              <div>
                <div style="font-size:15px;font-weight:700">${esc(ses.gameName || "Roblox")}</div>
                <div class="mono" style="font-size:11px;color:var(--accent)">${esc(ses.serverCity || "Определяем регион...")}${ses.serverCountry ? ", " + esc(ses.serverCountry) : ""} ${ses.serverPingMs > 0 ? `· ${ses.serverPingMs}ms` : ""}</div>
                <div class="mono" style="font-size:10.5px;color:var(--text-3)">IP ${esc(ses.serverIp || "—")} · Place ${ses.placeId || "—"}</div>
              </div>
            </div>
            <div class="flex-row" style="gap:7px;flex-wrap:wrap">
              ${ses.placeId > 0 ? `<button class="btn btn-sm btn-primary" id="srv-rejoin">Перезайти</button>` : ""}
              ${ses.placeId > 0 ? `<button class="btn btn-sm btn-ok" id="srv-hop">Сменить сервер</button>` : ""}
              ${ses.placeId > 0 ? `<button class="btn btn-sm" id="srv-copy-link"><svg class="ic-sm"><use href="#i-copy"/></svg>Ссылка</button>` : ""}
            </div>
          ` : `<div class="card-desc">Запустите игру — здесь появится карточка плейса, страна/город сервера, IP и пинг.</div>`}
        </div>

        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-versions"/></svg>Серверы и Уведомления</div>
            <span class="badge ${state.multiInstanceActive ? "badge-live" : ""}">${state.multiInstanceActive ? "MULTI ON" : "SINGLE"}</span>
          </div>
          <div class="set-row"><div><div class="set-name">Отслеживание серверов и истории</div></div><label class="switch"><input type="checkbox" id="srv-track" ${ic.activityTracking ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Уведомление о регионе и пинге</div></div><label class="switch"><input type="checkbox" id="srv-toast" ${ic.serverJoinToast ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Автоперезаход при вылете</div><div class="set-sub">Если Roblox внезапно закрылся — вернёт в ту же игру</div></div><label class="switch"><input type="checkbox" id="srv-autorejoin" ${ic.autoRejoinEnabled ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Поиск лучшего пинга</div><div class="set-sub">При высоком пинге предложит перейти на более быстрый сервер</div></div><label class="switch"><input type="checkbox" id="srv-bestping" ${ic.autoBestPingSuggest !== false ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Всегда лучший пинг (из браузера)</div><div class="set-sub">При клике Play на roblox.com сразу закидывает на сервер с мин. пингом</div></div><label class="switch"><input type="checkbox" id="srv-bestbrowser" ${ic.alwaysBestPingFromBrowser ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Порог высокого пинга</div><div class="set-sub">Свыше этого значения ищем замену</div></div>
            <select class="select" id="srv-maxping">${[60,80,100,120,150,180].map(v => `<option value="${v}" ${(ic.maxAcceptablePingMs || 120) === v ? "selected" : ""}>${v} мс</option>`).join("")}</select>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-globe"/></svg>Пинг-Радар регионов Roblox</div>
          <button class="btn btn-sm btn-primary" id="srv-radar-btn"><svg class="ic-sm"><use href="#i-refresh"/></svg>Замерить пинг</button>
        </div>
        ${state.pingRegions ? `
          <div class="radar-grid">
            ${state.pingRegions.map((rg, i) => `
              <div class="radar-card" style="${i === 0 && rg.pingMs > 0 ? "border-color:rgba(52,211,153,0.55)" : ""}">
                <div><div style="font-weight:600;font-size:12px">${esc(rg.city)}</div><div class="set-sub">${esc(rg.region)}</div></div>
                <span class="badge ${rg.pingMs > 0 && rg.pingMs < 60 ? "badge-live" : rg.pingMs > 0 && rg.pingMs < 130 ? "badge-warn" : "badge-err"}">${rg.pingMs > 0 ? rg.pingMs + " ms" : "N/A"}</span>
              </div>`).join("")}
          </div>` : `<div class="card-desc">Проверьте реальный пинг до 9 регионов (Европа, США, Азия), чтобы знать лучшие серверы для вашего интернета.</div>`}
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-search"/></svg>Браузер публичных серверов и Приватный вход</div>
          <div class="flex-row" style="gap:7px">
            <input class="input" id="sb-pid" value="${esc(state.serverBrowsePlaceId)}" placeholder="Название игры, PlaceId или ссылка..." style="width:225px"/>
            <select class="select" id="sb-sort">
              <option value="Ping" ${state.serverBrowseSort === "Ping" ? "selected" : ""}>Лучший пинг (мин. → макс.)</option>
              <option value="Asc" ${state.serverBrowseSort === "Asc" ? "selected" : ""}>Пустые серверы</option>
              <option value="Desc" ${state.serverBrowseSort === "Desc" ? "selected" : ""}>Полные серверы</option>
            </select>
            <button class="btn btn-primary" id="sb-go"><svg class="ic-sm"><use href="#i-search"/></svg>Найти</button>
          </div>
        </div>
        <div class="set-sub" style="margin-bottom:8px">Сортировка по доступным метаданным задержки Roblox (точный RTT зависит от маршрута вашего провайдера/VPN).</div>
        <div class="flex-row" style="margin-bottom:10px;gap:6px">
          <input class="input mono" id="sb-job-direct" style="flex:1" placeholder="Прямой вход по JobId или коду приватного сервера (linkCode)..."/>
          <button class="btn btn-sm" id="sb-join-direct">Подключиться</button>
        </div>
        ${sb ? `
          <div class="flex-row" style="margin-bottom:10px;gap:9px">
            ${sb.game?.thumbnailUrl ? `<img class="game-thumb" style="width:34px;height:34px" src="${esc(sb.game.thumbnailUrl)}"/>` : ""}
            <strong>${esc(sb.game?.name || "")}</strong> <span class="badge">${(sb.game?.playing || 0).toLocaleString()} онлайн</span>
          </div>
          <div class="tbl-wrap" style="max-height:270px">
            <table class="tbl">
              <thead><tr><th>JobId</th><th>Игроки</th><th>FPS</th><th>Пинг</th><th style="text-align:right">Вход</th></tr></thead>
              <tbody>
                ${(sb.servers || []).map(s => `<tr>
                  <td class="mono" style="font-size:11px">${esc(s.id)}</td>
                  <td class="mono">${s.playing} / ${s.maxPlayers}</td>
                  <td class="mono" style="color:${s.fps >= 55 ? "var(--ok)" : "var(--warn)"}">${s.fps}</td>
                  <td class="mono" style="color:${s.ping < 80 ? "var(--ok)" : s.ping < 140 ? "var(--warn)" : "var(--err)"}">${s.ping} ms</td>
                  <td style="text-align:right"><button class="btn btn-sm btn-primary" data-join-job="${esc(s.id)}">Войти</button></td>
                </tr>`).join("") || `<tr><td colspan="5" style="text-align:center;color:var(--text-3)">Серверы не найдены</td></tr>`}
              </tbody>
            </table>
          </div>` : `<div class="card-desc">Введите PlaceId или вставьте ссылку с roblox.com — выберите пустой сервер с лучшим пингом и зайдите в 1 клик.</div>`}
      </div>` : state.serverSubTab === "overlay" ? (() => {
        const ov = state.config.overlay || (state.config.overlay = { enabled: false, position: "top-left", layout: "horizontal", style: "mono", opacity: 82, fontSize: 12, showFps: true, showPing: true, showCpu: true, showRam: true, showRegion: true, showSessionTime: false, showClock: false, showGame: false });
        if (ov.opacity > 0 && ov.opacity <= 1) ov.opacity = Math.round(ov.opacity * 100);
        const opVal = Math.max(30, Math.min(100, Math.round(ov.opacity || 82)));
        const posList = [["top-left", "Сверху слева"], ["top-center", "Сверху по центру"], ["top-right", "Сверху справа"], ["bottom-left", "Снизу слева"], ["bottom-right", "Снизу справа"]];
        const styList = [["mono", "Obsidian Mono"], ["glass", "Dark Glass"], ["minimal", "Minimal"]];
        return `
      <div class="grid-2">
        <div class="card accent-frame">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-eye"/></svg>Игровой HUD-Оверлей поверх Roblox</div>
            <label class="switch"><input type="checkbox" id="ov-en" ${ov.enabled ? "checked" : ""}><span></span></label>
          </div>
          <div class="card-desc" style="margin-bottom:10px">Нативный прозрачный оверлей поверх окна Roblox (пропускает клики мыши, 0% лагов). Появляется автоматически при запуске игры.</div>
          <div class="set-row">
            <div><div class="set-name">Показать предпросмотр прямо сейчас</div><div class="set-sub">Увидеть реальный HUD на экране без запуска Roblox</div></div>
            <label class="switch sm"><input type="checkbox" id="ov-prev" ${A().getOverlayPreview() ? "checked" : ""}><span></span></label>
          </div>
          <div class="set-row">
            <div><div class="set-name">Разблокировать перетаскивание мышкой</div><div class="set-sub">Включите, чтобы подвинуть оверлей куда угодно на экране</div></div>
            <div class="flex-row" style="gap:6px">
              <button class="btn btn-sm" id="ov-reset-pos">Сбросить</button>
              <label class="switch sm"><input type="checkbox" id="ov-drag" ${ov.unlockDrag ? "checked" : ""}><span></span></label>
            </div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Позиция на экране</div></div>
            <select class="select" id="ov-pos">${posList.map(([v, l]) => `<option value="${v}" ${ov.position === v ? "selected" : ""}>${l}</option>`).join("")}</select>
          </div>
          <div class="set-row">
            <div><div class="set-name">Ориентация</div></div>
            <select class="select" id="ov-lay">
              <option value="horizontal" ${ov.layout === "horizontal" ? "selected" : ""}>Горизонтальная полоса</option>
              <option value="vertical" ${ov.layout === "vertical" ? "selected" : ""}>Вертикальная колонка</option>
            </select>
          </div>
          <div class="set-row">
            <div><div class="set-name">Стиль оформления</div></div>
            <select class="select" id="ov-sty">${styList.map(([v, l]) => `<option value="${v}" ${ov.style === v ? "selected" : ""}>${l}</option>`).join("")}</select>
          </div>
          <div class="set-row">
            <div><div class="set-name">Прозрачность</div><div class="mono set-sub" id="ov-op-v">${opVal}%</div></div>
            <input type="range" class="range" id="ov-op" min="30" max="100" value="${opVal}" style="width:140px"/>
          </div>
          <div class="set-row">
            <div><div class="set-name">Размер текста</div><div class="mono set-sub" id="ov-fs-v">${ov.fontSize || 12} px</div></div>
            <input type="range" class="range" id="ov-fs" min="10" max="18" value="${ov.fontSize || 12}" style="width:140px"/>
          </div>
          <div class="set-row">
            <div><div class="set-name">Цвет цифр</div></div>
            <div class="flex-row" style="gap:6px">
              ${["#F4F4F5", "#6EE7B7", "#60A5FA", "#FCD34D", "#F87171"].map(col =>
                `<button class="btn btn-sm" data-ovcol="${col}" style="width:24px;height:24px;padding:0;border-radius:7px;background:${col};border:${(ov.accentColor || "#F4F4F5") === col ? "2px solid #fff" : "1px solid rgba(255,255,255,0.2)"}"></button>`).join("")}
            </div>
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-bolt"/></svg>Отображаемые метрики</div></div>
          <div class="set-row"><div><div class="set-name">FPS (кадры в секунду)</div><div class="set-sub">Цель / текущая частота кадров</div></div><label class="switch sm"><input type="checkbox" data-ovb="showFps" ${ov.showFps ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Пинг до сервера (ms)</div></div><label class="switch sm"><input type="checkbox" data-ovb="showPing" ${ov.showPing ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Загрузка CPU (%)</div></div><label class="switch sm"><input type="checkbox" data-ovb="showCpu" ${ov.showCpu ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Память Roblox / RAM</div></div><label class="switch sm"><input type="checkbox" data-ovb="showRam" ${ov.showRam ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Регион сервера (город)</div></div><label class="switch sm"><input type="checkbox" data-ovb="showRegion" ${ov.showRegion ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Таймер игровой сессии</div></div><label class="switch sm"><input type="checkbox" data-ovb="showSessionTime" ${ov.showSessionTime ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Текущее время (часы)</div></div><label class="switch sm"><input type="checkbox" data-ovb="showClock" ${ov.showClock ? "checked" : ""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Название текущей игры</div></div><label class="switch sm"><input type="checkbox" data-ovb="showGame" ${ov.showGame ? "checked" : ""}><span></span></label></div>
        </div>
      </div>`;
      })() : `
      <div class="grid-2">
        <div class="card">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-plug"/></svg>Discord Rich Presence</div>
            <div class="flex-row" style="gap:6px">
              <span class="badge ${state.telemetry.discordConnected ? "badge-live" : ""}">${state.telemetry.discordConnected ? "ONLINE" : "STANDBY"}</span>
              <button class="btn btn-sm" id="dc-reconn">Подключить</button>
            </div>
          </div>
          <div class="set-row"><div><div class="set-name">Включить Discord RPC</div></div><label class="switch"><input type="checkbox" data-icb="discordRpcEnabled" ${ic.discordRpcEnabled?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Показывать игру</div></div><label class="switch"><input type="checkbox" data-icb="discordShowGame" ${ic.discordShowGame?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Показывать город и пинг</div></div><label class="switch"><input type="checkbox" data-icb="discordShowServerRegion" ${ic.discordShowServerRegion?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Кнопка «Join Server»</div></div><label class="switch"><input type="checkbox" data-icb="discordShowJoinButton" ${ic.discordShowJoinButton?"checked":""}><span></span></label></div>
          <div class="stack" style="margin-top:9px">
            <input class="input w-full" id="dc-det" value="${esc(ic.discordCustomDetails)}" placeholder="Своя верхняя строка статуса..."/>
            <input class="input w-full" id="dc-st" value="${esc(ic.discordCustomState)}" placeholder="Своя нижняя строка статуса..."/>
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title">Предпросмотр в Discord</div></div>
          <div class="dc-card">
            <div class="dc-title">Играет в игру</div>
            <div class="dc-body">
              <div class="dc-art"><img src="https://aetherapp.local/zero.png?v=64" style="width:52px;height:52px;border-radius:10px"/></div>
              <div>
                <div style="font-weight:700;font-size:14px">Roblox · Lumi Launcher</div>
                <div style="font-size:12.5px;color:#DBDEE1;margin-top:2px">${esc(prevDetails)}</div>
                <div style="font-size:12px;color:#B5BAC1">${esc(prevState)}</div>
                <div style="font-size:11.5px;color:#949BA4;margin-top:2px">00:14:28 прошло</div>
              </div>
            </div>
            ${ic.discordShowJoinButton ? `<div class="dc-btns"><div class="dc-btn">View Experience</div><div class="dc-btn">Join Server</div></div>` : ""}
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-terminal"/></svg>Автозапуск программ с Roblox (Launch Hooks)</div>
          <button class="btn btn-sm btn-primary" id="hk-add"><svg class="ic-sm"><use href="#i-plus"/></svg>Добавить</button>
        </div>
        <div class="stack">
          ${(ic.hooks || []).map((h, i) => `
            <div class="flex-between" style="padding:9px 12px;background:var(--bg-elev);border:1px solid var(--border);border-radius:10px">
              <div class="flex-row" style="gap:10px">
                <label class="switch sm"><input type="checkbox" data-hk-en="${i}" ${h.enabled ? "checked" : ""}><span></span></label>
                <div><strong>${esc(h.name)}</strong> ${h.autoCloseOnExit ? `<span class="badge badge-warn">Auto-Close</span>` : ""}<div class="mono" style="font-size:10.5px;color:var(--text-3)">${esc(h.path)}</div></div>
              </div>
              <button class="btn btn-sm btn-danger" data-hk-del="${i}"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
            </div>`).join("") || `<div class="card-desc">Добавьте FPS-оверлей, AHK-скрипт или любую утилиту для автозапуска вместе с игрой.</div>`}
        </div>
      </div>`}`;

    root.querySelector("#srv-spawn-new").onclick = () => A().launchRoblox();
    root.querySelector("#srv-best-hop").onclick = async () => {
      const lastHist = (state.config.history || []).find(h => h.placeId > 0);
      const pid = ses.placeId || parseInt(state.serverBrowsePlaceId, 10) || (lastHist ? lastHist.placeId : 0);
      if (!pid) return A().toast("Зайдите в игру или укажите PlaceId в поиске серверов", "warn");
      A().toast("Ищем сервер с самым низким пингом...", "info");
      const r = await A().invoke("servers.hop", { placeId: pid, excludeJobId: ses.jobId || "" });
      A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
    };
    const kb = root.querySelector("#srv-kill"); if (kb) kb.onclick = async () => { await A().invoke("launcher.killAll"); A().toast("Процессы закрыты", "warn"); };
    root.querySelectorAll("[data-ssub]").forEach(b => b.onclick = () => { state.serverSubTab = b.dataset.ssub; A().renderView(); });

    if (state.serverSubTab === "live") {
      const rj = root.querySelector("#srv-rejoin"); if (rj) rj.onclick = () => A().launchRoblox({ placeId: ses.placeId, jobId: ses.jobId });
      const hp = root.querySelector("#srv-hop"); if (hp) hp.onclick = async () => {
        A().toast("Ищем свободный сервер с низким пингом...", "info");
        const r = await A().invoke("servers.hop", { placeId: ses.placeId, excludeJobId: ses.jobId || "" });
        A().toast(r.message || "Готово", r.ok ? "ok" : "warn");
      };
      const cl = root.querySelector("#srv-copy-link"); if (cl) cl.onclick = () => { navigator.clipboard.writeText(`roblox://experiences/start?placeId=${ses.placeId}&gameInstanceId=${ses.jobId}`); A().toast("Deep Link скопирован!", "ok"); };
      root.querySelector("#srv-track").onchange = (e) => { ic.activityTracking = e.target.checked; A().saveConfig(); };
      root.querySelector("#srv-toast").onchange = (e) => { ic.serverJoinToast = e.target.checked; A().saveConfig(); };
      root.querySelector("#srv-autorejoin").onchange = (e) => { ic.autoRejoinEnabled = e.target.checked; A().saveConfig(); A().toast(e.target.checked ? "Автоперезаход включён" : "Автоперезаход выключен", "ok"); };
      root.querySelector("#srv-bestping").onchange = (e) => { ic.autoBestPingSuggest = e.target.checked; A().saveConfig(); A().toast(e.target.checked ? "Поиск лучшего пинга включён" : "Поиск лучшего пинга выключен", "ok"); };
      root.querySelector("#srv-bestbrowser").onchange = (e) => { ic.alwaysBestPingFromBrowser = e.target.checked; A().saveConfig(); A().toast(e.target.checked ? "Запуск из браузера теперь ищет лучший пинг" : "Стандартный подбор сервера из браузера", "ok"); };
      root.querySelector("#srv-maxping").onchange = (e) => { ic.maxAcceptablePingMs = parseInt(e.target.value, 10) || 120; A().saveConfig(); };
      root.querySelector("#srv-radar-btn").onclick = async () => {
        A().toast("Замеряем пинг до 9 регионов...", "info");
        const r = await A().invoke("servers.pingRegions");
        state.pingRegions = r.regions || [];
        A().renderView();
      };
      root.querySelector("#sb-join-direct").onclick = () => {
        const pid = A().parsePlaceInput(root.querySelector("#sb-pid").value);
        const code = root.querySelector("#sb-job-direct").value.trim();
        if (!pid || !code) return A().toast("Укажите PlaceId и JobId / код приватного сервера", "warn");
        const isGuid = /^[0-9a-f\-]{20,}$/i.test(code);
        A().launchRoblox(isGuid ? { placeId: pid, jobId: code } : { placeId: pid, privateCode: code });
      };
      root.querySelector("#sb-go").onclick = async () => {
        const raw = root.querySelector("#sb-pid").value.trim();
        let pid = A().parsePlaceInput(raw);
        if (!pid && raw) {
          A().toast(`Ищем игру «${raw}»...`, "info");
          const sr = await A().invoke("servers.searchGames", { query: raw });
          if (sr.games?.length) pid = sr.games[0].placeId;
        }
        if (!pid) return A().toast("Игра не найдена — введите PlaceId или название", "warn");
        state.serverBrowsePlaceId = String(pid); state.serverBrowseSort = root.querySelector("#sb-sort").value;
        const apiSort = state.serverBrowseSort === "Desc" ? "Desc" : "Asc";
        const res = await A().invoke("servers.browse", { placeId: pid, sort: apiSort });
        if (state.serverBrowseSort === "Ping" && Array.isArray(res?.servers)) {
          res.servers.sort((a, b) => (a.ping || 9999) - (b.ping || 9999));
        }
        state.serverBrowseData = res;
        A().renderView();
      };
      root.querySelectorAll("[data-join-job]").forEach(b => b.onclick = () => A().launchRoblox({ placeId: parseInt(state.serverBrowsePlaceId, 10), jobId: b.dataset.joinJob }));
    } else if (state.serverSubTab === "overlay") {
      const ov = state.config.overlay;
      const syncOv = async () => { await A().saveConfig(true); await A().invoke("overlay.sync", { preview: A().getOverlayPreview() }); };
      root.querySelector("#ov-en").onchange = (e) => { ov.enabled = e.target.checked; syncOv(); };
      root.querySelector("#ov-prev").onchange = (e) => { A().setOverlayPreview(e.target.checked); syncOv(); };
      root.querySelector("#ov-drag").onchange = (e) => { ov.unlockDrag = e.target.checked; if (ov.unlockDrag) { ov.enabled = true; A().setOverlayPreview(true); } syncOv(); A().renderView(); };
      root.querySelector("#ov-reset-pos").onclick = () => { ov.customX = -1; ov.customY = -1; syncOv(); A().toast("Позиция оверлея сброшена", "ok"); };
      root.querySelector("#ov-pos").onchange = (e) => { ov.position = e.target.value; ov.customX = -1; ov.customY = -1; syncOv(); };
      root.querySelector("#ov-lay").onchange = (e) => { ov.layout = e.target.value; syncOv(); };
      root.querySelector("#ov-sty").onchange = (e) => { ov.style = e.target.value; syncOv(); };
      root.querySelector("#ov-op").oninput = (e) => { ov.opacity = parseInt(e.target.value, 10); root.querySelector("#ov-op-v").textContent = e.target.value + "%"; syncOv(); };
      root.querySelector("#ov-fs").oninput = (e) => { ov.fontSize = parseInt(e.target.value, 10); root.querySelector("#ov-fs-v").textContent = e.target.value + " px"; syncOv(); };
      root.querySelectorAll("[data-ovb]").forEach(c => c.onchange = () => { ov[c.dataset.ovb] = c.checked; syncOv(); });
      root.querySelectorAll("[data-ovcol]").forEach(b => b.onclick = () => { ov.accentColor = b.dataset.ovcol; syncOv(); A().renderView(); });
    } else {
      root.querySelector("#dc-reconn").onclick = async () => { const r = await A().invoke("discord.reconnect"); A().toast(r.connected ? "Discord подключён!" : "Discord не найден", r.connected ? "ok" : "warn"); };
      root.querySelectorAll("[data-icb]").forEach(c => c.onchange = () => { ic[c.dataset.icb] = c.checked; A().saveConfig(); A().renderView(); });
      root.querySelector("#dc-det").oninput = (e) => { ic.discordCustomDetails = e.target.value; A().saveConfig(); };
      root.querySelector("#dc-st").oninput = (e) => { ic.discordCustomState = e.target.value; A().saveConfig(); };
      root.querySelector("#hk-add").onclick = () => {
        A().openModal(`<div class="card-head"><div class="card-title">Добавить программу</div></div><div class="stack"><input class="input w-full" id="h-name" placeholder="Название"/><div class="flex-row" style="gap:6px"><input class="input mono" id="h-path" style="flex:1" placeholder="Путь .exe/.bat"/><button class="btn btn-sm" id="h-browse">Обзор</button></div><input class="input w-full mono" id="h-args" placeholder="Аргументы"/><div class="flex-between"><span>Закрывать после выхода из Roblox</span><label class="switch sm"><input type="checkbox" id="h-auto"><span></span></label></div><div class="flex-row" style="justify-content:flex-end"><button class="btn" id="h-c">Отмена</button><button class="btn btn-primary" id="h-ok">Добавить</button></div></div>`);
        document.getElementById("h-c").onclick = A().closeModal;
        document.getElementById("h-browse").onclick = async () => { const r = await A().invoke("mods.pickAsset", { kind: "hook" }); if (r.ok) document.getElementById("h-path").value = r.path; };
        document.getElementById("h-ok").onclick = () => {
          const path = document.getElementById("h-path").value.trim(); if (!path) return;
          ic.hooks.push({ id: "h_" + Date.now().toString(36), name: document.getElementById("h-name").value.trim() || path.split(/[\\/]/).pop(), path, arguments: document.getElementById("h-args").value.trim(), delayMs: 0, enabled: true, autoCloseOnExit: document.getElementById("h-auto").checked });
          A().saveConfig(true); A().closeModal(); A().renderView();
        };
      };
      root.querySelectorAll("[data-hk-en]").forEach(c => c.onchange = () => { ic.hooks[parseInt(c.dataset.hkEn, 10)].enabled = c.checked; A().saveConfig(); });
      root.querySelectorAll("[data-hk-del]").forEach(b => b.onclick = () => { ic.hooks.splice(parseInt(b.dataset.hkDel, 10), 1); A().saveConfig(true); A().renderView(); });
    }
  }

  // 8. STYLE, SYSTEM & LOGS
  function settings(root) {
    const { state } = A();
    const ap = state.config.appearance, sys = state.config.system, proto = state.protocol || {};
    const themes = [
      { id: "carbon", name: "Carbon Mono", bg: "#070708", sf: "#131316", ac: "#F4F4F5" },
      { id: "zinc", name: "Obsidian Zinc", bg: "#09090B", sf: "#16161A", ac: "#D4D4D8" },
      { id: "stealth", name: "Pitch Stealth", bg: "#030304", sf: "#0C0C0F", ac: "#A1A1AA" },
      { id: "smoke", name: "Matte Smoke", bg: "#121214", sf: "#1F1F23", ac: "#E4E4E7" },
      { id: "slate", name: "Midnight Slate", bg: "#0A0D12", sf: "#161D28", ac: "#CBD5E1" },
      { id: "copper", name: "Copper Noir", bg: "#0C0A09", sf: "#1C1714", ac: "#D6A57C" },
      { id: "oled", name: "OLED Void", bg: "#020204", sf: "#0F1016", ac: "#E8ECF4" },
      { id: "graphite", name: "Graphite", bg: "#11131B", sf: "#1D2130", ac: "#7B8CFF" },
      { id: "tactical", name: "Amber", bg: "#0E100C", sf: "#1B1E17", ac: "#F5B041" },
      { id: "crimson", name: "Crimson", bg: "#0F0A0C", sf: "#1E1418", ac: "#F05A5A" },
      { id: "emerald", name: "Emerald", bg: "#080E0C", sf: "#12201B", ac: "#34D399" },
      { id: "aurora", name: "Midnight Aurora", bg: "#070C14", sf: "#111B2B", ac: "#38D9C0" },
      { id: "sakura", name: "Sakura Carbon", bg: "#100B0F", sf: "#1F151E", ac: "#F472B6" },
      { id: "porcelain", name: "Light", bg: "#EDF0F5", sf: "#FFFFFF", ac: "#2563EB" }
    ];
    const frames = [
      { id: "rounded", name: "Сочные скруглённые", sub: "Объёмный свет и мягкая рамка" },
      { id: "glow", name: "Живое свечение", sub: "Нежный акцентный контур" },
      { id: "glass", name: "Матовое стекло", sub: "Прозрачный blur-эффект" },
      { id: "etched", name: "Двойная рамка", sub: "Утопленный двойной контур" },
      { id: "flat", name: "Минимализм", sub: "Чистые плоскости без рамок" }
    ];
    const bgPresets = [
      { id: "silk_wave", name: "Шёлковая волна" },
      { id: "aurora_flow", name: "Полярная Аврора" },
      { id: "sunset_mesh", name: "Закатный шёлк" },
      { id: "cosmo_neon", name: "Космос и Неон" },
      { id: "glass_abstract", name: "Абстрактный матовый" }
    ];
    const livePalettes = [
      { id: "silk", name: "Шёлк", grad: "linear-gradient(135deg, #7DD3FC, #C4B5FD, #FBCFE8, #99F6E4)" },
      { id: "sunset", name: "Закат", grad: "linear-gradient(135deg, #FB923C, #F472B6, #C084FC)" },
      { id: "ocean", name: "Океан", grad: "linear-gradient(135deg, #38BDF8, #34D399, #60A5FA)" },
      { id: "aurora", name: "Аврора", grad: "linear-gradient(135deg, #2DD4BF, #818CF8, #A855F7)" },
      { id: "auto", name: "Авто", grad: "linear-gradient(135deg, var(--accent), #6366F1, #14B8A6)" }
    ];
    const curBgMode = ap.bgMode || "wave";
    const curPreset = ap.bgPreset || "silk_wave";
    const curPal = ap.livePalette || "silk";
    const curLiveInt = ap.liveIntensity ?? 65;
    const curWaveSpeed = ap.bgWaveSpeed ?? 100;
    const curBgBlur = ap.bgBlur ?? 12;
    const curBgBright = ap.bgBrightness ?? 85;
    const curGlassOp = ap.bgGlassOpacity ?? 72;
    const customFname = ap.bgCustomPath ? (ap.bgCustomPath.split(/[\\/]/).pop() || "") : "";
    const customUrl = customFname ? `https://zerobg.local/${encodeURIComponent(customFname)}` : "";
    const accents = ["#5B9BF5", "#34D399", "#F5B041", "#F05A5A", "#7B8CFF", "#38BDF8", "#F97316", "#A78BFA", "#EC4899"];
    const rbx = state.robloxLogData || { file: "", lines: [] };

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-palette"/></svg>Стиль, Система и Логи</div>
          <div class="page-sub">Гибкая кастомизация интерфейса, перехват протокола roblox-player:, бэкап и диагностика</div>
        </div>
        <div class="seg-bar">
          <button class="seg-btn ${state.config.language === "ru" ? "active" : ""}" data-lang="ru">RU</button>
          <button class="seg-btn ${state.config.language === "en" ? "active" : ""}" data-lang="en">EN</button>
        </div>
      </div>

      <div class="seg-bar">
        ${[["style","Оформление"],["system","Система и Бэкап"],["logs","Логи и Консоль"]].map(([id,l]) =>
          `<button class="seg-btn ${state.settingsSubTab === id ? "active" : ""}" data-stsub="${id}">${l}</button>`).join("")}
      </div>

      ${state.settingsSubTab === "style" ? `
      <div class="card">
        <div class="card-head" style="margin-bottom:12px">
          <div class="card-title"><svg class="ic"><use href="#i-palette"/></svg>Задний фон интерфейса</div>
          <div class="seg-bar">
            ${[["wave","Живая волна"],["preset","Готовые фоны"],["custom","Свой фон"],["solid","Без фона"]].map(([v,l]) =>
              `<button class="seg-btn ${curBgMode === v ? "active" : ""}" data-bg-mode="${v}">${l}</button>`).join("")}
          </div>
        </div>

        ${curBgMode === "wave" ? `
          <div class="flex-row" style="gap:7px;flex-wrap:wrap;margin-bottom:12px">
            <span class="label" style="margin-right:4px">Палитра:</span>
            ${livePalettes.map(pl => `
              <button class="pal-chip ${curPal === pl.id ? "active" : ""}" data-pal-pick="${pl.id}">
                <span class="pal-dot" style="background:${pl.grad}"></span>${pl.name}
              </button>`).join("")}
          </div>
          <div class="grid-2" style="gap:12px">
            <div class="bg-sl-item">
              <div class="flex-between"><span class="set-name">Скорость волны</span><span class="mono" id="ap-wspd-v">${curWaveSpeed}%</span></div>
              <input type="range" id="ap-wspd" min="40" max="200" step="10" value="${curWaveSpeed}" class="w-full"/>
            </div>
            <div class="bg-sl-item">
              <div class="flex-between"><span class="set-name">Интенсивность волны</span><span class="mono" id="ap-live-int-v">${curLiveInt}%</span></div>
              <input type="range" id="ap-live-int" min="15" max="100" value="${curLiveInt}" class="w-full"/>
            </div>
          </div>
        ` : curBgMode === "preset" ? `
          <div class="bg-preset-grid">
            ${bgPresets.map(p => `
              <div class="bg-preset-card ${curPreset === p.id ? "selected" : ""}" data-bg-preset="${p.id}">
                <img class="bg-preset-thumb" src="https://aetherapp.local/Backgrounds/${p.id}.jpg" alt="${esc(p.name)}"/>
                <div class="bg-preset-name">${esc(p.name)}</div>
              </div>`).join("")}
          </div>
        ` : curBgMode === "custom" ? `
          ${customUrl ? `
            <div class="bg-custom-bar">
              <img class="bg-custom-thumb" src="${esc(customUrl)}" alt="Свой фон"/>
              <div style="flex:1;min-width:160px">
                <div class="set-name">Пользовательский фон</div>
                <div class="set-sub mono" style="word-break:break-all">${esc(ap.bgCustomPath)}</div>
              </div>
              <div class="flex-row" style="gap:6px">
                <button class="btn btn-sm btn-primary" id="bg-pick-btn">Заменить</button>
                <button class="btn btn-sm btn-danger" id="bg-del-btn"><svg class="ic-sm"><use href="#i-trash"/></svg>Удалить</button>
              </div>
            </div>
          ` : `
            <button class="bg-upload-drop" id="bg-pick-btn">
              <svg class="ic-lg" style="color:var(--accent)"><use href="#i-plus"/></svg>
              <strong style="font-size:13px;color:var(--text)">+ Загрузить фоновое изображение (PNG, JPG, WEBP)</strong>
              <span class="set-sub">Файл сохраняется в %AppData%\\ZeroLauncher\\Backgrounds</span>
            </button>
          `}
        ` : `
          <div class="card-desc">Фон отключён — используется чистый плотный цвет выбранной темы без прозрачности и нагрузки на GPU.</div>
        `}

        ${curBgMode !== "solid" ? `
          <div class="bg-sliders-grid">
            <div class="bg-sl-item">
              <div class="flex-between"><span class="set-name">Яркость фона</span><span class="mono" id="ap-bgb-v">${curBgBright}%</span></div>
              <input type="range" id="ap-bgb" min="20" max="100" value="${curBgBright}" class="w-full"/>
            </div>
            <div class="bg-sl-item">
              <div class="flex-between"><span class="set-name">Размытие фона</span><span class="mono" id="ap-bgbl-v">${curBgBlur}px</span></div>
              <input type="range" id="ap-bgbl" min="0" max="50" value="${curBgBlur}" class="w-full"/>
            </div>
            <div class="bg-sl-item">
              <div class="flex-between"><span class="set-name">Прозрачность стекла карточек</span><span class="mono" id="ap-bggl-v">${curGlassOp}%</span></div>
              <input type="range" id="ap-bggl" min="40" max="100" value="${curGlassOp}" class="w-full"/>
            </div>
          </div>
        ` : ""}
      </div>

      <div class="card">
        <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-palette"/></svg>Темы и стиль рамок</div></div>
        <div class="grid-4" style="margin-bottom:12px">
          ${themes.map(th => `
            <div class="opt-card ${ap.theme === th.id ? "selected" : ""}" data-theme-pick="${th.id}" data-theme-ac="${th.ac}">
              <div class="swatch-row"><span class="swatch" style="background:${th.bg}"></span><span class="swatch" style="background:${th.sf}"></span><span class="swatch" style="background:${th.ac}"></span></div>
              <strong style="font-size:12.5px">${th.name}</strong>
            </div>`).join("")}
        </div>
        <div class="grid-3">
          ${frames.map(fr => `
            <div class="opt-card ${ap.frameStyle === fr.id ? "selected" : ""}" data-frame-pick="${fr.id}">
              <strong style="font-size:12.5px">${fr.name}</strong>
              <div class="set-sub">${fr.sub}</div>
            </div>`).join("")}
        </div>
      </div>

      <div class="grid-2">
        <div class="card">
          <div class="card-head"><div class="card-title">Акцент и закругления</div></div>
          <div class="set-row">
            <div><div class="set-name">Акцентный цвет</div></div>
            <div class="swatch-row">
              ${accents.map(c => `<div class="swatch ${ap.accentColor?.toLowerCase() === c.toLowerCase() ? "selected" : ""}" style="background:${c}" data-ac-pick="${c}"></div>`).join("")}
              <input type="color" id="ap-color" value="${esc(ap.accentColor)}" style="width:26px;height:24px;border:none;background:none;cursor:pointer"/>
            </div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Закругление рамок</div></div>
            <div class="flex-row" style="gap:8px"><input type="range" id="ap-rad" min="4" max="26" value="${ap.borderRadius}" style="width:120px"/><span class="mono" id="ap-rad-v">${ap.borderRadius}px</span></div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Свечение акцента</div></div>
            <div class="flex-row" style="gap:8px"><input type="range" id="ap-glow" min="0" max="100" value="${ap.glowIntensity}" style="width:120px"/><span class="mono" id="ap-glow-v">${ap.glowIntensity}%</span></div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Иконка лаунчера</div><div class="set-sub">Меняет логотип в шапке, окне и трее</div></div>
            <div class="flex-row" style="gap:6px">
              <button class="btn btn-sm ${(ap.iconVariant || "light") !== "dark" ? "btn-primary" : ""}" data-ico-var="light"><img src="https://aetherapp.local/zero.png?v=82" style="width:16px;height:16px;border-radius:4px"/>Светлая</button>
              <button class="btn btn-sm ${ap.iconVariant === "dark" ? "btn-primary" : ""}" data-ico-var="dark"><img src="https://aetherapp.local/zero-dark.png?v=82" style="width:16px;height:16px;border-radius:4px"/>Тёмная</button>
            </div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Обои лаунчера</div></div>
            <div class="flex-row" style="gap:6px">
              <input type="range" id="ap-wp-op" min="5" max="60" value="${ap.wallpaperOpacity}" style="width:72px"/>
              <button class="btn btn-sm" id="ap-wp-pick">Выбрать</button>
              ${ap.customWallpaperPath ? `<button class="btn btn-sm btn-danger" id="ap-wp-clr">×</button>` : ""}
            </div>
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title">Компоновка</div></div>
          <div class="set-row"><div><div class="set-name">Плотность</div></div>
            <div class="seg-bar">${[["compact","Компакт"],["balanced","Баланс"],["spacious","Свободно"]].map(([v,l]) => `<button class="seg-btn ${ap.density===v?"active":""}" data-dens="${v}">${l}</button>`).join("")}</div>
          </div>
          <div class="set-row"><div><div class="set-name">Боковое меню</div></div>
            <div class="seg-bar">${[["full","Полное"],["compact","Иконки"]].map(([v,l]) => `<button class="seg-btn ${ap.sidebarMode===v?"active":""}" data-sb="${v}">${l}</button>`).join("")}</div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Масштаб интерфейса</div><div class="set-sub">Общий масштаб кнопок, отступов и панелей</div></div>
            <div class="flex-row" style="gap:8px"><input type="range" id="ap-uiscale" min="85" max="115" step="5" value="${ap.uiScale || 100}" style="width:110px"/><span class="mono" id="ap-uiscale-v">${ap.uiScale || 100}%</span></div>
          </div>
          <div class="set-row"><div><div class="set-name">Сетка фона</div></div><label class="switch"><input type="checkbox" id="ap-grid" ${ap.gridPattern?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Плавные анимации</div></div><label class="switch"><input type="checkbox" id="ap-anim" ${ap.animations?"checked":""}><span></span></label></div>
          <div class="set-row">
            <div><div class="set-name">Окно загрузки Roblox (Splash)</div><div class="set-sub">Показывает этапы запуска и обложку игры</div></div>
            <div class="flex-row" style="gap:6px">
              <select class="select" id="ap-splash">
                ${[["aether","Lumi Modern"],["minimal","Компактное"],["silent","Без окна"]].map(([v,l]) => `<option value="${v}" ${(ap.splashStyle||"aether")===v?"selected":""}>${l}</option>`).join("")}
              </select>
              <button class="btn btn-sm btn-primary" id="ap-splash-test">Тест</button>
            </div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Окно автообновления</div><div class="set-sub">Проверить дизайн и плавное скачивание 0% → 100%</div></div>
            <button class="btn btn-sm" id="ap-upd-test">Тест окна обновления</button>
          </div>
        </div>

        <div class="card" style="grid-column: 1 / -1">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-font"/></svg>Типографика и шрифты</div>
            <span class="badge">100% кириллица</span>
          </div>
          <div class="font-preview-card">
            <div style="min-width:0;flex:1">
              <div class="hero-title" style="font-size:1.18rem;line-height:1.25;margin-bottom:4px">Готов к запуску Roblox · RTX 3050 · 240Hz</div>
              <div style="font-size:0.86rem;color:var(--text-2)">Съешь ещё этих мягких французских булок · <span class="mono">144 FPS · 32 ms · v1.1</span></div>
            </div>
            <button class="btn btn-sm btn-primary" type="button" id="ap-font-sample-btn">Пример кнопки</button>
          </div>
          <div class="font-preset-row">
            ${[
              ["lumi_soft", "Lumi Soft", "Onest", "inherit", "JetBrains Mono", 0, 145],
              ["apple_clean", "Apple Clean", "Golos Text", "Inter", "JetBrains Mono", -2, 140],
              ["pastel", "Нежный пастельный", "Nunito", "Rubik", "JetBrains Mono", 0, 150],
              ["cyber", "Гейминг / Кибер", "Exo 2", "Tektur", "Fira Code", 1, 140],
              ["bold", "Смелый", "Manrope", "Unbounded", "IBM Plex Mono", -1, 145]
            ].map(([id, label]) => `<button class="font-preset-btn" data-fpreset="${id}">${label}</button>`).join("")}
          </div>
          <div class="grid-2" style="gap:12px">
            <div>
              <div class="set-row"><div><div class="set-name">Основной шрифт</div><div class="set-sub">Текст меню, карточек и описаний</div></div>
                <select class="select" id="ap-uifont" style="max-width:190px">
                  ${ap.customFontUrl ? `<option value="__custom__" ${(ap.uiFont==="__custom__")?"selected":""}>★ ${A().esc(ap.customFontName || "Свой шрифт")}</option>` : ""}
                  <optgroup label="UI и геометрические">
                    ${["Onest","Manrope","Golos Text","Inter","Geologica","IBM Plex Sans"].map(f => `<option value="${f}" ${(ap.uiFont||"Onest")===f?"selected":""}>${f}</option>`).join("")}
                  </optgroup>
                  <optgroup label="Мягкие и дружелюбные">
                    ${["Rubik","Nunito","Montserrat"].map(f => `<option value="${f}" ${(ap.uiFont||"Onest")===f?"selected":""}>${f}</option>`).join("")}
                  </optgroup>
                  <optgroup label="Игровые / акцентные">
                    ${["Exo 2","Unbounded","Tektur"].map(f => `<option value="${f}" ${(ap.uiFont||"Onest")===f?"selected":""}>${f}</option>`).join("")}
                  </optgroup>
                  <optgroup label="Системные">
                    <option value="Segoe UI Variable" ${(ap.uiFont||"Onest")==="Segoe UI Variable"?"selected":""}>Segoe UI Variable</option>
                    ${(state.sysFonts || []).map(f => `<option value="${A().esc(f)}" ${(ap.uiFont||"Onest")===f?"selected":""}>${A().esc(f)}</option>`).join("")}
                  </optgroup>
                </select>
              </div>
              <div class="set-row"><div><div class="set-name">Шрифт заголовков</div><div class="set-sub">Название страниц, блоков и карточек</div></div>
                <select class="select" id="ap-headfont" style="max-width:190px">
                  <option value="inherit" ${(ap.headingFont||"inherit")==="inherit"?"selected":""}>Как основной</option>
                  ${ap.customFontUrl ? `<option value="__custom__" ${(ap.headingFont==="__custom__")?"selected":""}>★ ${A().esc(ap.customFontName || "Свой шрифт")}</option>` : ""}
                  ${["Onest","Manrope","Golos Text","Inter","Geologica","IBM Plex Sans","Rubik","Nunito","Montserrat","Exo 2","Unbounded","Tektur"].map(f => `<option value="${f}" ${(ap.headingFont||"inherit")===f?"selected":""}>${f}</option>`).join("")}
                </select>
              </div>
              <div class="set-row"><div><div class="set-name">Шрифт цифр и кода</div><div class="set-sub">FPS, пинг, версии и бейджи</div></div>
                <select class="select" id="ap-monofont" style="max-width:190px">
                  ${[["JetBrains Mono","JetBrains Mono"],["Fira Code","Fira Code"],["IBM Plex Mono","IBM Plex Mono"],["inherit","Как основной"]].map(([v,l]) => `<option value="${v}" ${(ap.monoFont||"JetBrains Mono")===v?"selected":""}>${l}</option>`).join("")}
                </select>
              </div>
              <div class="set-row">
                <div><div class="set-name">Свой файл шрифта</div><div class="set-sub">${ap.customFontName ? A().esc(ap.customFontName) : "Поддерживаются .ttf, .otf и .woff2"}</div></div>
                <div class="flex-row" style="gap:6px">
                  <button class="btn btn-sm" id="ap-font-pick">Загрузить</button>
                  ${ap.customFontUrl ? `<button class="btn btn-sm btn-danger" id="ap-font-clr" title="Удалить свой шрифт">×</button>` : ""}
                  <button class="btn btn-sm" id="ap-sysfonts-load" title="Подгрузить шрифты Windows">Windows</button>
                </div>
              </div>
            </div>
            <div>
              <div class="set-row">
                <div><div class="set-name">Размер шрифта</div></div>
                <div class="flex-row" style="gap:8px"><input type="range" id="ap-fontsize" min="12" max="18" step="1" value="${ap.fontSize ?? ap.uiFontSize ?? 14}" style="width:110px"/><span class="mono" id="ap-fontsize-v">${ap.fontSize ?? ap.uiFontSize ?? 14}px</span></div>
              </div>
              <div class="set-row">
                <div><div class="set-name">Толщина текста</div></div>
                <div class="seg-bar">${[400,500,600].map(w => `<button class="seg-btn ${(ap.fontWeightBody ?? 400)===w?"active":""}" data-fwb="${w}">${w}</button>`).join("")}</div>
              </div>
              <div class="set-row">
                <div><div class="set-name">Толщина заголовков</div></div>
                <div class="seg-bar">${[600,700,800].map(w => `<button class="seg-btn ${(ap.fontWeightHeading ?? 700)===w?"active":""}" data-fwh="${w}">${w}</button>`).join("")}</div>
              </div>
              <div class="set-row">
                <div><div class="set-name">Межбуквенный интервал</div></div>
                <div class="flex-row" style="gap:8px"><input type="range" id="ap-lspace" min="-3" max="6" step="1" value="${ap.letterSpacing ?? 0}" style="width:100px"/><span class="mono" id="ap-lspace-v">${((ap.letterSpacing ?? 0)/100).toFixed(2)}em</span></div>
              </div>
              <div class="set-row">
                <div><div class="set-name">Межстрочный интервал</div></div>
                <div class="flex-row" style="gap:8px"><input type="range" id="ap-lheight" min="125" max="170" step="5" value="${ap.lineHeight ?? 145}" style="width:100px"/><span class="mono" id="ap-lheight-v">${ap.lineHeight ?? 145}%</span></div>
              </div>
              <div class="set-row"><div><div class="set-name">Ровные цифры (Tabular)</div><div class="set-sub">Чтобы онлайн, пинг и таймеры не дёргались</div></div><label class="switch"><input type="checkbox" id="ap-tabular" ${(ap.tabularNums ?? true)?"checked":""}><span></span></label></div>
            </div>
          </div>
        </div>
      </div>` : state.settingsSubTab === "system" ? `
      <div class="grid-2">
        <div class="card accent-frame">
          <div class="card-head">
            <div class="card-title"><svg class="ic"><use href="#i-shield"/></svg>Протокол браузера (roblox-player:)</div>
            <span class="badge ${proto.registered ? "badge-live" : "badge-warn"}">${proto.registered ? "LUMI LAUNCHER" : "OFFICIAL"}</span>
          </div>
          <div class="card-desc" style="margin-bottom:10px">Кнопка «Play» на сайте roblox.com будет автоматически запускаться через Lumi Launcher с вашими модами, шрифтами и FFlags.</div>
          <div class="flex-row" style="gap:8px">
            <button class="btn btn-primary" id="sys-reg-proto">Сделать основным</button>
            <button class="btn" id="sys-rest-proto">Вернуть стандарт</button>
          </div>
        </div>

        <div class="card">
          <div class="card-head"><div class="card-title">Трей, Ярлыки и Конфиг</div></div>
          <div class="set-row"><div><div class="set-name">Сворачивать в трей по кнопке «×»</div><div class="set-sub">Усыпляет WebView2 (~0% CPU и минимум RAM в фоне)</div></div><label class="switch"><input type="checkbox" id="sys-tray-close" ${sys.minimizeToTrayOnClose?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Автозапуск с Windows</div></div><label class="switch"><input type="checkbox" id="sys-auto" ${sys.startWithWindows?"checked":""}><span></span></label></div>
          <div class="set-row"><div><div class="set-name">Автобэкапы файлов Roblox</div></div><label class="switch"><input type="checkbox" id="sys-bak" ${sys.keepBackups?"checked":""}><span></span></label></div>
          <div class="flex-row" style="margin-top:11px;gap:7px">
            <button class="btn btn-sm" id="sys-to-tray">Свернуть в трей</button>
            <button class="btn btn-sm" id="sys-shortcut">Ярлык на рабочий стол</button>
            <button class="btn btn-sm" id="sys-exp">Экспорт JSON</button>
            <button class="btn btn-sm btn-primary" id="sys-imp">Импорт JSON</button>
            <button class="btn btn-sm btn-danger" id="sys-exit">Выход</button>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-versions"/></svg>Снапшоты конфигурации (Откат в 1 клик)</div>
          <div class="flex-row" style="gap:6px">
            <input class="input" id="snap-name" placeholder="Имя снапшота (например PvP_500FPS)" style="width:220px"/>
            <button class="btn btn-sm btn-primary" id="snap-create"><svg class="ic-sm"><use href="#i-plus"/></svg>Сохранить</button>
          </div>
        </div>
        <div class="stack" style="max-height:180px;overflow-y:auto">
          ${(state.snapshots || []).map(sn => `
            <div class="flex-between" style="padding:8px 11px;background:var(--bg-elev);border:1px solid var(--border);border-radius:10px">
              <div><strong>${esc(sn.name)}</strong> <span class="mono" style="font-size:10.5px;color:var(--text-3)">· ${esc(sn.date)}</span></div>
              <div class="flex-row" style="gap:5px">
                <button class="btn btn-sm btn-ok" data-snap-rest="${esc(sn.file)}">Восстановить</button>
                <button class="btn btn-sm btn-danger" data-snap-del="${esc(sn.file)}"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
              </div>
            </div>`).join("") || `<div class="card-desc">Сохраняйте полные резервные снимки настроек перед экспериментами — откат занимает 1 клик.</div>`}
        </div>
      </div>

      <div class="card">
        <div class="card-head"><div class="card-title"><svg class="ic"><use href="#i-folder"/></svg>Папки на диске</div></div>
        <div class="flex-row" style="gap:8px">
          ${[["base","Lumi Launcher"],["versions","Версии"],["mods","Моды"],["fonts","Шрифты"],["activeVersion","Активный Roblox"],["robloxLogs","Логи Roblox"]].map(([p,l]) =>
            `<button class="btn btn-sm" data-open-p="${p}"><svg class="ic-sm"><use href="#i-folder"/></svg>${l}</button>`).join("")}
        </div>
      </div>` : `
      <div class="grid-2">
        <div class="card">
          <div class="card-head"><div class="card-title">Лог Lumi Launcher (${state.logs.length})</div><button class="btn btn-sm" id="con-clr">Очистить</button></div>
          <div class="log-box" id="con-app-box">${state.logs.map(formatLogLine).join("") || `<div style="color:var(--text-3)">Пусто</div>`}</div>
        </div>
        <div class="card">
          <div class="card-head">
            <div class="card-title">Лог Roblox</div>
            <div class="flex-row" style="gap:5px">
              ${[["all","Все"],["error","Err"],["network","Сеть"],["fflag","FFlag"]].map(([f,l]) => `<button class="btn btn-sm ${state.robloxLogFilter===f?"btn-primary":""}" data-rf="${f}">${l}</button>`).join("")}
            </div>
          </div>
          <div class="log-box">${(rbx.lines || []).map(ln => `<div class="log-line"><span class="log-m">${esc(ln)}</span></div>`).join("") || `<div style="color:var(--text-3)">Нет записей</div>`}</div>
        </div>
      </div>`}`;

    root.querySelectorAll("[data-lang]").forEach(b => b.onclick = () => { state.config.language = b.dataset.lang; A().saveConfig(true); A().renderNav(); A().renderView(); });
    root.querySelectorAll("[data-stsub]").forEach(b => b.onclick = async () => {
      state.settingsSubTab = b.dataset.stsub; A().renderView();
      if (state.settingsSubTab === "system") await A().refreshSnapshots();
      if (state.settingsSubTab === "logs") await A().refreshRobloxLogs();
    });

    if (state.settingsSubTab === "style") {
      root.querySelectorAll("[data-bg-mode]").forEach(b => b.onclick = () => {
        ap.bgMode = b.dataset.bgMode;
        A().saveConfig();
        A().renderView();
      });
      root.querySelectorAll("[data-pal-pick]").forEach(b => b.onclick = () => {
        ap.livePalette = b.dataset.palPick;
        root.querySelectorAll("[data-pal-pick]").forEach(x => x.classList.toggle("active", x === b));
        A().saveConfig();
      });
      root.querySelectorAll("[data-bg-preset]").forEach(c => c.onclick = () => {
        ap.bgPreset = c.dataset.bgPreset;
        ap.bgMode = "preset";
        root.querySelectorAll("[data-bg-preset]").forEach(x => x.classList.toggle("selected", x === c));
        A().saveConfig();
      });
      const wSpd = root.querySelector("#ap-wspd");
      if (wSpd) wSpd.oninput = (e) => { ap.bgWaveSpeed = parseInt(e.target.value, 10); root.querySelector("#ap-wspd-v").textContent = ap.bgWaveSpeed + "%"; A().saveConfig(); };
      const lInt = root.querySelector("#ap-live-int");
      if (lInt) lInt.oninput = (e) => { ap.liveIntensity = parseInt(e.target.value, 10); root.querySelector("#ap-live-int-v").textContent = ap.liveIntensity + "%"; A().saveConfig(); };
      const bgB = root.querySelector("#ap-bgb");
      if (bgB) bgB.oninput = (e) => { ap.bgBrightness = parseInt(e.target.value, 10); root.querySelector("#ap-bgb-v").textContent = ap.bgBrightness + "%"; A().saveConfig(); };
      const bgBl = root.querySelector("#ap-bgbl");
      if (bgBl) bgBl.oninput = (e) => { ap.bgBlur = parseInt(e.target.value, 10); root.querySelector("#ap-bgbl-v").textContent = ap.bgBlur + "px"; A().saveConfig(); };
      const bgGl = root.querySelector("#ap-bggl");
      if (bgGl) bgGl.oninput = (e) => { ap.bgGlassOpacity = parseInt(e.target.value, 10); root.querySelector("#ap-bggl-v").textContent = ap.bgGlassOpacity + "%"; A().saveConfig(); };
      const bgPick = root.querySelector("#bg-pick-btn");
      if (bgPick) bgPick.onclick = async () => {
        const r = await A().invoke("system.pickBgImage");
        if (r?.ok) { ap.bgCustomPath = r.path; ap.bgMode = "custom"; A().applyAppearance(); A().renderView(); A().toast("Фон загружен!", "ok"); }
        else if (r?.error) A().toast("Ошибка: " + r.error, "err");
      };
      const bgDel = root.querySelector("#bg-del-btn");
      if (bgDel) bgDel.onclick = async () => {
        await A().invoke("system.deleteCustomBg");
        ap.bgCustomPath = "";
        ap.bgMode = "wave";
        A().applyAppearance();
        A().renderView();
        A().toast("Пользовательский фон удалён", "info");
      };
      root.querySelectorAll("[data-theme-pick]").forEach(c => c.onclick = () => {
        ap.theme = c.dataset.themePick;
        ap.accentColor = c.dataset.themeAc;
        root.querySelectorAll("[data-theme-pick]").forEach(x => x.classList.toggle("selected", x === c));
        const cp = root.querySelector("#ap-color"); if (cp) cp.value = ap.accentColor;
        root.querySelectorAll("[data-ac-pick]").forEach(x => x.classList.toggle("selected", x.dataset.acPick.toLowerCase() === ap.accentColor.toLowerCase()));
        A().saveConfig();
      });
      root.querySelectorAll("[data-frame-pick]").forEach(c => c.onclick = () => {
        ap.frameStyle = c.dataset.framePick;
        root.querySelectorAll("[data-frame-pick]").forEach(x => x.classList.toggle("selected", x === c));
        A().saveConfig();
      });
      root.querySelectorAll("[data-ac-pick]").forEach(s => s.onclick = () => {
        ap.accentColor = s.dataset.acPick;
        const cp = root.querySelector("#ap-color"); if (cp) cp.value = ap.accentColor;
        root.querySelectorAll("[data-ac-pick]").forEach(x => x.classList.toggle("selected", x === s));
        A().saveConfig();
      });
      root.querySelector("#ap-color").oninput = (e) => { ap.accentColor = e.target.value; A().saveConfig(); };
      root.querySelector("#ap-rad").oninput = (e) => { ap.borderRadius = parseInt(e.target.value, 10); root.querySelector("#ap-rad-v").textContent = ap.borderRadius + "px"; A().saveConfig(); };
      root.querySelectorAll("[data-ico-var]").forEach(b => b.onclick = () => {
        ap.iconVariant = b.dataset.icoVar;
        root.querySelectorAll("[data-ico-var]").forEach(x => x.classList.toggle("btn-primary", x === b));
        A().saveConfig(true);
      });
      root.querySelector("#ap-glow").oninput = (e) => { ap.glowIntensity = parseInt(e.target.value, 10); root.querySelector("#ap-glow-v").textContent = ap.glowIntensity + "%"; A().saveConfig(); };
      root.querySelector("#ap-wp-op").oninput = (e) => { ap.wallpaperOpacity = parseInt(e.target.value, 10); A().saveConfig(); };
      root.querySelector("#ap-wp-pick").onclick = async () => { const r = await A().invoke("mods.pickAsset", { kind: "wallpaper" }); if (r.ok) { ap.customWallpaperPath = r.path; A().saveConfig(true); A().renderView(); } };
      const wclr = root.querySelector("#ap-wp-clr"); if (wclr) wclr.onclick = () => { ap.customWallpaperPath = ""; A().saveConfig(true); A().renderView(); };
      root.querySelectorAll("[data-dens]").forEach(b => b.onclick = () => {
        ap.density = b.dataset.dens;
        root.querySelectorAll("[data-dens]").forEach(x => x.classList.toggle("active", x === b));
        A().saveConfig();
        requestAnimationFrame(() => A().syncSegIndicators(root));
      });
      root.querySelectorAll("[data-sb]").forEach(b => b.onclick = () => {
        ap.sidebarMode = b.dataset.sb;
        root.querySelectorAll("[data-sb]").forEach(x => x.classList.toggle("active", x === b));
        A().saveConfig();
        requestAnimationFrame(() => { A().syncSegIndicators(root); A().positionNavIndicator(false); });
      });
      root.querySelector("#ap-uifont").onchange = (e) => { ap.uiFont = e.target.value; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-headfont").onchange = (e) => { ap.headingFont = e.target.value; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-monofont").onchange = (e) => { ap.monoFont = e.target.value; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-fontsize").oninput = (e) => { const v = parseInt(e.target.value, 10); ap.fontSize = v; ap.uiFontSize = v; root.querySelector("#ap-fontsize-v").textContent = v + "px"; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-lspace").oninput = (e) => { const v = parseInt(e.target.value, 10); ap.letterSpacing = v; root.querySelector("#ap-lspace-v").textContent = (v / 100).toFixed(2) + "em"; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-lheight").oninput = (e) => { const v = parseInt(e.target.value, 10); ap.lineHeight = v; root.querySelector("#ap-lheight-v").textContent = v + "%"; A().applyAppearance(); A().saveConfig(true); };
      root.querySelector("#ap-tabular").onchange = (e) => { ap.tabularNums = e.target.checked; A().applyAppearance(); A().saveConfig(true); };
      root.querySelectorAll("[data-fwb]").forEach(b => b.onclick = () => {
        ap.fontWeightBody = parseInt(b.dataset.fwb, 10);
        root.querySelectorAll("[data-fwb]").forEach(x => x.classList.toggle("active", x === b));
        A().applyAppearance(); A().saveConfig(true);
        requestAnimationFrame(() => A().syncSegIndicators(root));
      });
      root.querySelectorAll("[data-fwh]").forEach(b => b.onclick = () => {
        ap.fontWeightHeading = parseInt(b.dataset.fwh, 10);
        root.querySelectorAll("[data-fwh]").forEach(x => x.classList.toggle("active", x === b));
        A().applyAppearance(); A().saveConfig(true);
        requestAnimationFrame(() => A().syncSegIndicators(root));
      });
      const fPresets = {
        lumi_soft: { uiFont: "Onest", headingFont: "inherit", monoFont: "JetBrains Mono", letterSpacing: 0, lineHeight: 145 },
        apple_clean: { uiFont: "Golos Text", headingFont: "Inter", monoFont: "JetBrains Mono", letterSpacing: -2, lineHeight: 140 },
        pastel: { uiFont: "Nunito", headingFont: "Rubik", monoFont: "JetBrains Mono", letterSpacing: 0, lineHeight: 150 },
        cyber: { uiFont: "Exo 2", headingFont: "Tektur", monoFont: "Fira Code", letterSpacing: 1, lineHeight: 140 },
        bold: { uiFont: "Manrope", headingFont: "Unbounded", monoFont: "IBM Plex Mono", letterSpacing: -1, lineHeight: 145 }
      };
      root.querySelectorAll("[data-fpreset]").forEach(b => b.onclick = () => {
        const p = fPresets[b.dataset.fpreset];
        if (!p) return;
        Object.assign(ap, p);
        A().applyAppearance(); A().saveConfig(true); A().renderView();
      });
      root.querySelector("#ap-font-pick").onclick = async () => {
        const r = await A().invoke("system.pickUiFont");
        if (r?.ok) {
          ap.customFontPath = r.path; ap.customFontName = r.name; ap.customFontUrl = r.url; ap.uiFont = "__custom__";
          A().applyAppearance(); A().renderView(); A().toast(`Шрифт «${r.name}» загружен`, "ok");
        } else if (!r?.cancelled) A().toast(r?.error || "Не удалось загрузить шрифт", "err");
      };
      const fClr = root.querySelector("#ap-font-clr");
      if (fClr) fClr.onclick = async () => {
        await A().invoke("system.clearUiFont");
        ap.customFontPath = ""; ap.customFontName = ""; ap.customFontUrl = "";
        if (ap.uiFont === "__custom__") ap.uiFont = "Onest";
        A().applyAppearance(); A().renderView();
      };
      root.querySelector("#ap-sysfonts-load").onclick = async () => {
        const r = await A().invoke("system.listSystemFonts");
        if (Array.isArray(r?.fonts)) {
          state.sysFonts = r.fonts;
          A().renderView();
          A().toast(`Загружено ${r.fonts.length} системных шрифтов`, "ok");
        }
      };
      root.querySelector("#ap-uiscale").oninput = (e) => { ap.uiScale = parseInt(e.target.value, 10); root.querySelector("#ap-uiscale-v").textContent = ap.uiScale + "%"; A().applyAppearance(); A().saveConfig(); };
      root.querySelector("#ap-grid").onchange = (e) => { ap.gridPattern = e.target.checked; A().saveConfig(); };
      root.querySelector("#ap-anim").onchange = (e) => { ap.animations = e.target.checked; A().saveConfig(); };
      root.querySelector("#ap-splash").onchange = (e) => { ap.splashStyle = e.target.value; A().saveConfig(true); };
      root.querySelector("#ap-splash-test").onclick = () => A().invoke("launcher.previewSplash");
      root.querySelector("#ap-upd-test").onclick = () => A().invoke("updater.preview");
    } else if (state.settingsSubTab === "system") {
      root.querySelector("#sys-reg-proto").onclick = async () => { const r = await A().invoke("system.registerProtocol"); state.protocol = r.status; A().renderView(); A().toast(r.message, r.ok ? "ok" : "err"); };
      root.querySelector("#sys-rest-proto").onclick = async () => { const r = await A().invoke("system.restoreProtocol"); state.protocol = r.status; A().renderView(); A().toast(r.message, r.ok ? "ok" : "err"); };
      root.querySelector("#sys-tray-close").onchange = (e) => { sys.minimizeToTrayOnClose = e.target.checked; A().saveConfig(true); };
      root.querySelector("#sys-to-tray").onclick = () => A().invoke("window.toTray");
      root.querySelector("#sys-exit").onclick = () => A().invoke("window.exitApp");
      root.querySelector("#sys-auto").onchange = (e) => { sys.startWithWindows = e.target.checked; A().saveConfig(true); };
      root.querySelector("#sys-bak").onchange = (e) => { sys.keepBackups = e.target.checked; A().saveConfig(); };
      root.querySelector("#sys-shortcut").onclick = async () => { const r = await A().invoke("system.createShortcut"); A().toast(r.ok ? "Ярлык создан!" : r.message, r.ok ? "ok" : "err"); };
      root.querySelector("#snap-create").onclick = async () => {
        const name = root.querySelector("#snap-name").value.trim() || `Backup_${new Date().toLocaleTimeString().replace(/:/g,"-")}`;
        const r = await A().invoke("snapshots.create", { name });
        state.snapshots = r.snapshots || []; A().renderView(); A().toast(`Снапшот «${name}» создан`, "ok");
      };
      root.querySelectorAll("[data-snap-rest]").forEach(b => b.onclick = async () => {
        const r = await A().invoke("snapshots.restore", { file: b.dataset.snapRest });
        if (r.ok) { state.config = r.config; A().applyAppearance(); A().renderNav(); A().renderView(); A().toast("Снапшот восстановлен!", "ok"); }
        else A().toast(r.error || "Ошибка", "err");
      });
      root.querySelectorAll("[data-snap-del]").forEach(b => b.onclick = async () => {
        const r = await A().invoke("snapshots.delete", { file: b.dataset.snapDel });
        state.snapshots = r.snapshots || []; A().renderView();
      });
      root.querySelectorAll("[data-open-p]").forEach(b => b.onclick = () => A().invoke("system.openPath", { path: b.dataset.openP }));
      root.querySelector("#sys-exp").onclick = async () => { const r = await A().invoke("config.export"); navigator.clipboard.writeText(r.json); A().toast("Конфиг скопирован!", "ok"); };
      root.querySelector("#sys-imp").onclick = () => {
        A().openModal(`<div class="card-head"><div class="card-title">Импорт конфига JSON</div></div><div class="stack"><textarea class="textarea w-full" id="imp-json" rows="9" placeholder="Вставьте JSON..."></textarea><div class="flex-row" style="justify-content:flex-end"><button class="btn" id="imp-c">Отмена</button><button class="btn btn-primary" id="imp-ok">Импорт</button></div></div>`);
        document.getElementById("imp-c").onclick = A().closeModal;
        document.getElementById("imp-ok").onclick = async () => {
          const r = await A().invoke("config.import", { json: document.getElementById("imp-json").value });
          if (r.ok) { state.config = r.config; A().applyAppearance(); A().closeModal(); A().renderNav(); A().renderView(); A().toast("Импортировано!", "ok"); }
          else A().toast(r.error, "err");
        };
      };
    } else {
      root.querySelector("#con-clr").onclick = async () => { await A().invoke("logs.clearApp"); state.logs = []; A().renderView(); };
      root.querySelectorAll("[data-rf]").forEach(b => b.onclick = async () => { state.robloxLogFilter = b.dataset.rf; await A().refreshRobloxLogs(); });
      const box = root.querySelector("#con-app-box"); if (box) box.scrollTop = box.scrollHeight;
    }
  }

  function formatLogLine(e) {
    return `<div class="log-line"><span class="log-t">${esc(e.time)}</span><span class="log-l ${esc(e.level)}">${esc(e.level)}</span><span class="log-s">[${esc(e.source)}]</span><span class="log-m">${esc(e.message)}</span></div>`;
  }

  function appendConsoleLine(e) {
    const box = document.getElementById("con-app-box");
    if (!box) return;
    box.insertAdjacentHTML("beforeend", formatLogLine(e));
    box.scrollTop = box.scrollHeight;
  }

  let sesTickerId = null;

  function stopSessionTimer() {
    if (sesTickerId) { clearInterval(sesTickerId); sesTickerId = null; }
  }

  function startSessionTimer() {
    stopSessionTimer();
    const tick = () => {
      const listEl = document.getElementById("ses-list");
      if (!listEl) { stopSessionTimer(); return; }
      const nowSec = Math.floor(Date.now() / 1000);
      const { fmtDur } = A();
      listEl.querySelectorAll(".ses-card[data-pid]").forEach(card => {
        const st = parseInt(card.dataset.started || "0", 10);
        if (st <= 0) return;
        const el = card.querySelector(".ses-timer");
        if (el) el.textContent = fmtDur(Math.max(0, nowSec - st));
      });
    };
    sesTickerId = setInterval(tick, 1000);
  }

  function createSessionCardElement(s) {
    const { fmtDur, fmtBytes } = A();
    const stCls = s.status === "ingame" ? "ingame" : s.status === "disconnected" ? "disconnected" : "loading";
    const stTip = s.status === "ingame" ? "В игре" : s.status === "disconnected" ? "Отключён / Вылетел" : "Загрузка / Меню";
    const wrap = document.createElement("div");
    wrap.className = "ses-card";
    wrap.dataset.pid = String(s.pid);
    wrap.dataset.started = String(s.startedUnix || Math.floor(Date.now() / 1000));
    wrap.innerHTML = `
      <div class="ses-ava-wrap">
        ${s.avatarUrl ? `<img class="ses-ava" src="${esc(s.avatarUrl)}"/>` : `<div class="ses-ava ses-ava-ph">${esc((s.displayName || "R")[0])}</div>`}
        <span class="ses-dot ${stCls}" data-ses-dot title="${stTip}"></span>
      </div>
      <div style="flex:1;min-width:0">
        <div class="flex-row" style="gap:6px;flex-wrap:nowrap">
          <strong data-ses-name style="font-size:13px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.displayName)}</strong>
          <span class="mono" data-ses-user style="font-size:11px;color:var(--text-3)">${s.username ? "@" + esc(s.username) : ""}</span>
          <span class="mono" style="font-size:10.5px;color:var(--text-3)">PID ${s.pid}</span>
          <span class="badge badge-err" data-ses-disc style="display:${s.status === "disconnected" ? "inline-flex" : "none"}">Отключён</span>
        </div>
        <div class="flex-row" style="gap:7px;margin-top:3px;font-size:11.5px;color:var(--text-2);flex-wrap:nowrap">
          ${s.gameIconUrl ? `<img class="ses-game-ico" data-ses-gico src="${esc(s.gameIconUrl)}"/>` : `<span class="ses-game-ico ses-game-ph" data-ses-gico>R</span>`}
          <span data-ses-game style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis">${esc(s.gameName || "Roblox")}</span>
          <span style="color:var(--text-3)">·</span>
          <span class="mono ses-timer" style="font-size:11px">${fmtDur(s.durationSec || 0)}</span>
          <span style="color:var(--text-3)">·</span>
          <span class="mono" data-ses-ram style="font-size:11px;color:var(--text-3)">${fmtBytes(s.ramBytes || 0)}</span>
        </div>
      </div>
      <div class="flex-row" style="gap:5px;flex-shrink:0">
        <button class="btn btn-sm" data-ses-focus="${s.pid}" title="Показать окно на переднем плане"><svg class="ic-sm"><use href="#i-eye"/></svg></button>
        <button class="btn btn-sm" data-ses-min="${s.pid}" title="Свернуть окно"><svg class="ic-sm"><use href="#i-min"/></svg></button>
        <button class="btn btn-sm" data-ses-rejoin="${s.pid}" title="Перезайти этим аккаунтом обратно на сервер"><svg class="ic-sm"><use href="#i-refresh"/></svg></button>
        <button class="btn btn-sm btn-danger" data-ses-close="${s.pid}" title="Закрыть только это окно (PID ${s.pid})"><svg class="ic-sm"><use href="#i-close"/></svg></button>
      </div>`;

    const pid = s.pid;
    wrap.querySelector("[data-ses-focus]").onclick = () => A().invoke("accounts.sessionFocus", { pid });
    wrap.querySelector("[data-ses-min]").onclick = () => A().invoke("accounts.sessionMinimize", { pid });
    wrap.querySelector("[data-ses-rejoin]").onclick = async () => {
      A().toast("Перезаходим в игру...", "info");
      const r = await A().invoke("accounts.sessionRejoin", { pid });
      A().toast(r.message || "Готово", r.ok ? "ok" : "err");
      setTimeout(() => A().invoke("accounts.sessions").then(sr => { A().state.activeSessions = sr.sessions || []; patchActiveSessions(); }), 900);
    };
    wrap.querySelector("[data-ses-close]").onclick = async () => {
      const r = await A().invoke("accounts.sessionClose", { pid });
      if (r.sessions) A().state.activeSessions = r.sessions;
      A().toast("Окно закрыто", "info");
      patchActiveSessions();
    };
    A().fixBrokenImages?.(wrap);
    return wrap;
  }

  function patchActiveSessions() {
    const listEl = document.getElementById("ses-list");
    if (!listEl) return;
    const { state, fmtBytes } = A();
    const sessions = state.activeSessions || [];
    const livePids = new Set(sessions.map(s => String(s.pid)));

    // 1. Remove closed PIDs only
    listEl.querySelectorAll(".ses-card[data-pid]").forEach(card => {
      if (!livePids.has(card.dataset.pid)) card.remove();
    });

    // 2. Patch existing PIDs in place or append new ones
    sessions.forEach(s => {
      const existing = listEl.querySelector(`.ses-card[data-pid="${s.pid}"]`);
      if (!existing) {
        listEl.appendChild(createSessionCardElement(s));
        return;
      }
      if (s.startedUnix) existing.dataset.started = String(s.startedUnix);
      const stCls = s.status === "ingame" ? "ingame" : s.status === "disconnected" ? "disconnected" : "loading";
      const stTip = s.status === "ingame" ? "В игре" : s.status === "disconnected" ? "Отключён / Вылетел" : "Загрузка / Меню";
      const dot = existing.querySelector("[data-ses-dot]");
      if (dot && dot.className !== `ses-dot ${stCls}`) { dot.className = `ses-dot ${stCls}`; dot.title = stTip; }
      const disc = existing.querySelector("[data-ses-disc]");
      if (disc) disc.style.display = s.status === "disconnected" ? "inline-flex" : "none";
      const nm = existing.querySelector("[data-ses-name]");
      if (nm && nm.textContent !== s.displayName) nm.textContent = s.displayName;
      const usr = existing.querySelector("[data-ses-user]");
      const uTxt = s.username ? "@" + s.username : "";
      if (usr && usr.textContent !== uTxt) usr.textContent = uTxt;
      const gm = existing.querySelector("[data-ses-game]");
      const gTxt = s.gameName || "Roblox";
      if (gm && gm.textContent !== gTxt) gm.textContent = gTxt;
      const ram = existing.querySelector("[data-ses-ram]");
      const rTxt = fmtBytes(s.ramBytes || 0);
      if (ram && ram.textContent !== rTxt) ram.textContent = rTxt;

      // Live-swap placeholder avatar/icon once Roblox API returns real URL
      let imgChanged = false;
      if (s.avatarUrl) {
        const curAva = existing.querySelector(".ses-ava");
        if (curAva && (curAva.tagName !== "IMG" || curAva.getAttribute("src") !== s.avatarUrl)) {
          const img = document.createElement("img");
          img.className = "ses-ava";
          img.src = s.avatarUrl;
          curAva.replaceWith(img);
          imgChanged = true;
        }
      }
      if (s.gameIconUrl) {
        const curIco = existing.querySelector("[data-ses-gico]");
        if (curIco && (curIco.tagName !== "IMG" || curIco.getAttribute("src") !== s.gameIconUrl)) {
          const img = document.createElement("img");
          img.className = "ses-game-ico";
          img.setAttribute("data-ses-gico", "");
          img.src = s.gameIconUrl;
          curIco.replaceWith(img);
          imgChanged = true;
        }
      }
      if (imgChanged) A().fixBrokenImages?.(existing);
    });

    // 3. Update header counters & visibility without recreating container
    const cnt = document.getElementById("ses-count");
    if (cnt) cnt.textContent = String(sessions.length);
    const tr = document.getElementById("ses-total-ram");
    if (tr) {
      tr.style.display = sessions.length ? "inline-flex" : "none";
      tr.textContent = fmtBytes(sessions.reduce((acc, x) => acc + (x.ramBytes || 0), 0)) + " RAM";
    }
    const mb = document.getElementById("ses-mass-btns");
    if (mb) mb.style.display = sessions.length ? "inline-flex" : "none";
    const emp = document.getElementById("ses-empty");
    if (emp) emp.style.display = sessions.length ? "none" : "block";
  }

  // MULTI-ACCOUNT MANAGER + ACTIVE SESSIONS MANAGER
  function accounts(root) {
    const { state, fmtDur, fmtBytes } = A();
    const list = state.accounts || [];
    const sessions = state.activeSessions || [];
    const sel = state.selectedAccountIds || [];
    const ic = state.config.integrations;
    const presets = state.config.farmPresets || [];
    const groups = [...new Set(list.map(a => (a.group || "").trim()).filter(Boolean))];
    const curGroup = state.accountGroupFilter || "all";
    const curSearch = (state.accountSearch || "").trim().toLowerCase();
    const filteredList = list.filter(a => {
      if (curGroup !== "all" && (a.group || "").trim() !== curGroup) return false;
      if (curSearch && !`${a.displayName} ${a.username} ${a.note || ""} ${a.group || ""}`.toLowerCase().includes(curSearch)) return false;
      return true;
    });
    const totalAll = list.reduce((s, a) => s + (a.totalPlaySec || 0), 0);
    const totalSesRam = sessions.reduce((s, x) => s + (x.ramBytes || 0), 0);

    root.innerHTML = `
      <div class="page-head">
        <div>
          <div class="page-title"><svg class="ic-lg"><use href="#i-shield"/></svg>Мультиаккаунт <span class="tag-risk" title="Токены шифруются локально через Windows DPAPI и не покидают ваш ПК">ОСТОРОЖНО</span></div>
          <div class="page-sub">Управление активными окнами Roblox, список аккаунтов и запуск на приватные серверы</div>
        </div>
        <div class="page-actions">
          <button class="btn" id="acc-add-quick" title="Войти через Quick Sign In по 6-значному коду из браузера">Вход по коду</button>
          <button class="btn" id="acc-add-cookie" title="Добавить один или несколько аккаунтов по .ROBLOSECURITY">По токену</button>
          <button class="btn btn-primary" id="acc-add"><svg class="ic-sm"><use href="#i-plus"/></svg>Добавить аккаунт</button>
        </div>
      </div>

      <!-- Active Roblox Sessions Manager (per-PID diff patched, zero flicker) -->
      <div class="card" id="active-sessions-box">
        <div class="card-head">
          <div class="card-title">
            <svg class="ic"><use href="#i-play"/></svg>Активные сессии (<span id="ses-count">${sessions.length}</span>)
            <span class="badge" id="ses-total-ram" style="display:${sessions.length ? "inline-flex" : "none"}">${fmtBytes(totalSesRam)} RAM</span>
          </div>
          <div class="flex-row" style="gap:8px;flex-wrap:wrap">
            <label class="flex-row" style="gap:5px;font-size:11.5px;color:var(--text-2)" title="Автоматически перезапускать аккаунт, если окно Roblox вылетело или отключилось от сервера">
              <span>Автоперезаход</span>
              <label class="switch sm"><input type="checkbox" id="ses-auto-relaunch" ${ic.autoRelaunchCrashed ? "checked" : ""}><span></span></label>
            </label>
            <label class="flex-row" style="gap:5px;font-size:11.5px;color:var(--text-2)" title="Переименовывать заголовки окон Roblox в [Никнейм] — Игра для панели задач и Alt+Tab">
              <span>Заголовки</span>
              <label class="switch sm"><input type="checkbox" id="ses-rename-win" ${ic.renameRobloxWindowTitles !== false ? "checked" : ""}><span></span></label>
            </label>
            <div class="flex-row" id="ses-mass-btns" style="gap:5px;display:${sessions.length ? "inline-flex" : "none"}">
              <button class="btn btn-sm" id="ses-tile" title="Расставить все окна Roblox сеткой">Сеткой</button>
              <button class="btn btn-sm" id="ses-tile-cfg" title="Настроить сетку: монитор, строки/колонки, без рамок, поверх окон">⚙</button>
              <button class="btn btn-sm" id="ses-min-all" title="Свернуть все окна Roblox">Свернуть</button>
              <button class="btn btn-sm btn-danger" id="ses-kill-all" title="Закрыть все окна Roblox">Закрыть все</button>
            </div>
          </div>
        </div>
        <div class="stack" id="ses-list" style="gap:8px"></div>
        <div class="set-sub" id="ses-empty" style="padding:2px 0;display:${sessions.length ? "none" : "block"}">Нет активных окон Roblox — запустите аккаунт ниже, чтобы управлять окнами здесь.</div>
      </div>

      <div class="card accent-frame">
        <div class="card-head">
          <div class="card-title"><svg class="ic"><use href="#i-play"/></svg>Запуск на игру или приватный сервер</div>
          <div class="flex-row" style="gap:6px">
            <button class="btn btn-sm" id="acc-presets-btn" title="Сохранённые пресеты запуска фермы (аккаунты + игра + авто-сетка)">Пресеты${presets.length ? ` (${presets.length})` : ""}</button>
            <span class="badge ${ic.multiInstance ? "badge-live" : ""}">${ic.multiInstance ? "Мульти-окна ON" : "1 окно"}</span>
          </div>
        </div>
        <div class="flex-row" style="gap:8px;flex-wrap:wrap">
          <input class="input mono" id="acc-link" style="flex:1;min-width:220px" value="${esc(state.accountLink || "")}" placeholder="Общая ссылка на игру (или пусто — откроет свою игру каждого аккаунта)"/>
          <button class="btn btn-ok" id="acc-launch-sel"><svg class="ic-sm"><use href="#i-play"/></svg>Запустить выбранные (${sel.length})</button>
        </div>
        <div class="flex-row" style="gap:8px;margin-top:9px;padding-top:9px;border-top:1px solid var(--border);flex-wrap:wrap;justify-content:space-between">
          <div class="flex-row" style="gap:8px;flex-wrap:wrap">
            <label class="flex-row" style="gap:6px;font-size:12px;font-weight:600;color:var(--text)" title="Отключает PostFX и тени в ClientAppSettings.json, ставит Idle (все ядра) для RobloxPlayerBeta/CrashHandler и чистит RAM каждые 60с">
              <label class="switch sm"><input type="checkbox" id="acc-multi-opt" ${state.config.optimizer?.multiAccountOptEnabled ? "checked" : ""}><span></span></label>
              <span>Оптимизация мультиаккаунта Roblox</span>
            </label>
            <select class="select" id="acc-multi-fps" style="height:26px;font-size:11.5px;padding:0 8px" title="Лимит FPS в ClientAppSettings.json">
              ${[0, 20, 30, 60].map(v => `<option value="${v}" ${(state.config.optimizer?.multiAccountOptFpsCap ?? 30) === v ? "selected" : ""}>${v === 0 ? "Без лимита FPS" : v + " FPS"}</option>`).join("")}
            </select>
          </div>
          <div class="flex-row" style="gap:5px;flex-wrap:wrap">
            <span style="font-size:11px;color:var(--text-3)">Разово:</span>
            <button class="btn btn-sm" id="acc-prio-low" title="BelowNormal + последние потоки CPU">Низкий</button>
            <button class="btn btn-sm" id="acc-prio-idle" title="Минимальный приоритет Idle">Idle</button>
            <button class="btn btn-sm" id="acc-prio-norm">Обычный</button>
          </div>
        </div>
      </div>

      <div class="card">
        <div class="card-head">
          <div class="card-title">Сохранённые аккаунты (${filteredList.length}${filteredList.length !== list.length ? "/" + list.length : ""}) <span class="badge">${totalAll > 0 ? "Всего: " + fmtDur(totalAll) : "0с"}</span></div>
          ${list.length ? `<div class="flex-row" style="gap:5px;flex-wrap:wrap">
            <button class="btn btn-sm" id="acc-check-all" title="Проверить, у каких аккаунтов активны токены">Проверить токены</button>
            <button class="btn btn-sm" id="acc-sel-all">Выбрать все</button>
            <button class="btn btn-sm" id="acc-sel-none">Снять</button>
          </div>` : ""}
        </div>
        ${(groups.length > 0 || list.length >= 5) ? `
        <div class="flex-row" style="gap:6px;margin-bottom:10px;flex-wrap:wrap">
          ${groups.length ? `<button class="btn btn-sm ${curGroup === "all" ? "btn-primary" : ""}" data-acc-grp="all">Все</button>` + groups.map(g => `<button class="btn btn-sm ${curGroup === g ? "btn-primary" : ""}" data-acc-grp="${esc(g)}">${esc(g)}</button>`).join("") : ""}
          ${list.length >= 5 ? `<input class="input" id="acc-search" style="height:28px;font-size:12px;max-width:210px;margin-left:auto" value="${esc(state.accountSearch || "")}" placeholder="Поиск аккаунта..."/>` : ""}
        </div>` : ""}
        ${filteredList.length ? `
        <div class="grid-2" style="gap:10px">
          ${filteredList.map(a => {
            const checked = sel.includes(a.id);
            const topP = (a.places || [])[0];
            return `
            <div class="opt-card ${checked ? "selected" : ""}" style="flex-direction:column;gap:7px;padding:11px 12px" ${a.note ? `title="${esc(a.note)}"` : ""}>
              <div class="flex-row" style="gap:10px;width:100%">
                <input type="checkbox" data-acc-chk="${esc(a.id)}" ${checked ? "checked" : ""} style="width:16px;height:16px;cursor:pointer;accent-color:var(--accent)"/>
                ${a.avatarUrl ? `<img src="${esc(a.avatarUrl)}" style="width:38px;height:38px;border-radius:99px;background:var(--surface-2);border:1px solid var(--border-strong);flex-shrink:0"/>` : `<div style="width:38px;height:38px;border-radius:99px;background:var(--surface-2);display:grid;place-items:center;font-weight:700">${esc((a.username || "R")[0])}</div>`}
                <div style="flex:1;min-width:0">
                  <div style="font-weight:700;font-size:13px;display:flex;align-items:center;gap:5px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">
                    <span style="overflow:hidden;text-overflow:ellipsis">${esc(a.displayName)}</span>
                    ${a.isPlaying ? `<span class="badge badge-live">ONLINE</span>` : ""}
                    ${a.group ? `<span class="badge" style="font-size:10px;padding:1px 6px">${esc(a.group)}</span>` : ""}
                    ${a.cookieValid === false ? `<span class="badge badge-err" style="font-size:10px;padding:1px 6px" title="Сессия истекла — перезайдите в аккаунт">Истёк</span>` : ""}
                  </div>
                  <div class="mono" style="font-size:10.5px;color:var(--text-3);white-space:nowrap;overflow:hidden;text-overflow:ellipsis">@${esc(a.username)} · <b style="color:var(--text)">${fmtDur(a.totalPlaySec || 0)}</b>${a.note ? ` · ${esc(a.note)}` : ""}</div>
                </div>
                <div class="flex-row" style="gap:4px">
                  <button class="btn btn-sm" data-acc-edit="${esc(a.id)}" title="Группа, заметка и своя игра по умолчанию">✎</button>
                  <button class="btn btn-sm" data-acc-time="${esc(a.id)}" title="Время по плейсам">Время</button>
                  <button class="btn btn-sm btn-primary" data-acc-go="${esc(a.id)}" title="${a.defaultLink ? "Запустить в свою игру" : "Зайти в Roblox этим аккаунтом"}"><svg class="ic-sm"><use href="#i-play"/></svg></button>
                  <button class="btn btn-sm btn-danger" data-acc-del="${esc(a.id)}" title="Удалить"><svg class="ic-sm"><use href="#i-trash"/></svg></button>
                </div>
              </div>
              ${a.isPlaying && a.activePlaceName ? `<div class="mono" style="font-size:10.5px;color:var(--ok);padding-left:26px">Сейчас в: ${esc(a.activePlaceName)}</div>`
                : (a.defaultLink ? `<div class="mono" style="font-size:10.5px;color:var(--accent);padding-left:26px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis">Своя игра: ${esc(a.defaultLink)}</div>`
                : (topP ? `<div class="mono" style="font-size:10.5px;color:var(--text-3);padding-left:26px">Топ: ${esc(topP.name)} — ${fmtDur(topP.seconds)}</div>` : ""))}
            </div>`;
          }).join("")}
        </div>` : `<div class="card-desc">${list.length ? "По фильтру аккаунтов не найдено." : `Аккаунтов пока нет. Нажмите <b>«Добавить аккаунт»</b> — откроется встроенный браузер Roblox. Войдите в аккаунт, и окно закроется само.`}</div>`}
      </div>`;

    const ar = root.querySelector("#ses-auto-relaunch");
    if (ar) ar.onchange = (e) => { ic.autoRelaunchCrashed = e.target.checked; A().saveConfig(true); A().toast(e.target.checked ? "Автоперезаход при вылете включён" : "Автоперезаход выключен", "info"); };
    const rn = root.querySelector("#ses-rename-win");
    if (rn) rn.onchange = (e) => { ic.renameRobloxWindowTitles = e.target.checked; A().saveConfig(true); };
    const stBtn = root.querySelector("#ses-tile"); if (stBtn) stBtn.onclick = async () => { const r = await A().invoke("accounts.sessionTile", {}); A().toast(`Расставлено сеткой: ${r.count}`, "ok"); };
    const stCfg = root.querySelector("#ses-tile-cfg");
    if (stCfg) stCfg.onclick = async () => {
      const mr = await A().invoke("accounts.monitors");
      const mons = mr.monitors || [{ index: 0, name: "Основной монитор" }];
      A().openModal(`
        <div class="card-head"><div class="card-title">Раскладка окон</div></div>
        <div class="stack" style="gap:10px">
          <div class="set-row">
            <div><div class="set-name">Монитор</div><div class="set-sub">На какой экран выстраивать окна</div></div>
            <select class="select" id="m-tl-mon">${mons.map(m => `<option value="${m.index}" ${(ic.tileMonitor || 0) === m.index ? "selected" : ""}>${esc(m.name)}</option>`).join("")}</select>
          </div>
          <div class="set-row">
            <div><div class="set-name">Сетка (колонки × строки)</div><div class="set-sub">0 = рассчитать автоматически</div></div>
            <div class="flex-row" style="gap:6px">
              <input class="input mono" id="m-tl-cols" type="number" min="0" max="8" style="width:62px" value="${ic.tileCols || 0}" title="Колонки"/>
              <span style="color:var(--text-3)">×</span>
              <input class="input mono" id="m-tl-rows" type="number" min="0" max="8" style="width:62px" value="${ic.tileRows || 0}" title="Строки"/>
            </div>
          </div>
          <div class="set-row">
            <div><div class="set-name">Отступ между окнами (px)</div></div>
            <input class="input mono" id="m-tl-gap" type="number" min="0" max="24" style="width:72px" value="${ic.tileGap || 0}"/>
          </div>
          <div class="set-row">
            <div><div class="set-name">Без рамок (Borderless)</div><div class="set-sub">Убирает заголовок и рамку окна для экономии места</div></div>
            <label class="switch"><input type="checkbox" id="m-tl-bl" ${ic.tileBorderless ? "checked" : ""}><span></span></label>
          </div>
          <div class="set-row">
            <div><div class="set-name">Поверх всех окон</div></div>
            <label class="switch"><input type="checkbox" id="m-tl-top" ${ic.tileTopMost ? "checked" : ""}><span></span></label>
          </div>
          <div class="flex-row" style="justify-content:flex-end;gap:8px;margin-top:4px">
            <button class="btn" id="m-tl-c">Отмена</button>
            <button class="btn btn-primary" id="m-tl-ok">Применить сетку</button>
          </div>
        </div>`);
      document.getElementById("m-tl-c").onclick = A().closeModal;
      document.getElementById("m-tl-ok").onclick = async () => {
        const opts = {
          monitor: Number(document.getElementById("m-tl-mon").value) || 0,
          cols: Number(document.getElementById("m-tl-cols").value) || 0,
          rows: Number(document.getElementById("m-tl-rows").value) || 0,
          gap: Number(document.getElementById("m-tl-gap").value) || 0,
          borderless: document.getElementById("m-tl-bl").checked,
          topMost: document.getElementById("m-tl-top").checked,
          save: true
        };
        Object.assign(ic, { tileMonitor: opts.monitor, tileCols: opts.cols, tileRows: opts.rows, tileGap: opts.gap, tileBorderless: opts.borderless, tileTopMost: opts.topMost });
        const r = await A().invoke("accounts.sessionTile", opts);
        A().closeModal();
        A().toast(`Расставлено окон: ${r.count}`, "ok");
      };
    };
    const smBtn = root.querySelector("#ses-min-all"); if (smBtn) smBtn.onclick = async () => { const r = await A().invoke("accounts.sessionMinimizeAll"); A().toast(`Свёрнуто окон: ${r.count}`, "info"); };
    const skBtn = root.querySelector("#ses-kill-all"); if (skBtn) skBtn.onclick = async () => { const r = await A().invoke("launcher.killAll"); A().toast(`Закрыто окон: ${r.killed}`, "warn"); setTimeout(() => A().invoke("accounts.sessions").then(sr => { state.activeSessions = sr.sessions || []; patchActiveSessions(); }), 400); };
    patchActiveSessions();
    startSessionTimer();

    root.querySelector("#acc-add").onclick = async () => {
      A().toast("Открываем встроенный браузер для входа...", "info");
      const r = await A().invoke("accounts.add", { quick: false });
      if (r.cancelled) return;
      A().toast(r.message || "Готово", r.ok ? "ok" : "err");
      if (r.accounts) { state.accounts = r.accounts; A().renderView(); }
    };
    root.querySelector("#acc-add-quick").onclick = async () => {
      A().toast("Открываем Quick Sign In (вход по коду)...", "info");
      const r = await A().invoke("accounts.add", { quick: true });
      if (r.cancelled) return;
      A().toast(r.message || "Готово", r.ok ? "ok" : "err");
      if (r.accounts) { state.accounts = r.accounts; A().renderView(); }
    };
    root.querySelector("#acc-add-cookie").onclick = () => {
      A().openModal(`
        <div class="card-head"><div class="card-title">Добавить по токену (1 или пачкой)</div></div>
        <div class="stack">
          <div class="card-desc">Вставьте один или несколько токенов <code>.ROBLOSECURITY</code> (каждый с новой строки) — всё шифруется локально через Windows DPAPI.</div>
          <textarea class="textarea w-full mono" id="m-ck-val" rows="4" placeholder="_|WARNING:-DO-NOT-SHARE-THIS..."></textarea>
          <div class="flex-row" style="justify-content:flex-end">
            <button class="btn" id="m-ck-c">Отмена</button>
            <button class="btn btn-primary" id="m-ck-ok">Добавить</button>
          </div>
        </div>`);
      document.getElementById("m-ck-c").onclick = A().closeModal;
      document.getElementById("m-ck-ok").onclick = async () => {
        const val = document.getElementById("m-ck-val").value.trim();
        if (!val) return;
        const lines = val.split(/\r?\n/).map(x => x.trim()).filter(Boolean);
        const r = lines.length > 1
          ? await A().invoke("accounts.addCookiesBulk", { cookies: val })
          : await A().invoke("accounts.addCookie", { cookie: val });
        A().toast(r.message || "Готово", r.ok ? "ok" : "err");
        if (r.ok && r.accounts) { state.accounts = r.accounts; A().closeModal(); A().renderView(); }
      };
    };
    root.querySelector("#acc-presets-btn").onclick = () => {
      const renderPresetsModal = () => {
        const prs = state.config.farmPresets || [];
        const rows = prs.map(p => `
          <div class="set-row">
            <div style="min-width:0">
              <div class="set-name">${esc(p.name)} <span class="badge">${(p.accountIds || []).length} акк.</span></div>
              <div class="mono set-sub" style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;max-width:290px">${p.link ? esc(p.link) : "Свои игры аккаунтов"}${p.autoTile ? " · Авто-сетка" : ""}</div>
            </div>
            <div class="flex-row" style="gap:5px">
              <button class="btn btn-sm btn-ok" data-pr-run="${esc(p.id)}">Запустить</button>
              <button class="btn btn-sm btn-danger" data-pr-del="${esc(p.id)}">×</button>
            </div>
          </div>`).join("") || `<div class="card-desc">Пресетов пока нет. Выберите аккаунты, укажите ссылку и сохраните набор ниже.</div>`;
        A().openModal(`
          <div class="card-head"><div class="card-title">Пресеты запуска фермы</div></div>
          <div class="stack" style="gap:10px">
            <div class="stack" style="max-height:220px;overflow-y:auto;gap:6px">${rows}</div>
            <div style="border-top:1px solid var(--border);padding-top:10px" class="stack">
              <div class="set-sub">Сохранить текущие выбранные аккаунты (${sel.length}) и ссылку:</div>
              <div class="flex-row" style="gap:6px">
                <input class="input" id="m-pr-name" style="flex:1" placeholder="Например: Фарм Blox Fruits (4 акк)"/>
                <label class="flex-row" style="gap:4px;font-size:11.5px;white-space:nowrap"><input type="checkbox" id="m-pr-tile" checked/> Сетка</label>
                <button class="btn btn-primary" id="m-pr-save">Сохранить</button>
              </div>
            </div>
            <div class="flex-row" style="justify-content:flex-end"><button class="btn" id="m-pr-cls">Закрыть</button></div>
          </div>`);
        document.getElementById("m-pr-cls").onclick = A().closeModal;
        document.getElementById("m-pr-save").onclick = async () => {
          const name = document.getElementById("m-pr-name").value.trim();
          const autoTile = document.getElementById("m-pr-tile").checked;
          const r = await A().invoke("accounts.presetsSave", { name, accountIds: state.selectedAccountIds, link: state.accountLink || "", autoTile });
          A().toast(r.message || "Готово", r.ok ? "ok" : "err");
          if (r.ok && r.presets) { state.config.farmPresets = r.presets; renderPresetsModal(); A().renderView(); }
        };
        document.querySelectorAll("[data-pr-del]").forEach(b => b.onclick = async () => {
          const r = await A().invoke("accounts.presetsDelete", { id: b.dataset.prDel });
          if (r.presets) { state.config.farmPresets = r.presets; renderPresetsModal(); A().renderView(); }
        });
        document.querySelectorAll("[data-pr-run]").forEach(b => b.onclick = async () => {
          const pr = (state.config.farmPresets || []).find(x => x.id === b.dataset.prRun);
          if (!pr) return;
          A().closeModal();
          A().toast(`Запуск пресета «${pr.name}» (${(pr.accountIds || []).length})...`, "info");
          const r = await A().invoke("accounts.launch", { ids: pr.accountIds, link: pr.link || "", autoTile: !!pr.autoTile, delayMs: pr.launchDelayMs || 3500 });
          A().toast(r.message || "Готово", r.ok ? "ok" : "err");
        });
      };
      renderPresetsModal();
    };
    const chkBtn = root.querySelector("#acc-check-all");
    if (chkBtn) chkBtn.onclick = async () => {
      chkBtn.disabled = true; chkBtn.textContent = "Проверяем...";
      const r = await A().invoke("accounts.checkCookies");
      if (r.accounts) state.accounts = r.accounts;
      A().toast(r.message || "Проверка завершена", r.expiredCount > 0 ? "warn" : "ok");
      A().renderView();
    };
    root.querySelectorAll("[data-acc-grp]").forEach(b => b.onclick = () => { state.accountGroupFilter = b.dataset.accGrp; A().renderView(); });
    const srch = root.querySelector("#acc-search");
    if (srch) srch.oninput = (e) => { state.accountSearch = e.target.value; A().renderView(); const el = document.getElementById("acc-search"); if (el) { el.focus(); el.setSelectionRange(el.value.length, el.value.length); } };
    root.querySelectorAll("[data-acc-edit]").forEach(b => b.onclick = () => {
      const acc = list.find(x => x.id === b.dataset.accEdit);
      if (!acc) return;
      A().openModal(`
        <div class="card-head"><div class="card-title">Настройки @${esc(acc.username)}</div></div>
        <div class="stack" style="gap:10px">
          <div><div class="set-name" style="margin-bottom:4px">Группа</div><input class="input w-full" id="m-ae-grp" value="${esc(acc.group || "")}" placeholder="Например: Основы / Фарм / Твинки"/></div>
          <div><div class="set-name" style="margin-bottom:4px">Заметка</div><input class="input w-full" id="m-ae-note" value="${esc(acc.note || "")}" placeholder="Короткая пометка (уровень, роль...)"/></div>
          <div><div class="set-name" style="margin-bottom:4px">Своя игра по умолчанию</div><input class="input mono w-full" id="m-ae-link" value="${esc(acc.defaultLink || "")}" placeholder="Ссылка на игру / приватный сервер (если общее поле пустое)"/></div>
          <div class="flex-row" style="justify-content:flex-end;gap:8px;margin-top:4px">
            <button class="btn" id="m-ae-c">Отмена</button>
            <button class="btn btn-primary" id="m-ae-ok">Сохранить</button>
          </div>
        </div>`);
      document.getElementById("m-ae-c").onclick = A().closeModal;
      document.getElementById("m-ae-ok").onclick = async () => {
        const r = await A().invoke("accounts.updateMeta", {
          id: acc.id,
          group: document.getElementById("m-ae-grp").value,
          note: document.getElementById("m-ae-note").value,
          defaultLink: document.getElementById("m-ae-link").value
        });
        if (r.accounts) state.accounts = r.accounts;
        A().closeModal();
        A().toast("Настройки аккаунта сохранены", "ok");
        A().renderView();
      };
    });
    root.querySelector("#acc-link").oninput = (e) => { state.accountLink = e.target.value; };
    const sa = root.querySelector("#acc-sel-all"); if (sa) sa.onclick = () => { state.selectedAccountIds = filteredList.map(a => a.id); A().renderView(); };
    const sn = root.querySelector("#acc-sel-none"); if (sn) sn.onclick = () => { state.selectedAccountIds = []; A().renderView(); };
    root.querySelectorAll("[data-acc-chk]").forEach(c => c.onchange = () => {
      const id = c.dataset.accChk;
      if (c.checked) { if (!state.selectedAccountIds.includes(id)) state.selectedAccountIds.push(id); }
      else state.selectedAccountIds = state.selectedAccountIds.filter(x => x !== id);
      A().renderView();
    });
    const launchIds = async (ids) => {
      const link = root.querySelector("#acc-link").value.trim();
      if (!ids.length) return A().toast("Выберите хотя бы один аккаунт", "warn");
      A().toast(link ? `Запускаем (${ids.length})...` : `Открываем Roblox (${ids.length})...`, "info");
      const r = await A().invoke("accounts.launch", { ids, link });
      A().toast(r.message || "Готово", r.ok ? "ok" : "err");
    };
    root.querySelector("#acc-launch-sel").onclick = () => launchIds(state.selectedAccountIds);
    const setFarm = async (mode) => {
      const r = await A().invoke("optimizer.farmPriority", { mode });
      A().toast(r.message || "Готово", r.updated > 0 ? "ok" : "info");
    };
    root.querySelector("#acc-prio-low").onclick = () => setFarm("low");
    root.querySelector("#acc-prio-idle").onclick = () => setFarm("idle");
    root.querySelector("#acc-prio-norm").onclick = () => setFarm("normal");
    const syncMultiOpt = async () => {
      const en = !!root.querySelector("#acc-multi-opt")?.checked;
      const cap = Number(root.querySelector("#acc-multi-fps")?.value || 0);
      if (state.config.optimizer) { state.config.optimizer.multiAccountOptEnabled = en; state.config.optimizer.multiAccountOptFpsCap = cap; }
      const r = await A().invoke("optimizer.multiAccountOpt", { enabled: en, fpsCap: cap });
      A().toast(r.message || "Готово", en ? "ok" : "info");
    };
    const moChk = root.querySelector("#acc-multi-opt"); if (moChk) moChk.onchange = syncMultiOpt;
    const moFps = root.querySelector("#acc-multi-fps"); if (moFps) moFps.onchange = syncMultiOpt;
    root.querySelectorAll("[data-acc-go]").forEach(b => b.onclick = () => launchIds([b.dataset.accGo]));
    root.querySelectorAll("[data-acc-time]").forEach(b => b.onclick = () => {
      const acc = list.find(x => x.id === b.dataset.accTime);
      if (!acc) return;
      const rows = (acc.places || []).map(p => `
        <div class="set-row">
          <div style="min-width:0"><div class="set-name" style="white-space:nowrap;overflow:hidden;text-overflow:ellipsis;max-width:260px">${esc(p.name)}</div><div class="mono set-sub">${esc(p.lastPlayed)}</div></div>
          <span class="badge badge-accent">${fmtDur(p.seconds)}</span>
        </div>`).join("") || `<div class="card-desc">По этому аккаунту пока нет записанного времени в плейсах.</div>`;
      A().openModal(`
        <div class="card-head"><div class="card-title">Время @${esc(acc.username)}</div><span class="badge">${fmtDur(acc.totalPlaySec || 0)}</span></div>
        <div class="stack" style="max-height:290px;overflow-y:auto">${rows}</div>
        <div class="flex-between" style="margin-top:12px">
          <button class="btn btn-sm btn-danger" id="m-acc-rst">Сбросить</button>
          <button class="btn btn-primary" id="m-acc-cls">Закрыть</button>
        </div>`);
      document.getElementById("m-acc-cls").onclick = A().closeModal;
      document.getElementById("m-acc-rst").onclick = async () => {
        const r = await A().invoke("accounts.resetTime", { id: acc.id });
        state.accounts = r.accounts || [];
        A().closeModal(); A().toast("Счётчик времени сброшен", "ok"); A().renderView();
      };
    });
    root.querySelectorAll("[data-acc-del]").forEach(b => b.onclick = async () => {
      const r = await A().invoke("accounts.remove", { id: b.dataset.accDel });
      state.selectedAccountIds = state.selectedAccountIds.filter(x => x !== b.dataset.accDel);
      state.accounts = r.accounts || [];
      A().toast("Аккаунт удалён", "ok");
      A().renderView();
    });
  }

  return { mods, accounts, patchActiveSessions, stopSessionTimer, servers, settings, appendConsoleLine };
})();
