using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using SparkClient.Services;
using SparkClient.ViewModels;

namespace SparkClient;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainWindow_Loaded;
        if (DataContext is not MainViewModel viewModel) return;

        try
        {
            var store = new SettingsStore();
            Directory.CreateDirectory(store.BrowserDataDirectory);
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: store.BrowserDataDirectory);
            await Browser.EnsureCoreWebView2Async(environment);
            Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
            Browser.CoreWebView2.Settings.AreDevToolsEnabled = true;
            Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
            Browser.CoreWebView2.Settings.IsWebMessageEnabled = true;
            Browser.Source = new Uri("https://www.douyin.com/");
            viewModel.Attach(new WebViewAutomationService(Browser));
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"WebView2 初始化失败：{exception.Message}\n\n请安装 Microsoft Edge WebView2 Runtime 后重试。",
                "Spark Client", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
