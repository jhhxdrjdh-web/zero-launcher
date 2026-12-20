window.I18N = {
  ru: {
    g_core: "ОСНОВНОЕ", g_engine: "ТЮНИНГ", g_live: "ОНЛАЙН И СИСТЕМА",
    nav_home: "Главная", nav_playtime: "Время в играх", nav_charts: "Топ игр", nav_private: "Приватные сервера", nav_versions: "Версии Roblox", nav_pc: "Оптимизация и ПК",
    nav_fflags: "FastFlags", nav_fonts: "Шрифты", nav_mods: "Моды и Ассеты",
    nav_servers: "Серверы и RPC", nav_settings: "Стиль и Система",
    quickLaunch: "Играть", multiShort: "Мульти-окна",
    ready: "Готов к запуску", running: "Roblox запущен",
    launchBtn: "Запустить Roblox", killAll: "Закрыть все", autoOptNow: "Автооптимизация ПК",
    applyAll: "Применить всё", placePlaceholder: "PlaceId или ссылка roblox.com/games/...",
    join: "Войти", download: "Скачать", activate: "Выбрать", active: "Активна", installed: "Установлена",
    delete: "Удалить", cancel: "Отмена", refresh: "Обновить", openFolder: "Папка", save: "Сохранить"
  },
  en: {
    g_core: "CORE", g_engine: "TUNING", g_live: "LIVE & SYSTEM",
    nav_home: "Home", nav_playtime: "Playtime", nav_charts: "Top Games", nav_private: "Private Servers", nav_versions: "Roblox Versions", nav_pc: "Optimize & PC",
    nav_fflags: "FastFlags", nav_fonts: "Font Studio", nav_mods: "Mods & Assets",
    nav_servers: "Servers & RPC", nav_settings: "Style & System",
    quickLaunch: "Play", multiShort: "Multi-Instance",
    ready: "Ready to launch", running: "Roblox running",
    launchBtn: "Launch Roblox", killAll: "Kill All", autoOptNow: "Auto-Optimize PC",
    applyAll: "Apply All", placePlaceholder: "PlaceId or roblox.com/games/... URL",
    join: "Join", download: "Download", activate: "Activate", active: "Active", installed: "Installed",
    delete: "Delete", cancel: "Cancel", refresh: "Refresh", openFolder: "Folder", save: "Save"
  }
};

window.t = function(k) {
  const lang = window.Aether?.state?.config?.language || "ru";
  return (window.I18N[lang] && window.I18N[lang][k]) || window.I18N.ru[k] || k;
};
