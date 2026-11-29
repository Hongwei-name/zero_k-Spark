using System.Windows;

namespace SparkClient;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            MessageBox.Show($"客户端发生未处理异常：\n{args.ExceptionObject}", "Spark Client", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        base.OnStartup(e);
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
