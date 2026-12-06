using System.Diagnostics;
using System.Reflection;
using System.Windows;

namespace DevLink.App;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => NativeTheme.UseDarkTitleBar(this);
        var v = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        VersionText.Text = "Version " + v.Split('+')[0] + " (preview)";
    }

    void Repo_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(MainWindow.RepoUrl) { UseShellExecute = true });
}
