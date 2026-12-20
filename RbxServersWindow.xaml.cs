using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using AetherStrap.Services;
using Microsoft.Web.WebView2.Core;

namespace AetherStrap;

public partial class RbxServersWindow : Window
{
    private readonly string _startUrl;
    private readonly LauncherService _launcher;
    private string _currentUrl;

    public RbxServersWindow(string url, string? title, LauncherService launcher)
    {
        _startUrl = url;
        _currentUrl = url;
        _launcher = launcher;
        InitializeComponent();
        TitleText.Text = string.IsNullOrWhiteSpace(title) ? url : title;
        try
        {
            var isDark = string.Equals((System.Windows.Application.Current as App)?.Config?.Config.Appearance.IconVariant, "dark", StringComparison.OrdinalIgnoreCase);
            var ico = Path.Combine(AppContext.BaseDirectory, "Assets", isDark ? "zero-dark.ico" : "zero.ico");
            if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico, UriKind.Absolute), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch { }
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var userData = Path.Combine(AppPaths.BaseDir, "webview_rbxservers");
            Directory.CreateDirectory(userData);
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: userData);
            await Browser.EnsureCoreWebView2Async(env);

            Browser.CoreWebView2.NavigationStarting += (_, ev) =>
            {
                var uri = ev.Uri ?? "";
                if (uri.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase))
                {
                    ev.Cancel = true;
                    _ = _launcher.LaunchRobloxAsync(rawProtocolUri: uri);
                    return;
                }
                _currentUrl = uri;
            };
            Browser.CoreWebView2.NewWindowRequested += (_, ev) =>
            {
                var uri = ev.Uri ?? "";
                if (uri.StartsWith("roblox-player:", StringComparison.OrdinalIgnoreCase) || uri.StartsWith("roblox:", StringComparison.OrdinalIgnoreCase))
                {
                    ev.Handled = true;
                    _ = _launcher.LaunchRobloxAsync(rawProtocolUri: uri);
                }
                else if (uri.StartsWith("https://rbxservers.xyz/", StringComparison.OrdinalIgnoreCase))
                {
                    ev.Handled = true;
                    Browser.CoreWebView2.Navigate(uri);
                }
            };
            Browser.CoreWebView2.SourceChanged += (_, _) =>
            {
                _currentUrl = Browser.CoreWebView2.Source;
                BtnBack.IsEnabled = Browser.CoreWebView2.CanGoBack;
            };
            Browser.CoreWebView2.Navigate(_startUrl);
        }
        catch (Exception ex)
        {
            TitleText.Text = "Ошибка встроенного браузера: " + ex.Message;
        }
    }

    private void OnBack(object sender, RoutedEventArgs e)
    {
        if (Browser.CoreWebView2?.CanGoBack == true) Browser.CoreWebView2.GoBack();
    }

    private void OnReload(object sender, RoutedEventArgs e) => Browser.CoreWebView2?.Reload();

    private void OnOpenExternal(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_currentUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(_currentUrl) { UseShellExecute = true });
        }
        catch { }
    }
}
