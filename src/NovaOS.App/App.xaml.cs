using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using NovaOS.Core;
using NovaOS.Infrastructure;
using NovaOS.Presentation;

namespace NovaOS.App;

public partial class App : Application
{
    private readonly ServiceProvider _services;
    private readonly ILogger<App> _logger;
    private MainWindow? _window;

    public App()
    {
        InitializeComponent();
        _services = new ServiceCollection()
            .AddLogging(builder => builder.AddDebug())
            .AddSingleton(CultureInfo.CurrentUICulture)
            .AddSingleton<IComponentReader, ComponentReader>()
            .AddSingleton<InstallationCheck>()
            .AddSingleton<MainViewModel>()
            .AddSingleton<MainWindow>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _logger = _services.GetRequiredService<ILogger<App>>();
        UnhandledException += (_, _) => _logger.LogCritical(901, "Unhandled application error");
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = _services.GetRequiredService<MainWindow>();
        _window.Closed += (_, _) =>
        {
            _window.ViewModel.CheckCommand.Cancel();
            _services.Dispose();
        };

        if (Environment.GetCommandLineArgs().Contains("--smoke-test", StringComparer.Ordinal))
        {
            Environment.ExitCode = 1;
            _window.RunSmokeTestOnLoad();
        }

        _window.Activate();
        _logger.LogInformation(1, "Window activated");
    }
}
