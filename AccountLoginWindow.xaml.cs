using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace AetherStrap;

public partial class AccountLoginWindow : Window
{
    private readonly string _tempDir;
    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private readonly TaskCompletionSource<string?> _tcs = new();
    private bool _done;

    private readonly bool _quickLogin;
    public Task<string?> ResultTask => _tcs.Task;

    public AccountLoginWindow(bool quickLogin = false)
    {
        _quickLogin = quickLogin;
        InitializeComponent();
        _tempDir = Path.Combine(Path.GetTempPath(), $"zero_login_{Guid.NewGuid():N}");
        if (_quickLogin)
            StatusText.Text = "Нажмите «Quick Sign In» внизу формы → введите 6-значный код в браузере (Настройки → Быстрый вход).";
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _pollTimer.Stop();
            if (!_done) _tcs.TrySetResult(null);
            TryCleanTemp();
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: _tempDir);
            await Browser.EnsureCoreWebView2Async(env);
            if (_quickLogin)
            {
                Browser.CoreWebView2.NavigationCompleted += async (_, _) =>
                {
                    try
                    {
                        await Task.Delay(700);
                        await Browser.CoreWebView2.ExecuteScriptAsync(
                            "(function(){var btns=[...document.querySelectorAll('button,a')];var b=btns.find(x=>/quick\\s*(sign|log)\\s*in|быстрый\\s*вход|email\\s*me\\s*a\\s*one-time/i.test(x.innerText||''));if(b){b.scrollIntoView({block:'center'});}})();");
                    }
                    catch { }
                };
            }
            Browser.CoreWebView2.Navigate("https://www.roblox.com/login");
            _pollTimer.Tick += OnPollCookie;
            _pollTimer.Start();
        }
        catch (Exception ex)
        {
            StatusText.Text = "Ошибка встроенного браузера: " + ex.Message;
        }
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

    private void TryCleanTemp()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(800);
            try { if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true); } catch { }
        });
    }
}