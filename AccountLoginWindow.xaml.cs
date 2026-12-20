using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using AetherStrap.Services;
using Microsoft.Web.WebView2.Core;

namespace AetherStrap;

public partial class AccountLoginWindow : Window
{
    private readonly string _profileDir;
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private readonly TaskCompletionSource<string?> _tcs = new();
    private bool _done;
    private bool _initialized;

    private readonly bool _quickLogin;
    public Task<string?> ResultTask => _tcs.Task;

    public AccountLoginWindow(bool quickLogin = false)
    {
        _quickLogin = quickLogin;
        InitializeComponent();
        _profileDir = Path.Combine(AppPaths.CacheDir, "WebLoginProfile");
        if (_quickLogin)
            StatusText.Text = "Нажмите «Quick Sign In» → введите 6-значный код в браузере (Настройки → Быстрый вход).";
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _pollTimer.Stop();
            if (!_done) _tcs.TrySetResult(null);
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Activate();
        await InitAndNavigateAsync();
    }

    private async Task InitAndNavigateAsync()
    {
        OverlayTitle.Text = "Открываем roblox.com/login...";
        OverlaySub.Text = "Обычно занимает 1–3 секунды. Если страница не грузится — проверьте интернет или VPN.";
        InfoOverlay.Visibility = Visibility.Visible;

        try
        {
            if (!_initialized)
            {
                Directory.CreateDirectory(_profileDir);
                var opts = new CoreWebView2EnvironmentOptions("--disable-gpu-sandbox");
                var env = await CoreWebView2Environment.CreateAsync(null, _profileDir, opts);
                await Browser.EnsureCoreWebView2Async(env);
                _initialized = true;

                Browser.CoreWebView2.NavigationStarting += (_, _) =>
                {
                    Dispatcher.Invoke(() => StatusText.Text = "Загрузка roblox.com...");
                };
                Browser.CoreWebView2.NavigationCompleted += async (_, ev) =>
                {
                    if (!ev.IsSuccess)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            OverlayTitle.Text = "Не удалось загрузить страницу входа";
                            OverlaySub.Text = $"Код ошибки: {ev.WebErrorStatus}. Проверьте интернет / VPN или нажмите «В браузере» и войдите по токену.";
                            StatusText.Text = $"Ошибка загрузки ({ev.WebErrorStatus})";
                            InfoOverlay.Visibility = Visibility.Visible;
                        });
                        return;
                    }
                    Dispatcher.Invoke(() =>
                    {
                        InfoOverlay.Visibility = Visibility.Collapsed;
                        StatusText.Text = _quickLogin
                            ? "Нажмите «Quick Sign In» → введите код в браузере."
                            : "После входа окно закроется само (токен шифруется DPAPI).";
                    });
                    if (_quickLogin)
                    {
                        try
                        {
                            await Task.Delay(600);
                            await Browser.CoreWebView2.ExecuteScriptAsync(
                                "(function(){var btns=[...document.querySelectorAll('button,a')];var b=btns.find(x=>/quick\\s*(sign|log)\\s*in|быстрый\\s*вход|email\\s*me\\s*a\\s*one-time/i.test(x.innerText||''));if(b){b.scrollIntoView({block:'center'});}})();");
                        }
                        catch { }
                    }
                };
                Browser.CoreWebView2.ProcessFailed += (_, _) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        OverlayTitle.Text = "Браузер перезапускается...";
                        OverlaySub.Text = "Не хватило памяти или сбой WebView2. Нажмите «Повторить» или «В браузере».";
                        InfoOverlay.Visibility = Visibility.Visible;
                    });
                };

                _pollTimer.Tick += OnPollCookie;
                _pollTimer.Start();
            }

            try { Browser.CoreWebView2.CookieManager.DeleteAllCookies(); } catch { }
            Browser.CoreWebView2.Navigate("https://www.roblox.com/login");
        }
        catch (Exception ex)
        {
            OverlayTitle.Text = "Не удалось запустить встроенный браузер";
            OverlaySub.Text = $"{ex.Message}\nНажмите «В браузере» и добавьте аккаунт через кнопку «По токену».";
            StatusText.Text = "Ошибка WebView2";
            InfoOverlay.Visibility = Visibility.Visible;
        }
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        await InitAndNavigateAsync();
    }

    private void OnOpenExternalClick(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("https://www.roblox.com/login") { UseShellExecute = true }); } catch { }
    }

    private async void OnPollCookie(object? sender, EventArgs e)
    {
        if (_done || Browser.CoreWebView2 == null) return;
        try
        {
            var cookies = await Browser.CoreWebView2.CookieManager.GetCookiesAsync("https://www.roblox.com");
            var sec = cookies.FirstOrDefault(c => c.Name == ".ROBLOSECURITY");
            if (sec != null && !string.IsNullOrWhiteSpace(sec.Value) && sec.Value.Length > 50)
            {
                _done = true;
                _pollTimer.Stop();
                StatusText.Text = "Вход выполнен! Сохраняем аккаунт...";
                _tcs.TrySetResult(sec.Value);
                Close();
            }
        }
        catch { }
    }
}
