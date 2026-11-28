using System.Windows;

namespace WPFAccts;

public partial class App : Application
{
    internal static string DataFolder => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WPFAccts");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains("--initialize-database"))
        {
            try
            {
                using var db = new Data.LocalDatabase(DataFolder).Open();
                Console.WriteLine($"Ready: {db.DataSource} / {db.Database}");
                Shutdown(0);
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); Shutdown(1); }
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
