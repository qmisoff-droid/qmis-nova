using Microsoft.UI.Xaml;
using NovaOS.Presentation;

namespace NovaOS.App;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }

    public MainWindow(MainViewModel viewModel)
    {
        ViewModel = viewModel;
        App.TraceStartup("loading window XAML");
        InitializeComponent();
        App.TraceStartup("window XAML loaded");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(720, 510));
    }

    internal void RunSmokeTestOnLoad() => Root.Loaded += VerifyStartup;

    private async void VerifyStartup(object sender, RoutedEventArgs args)
    {
        Root.Loaded -= VerifyStartup;
        App.TraceStartup("root loaded");
        try
        {
            await ViewModel.CheckCommand.ExecuteAsync(null);
            if (ViewModel.State == CheckState.Passed)
            {
                App.TraceStartup("verified");
                Environment.ExitCode = 0;
            }
        }
        finally
        {
            Close();
        }
    }
}
