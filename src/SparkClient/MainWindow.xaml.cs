using System.IO;
using System.Windows;
using System.Windows.Threading;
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
            viewModel.Attach(new WebViewAutomationService(Browser));
            Browser.CoreWebView2.NavigationCompleted += async (_, _) =>
                await viewModel.RefreshLoginStatusAsync();
            var loginStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            loginStatusTimer.Tick += async (_, _) => await viewModel.RefreshLoginStatusAsync();
            loginStatusTimer.Start();
            Closed += (_, _) => loginStatusTimer.Stop();
            Browser.Source = new Uri("https://www.douyin.com/");
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"WebView2 初始化失败：{exception.Message}\n\n请安装 Microsoft Edge WebView2 Runtime 后重试。",
                "Spark Client", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void InsertFriendName_Click(object sender, RoutedEventArgs e)
    {
        TemplateEditor.Focus();
        var insertionStart = TemplateEditor.SelectionStart;
        const string placeholder = "{好友名}";
        TemplateEditor.SelectedText = placeholder;
        TemplateEditor.CaretIndex = insertionStart + placeholder.Length;
    }
}
