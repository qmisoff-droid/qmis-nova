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

    private static readonly bool SmokeTest =
        Environment.GetCommandLineArgs().Contains("--smoke-test", StringComparer.Ordinal);

    internal static void TraceStartup(string stage)
    {
        if (SmokeTest)
            Console.WriteLine($"NOVA startup: {stage}");
    }

    private static void TraceFailure(Exception? error)
    {
        if (!SmokeTest || error is null)
            return;

        // Only type names, numeric codes and method names. Never print messages or file paths.
        for (var ex = error; ex != null; ex = ex.InnerException)
        {
            TraceStartup($"{ex.GetType().Name} 0x{ex.HResult:X8}");
            foreach (var frame in new System.Diagnostics.StackTrace(ex, false).GetFrames().Take(10))
            {
                var method = frame.GetMethod();
                TraceStartup($"{method?.DeclaringType?.Name}.{method?.Name}");
            }
        }
    }

    public App()
    {
        TraceStartup("application");
        UnhandledException += (_, args) => TraceFailure(args.Exception);
        InitializeComponent();
        TraceStartup("resources loaded");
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
        TraceStartup("creating window");
        _window = _services.GetRequiredService<MainWindow>();
        _window.Closed += (_, _) =>
        {
            _window.ViewModel.CheckCommand.Cancel();
            _services.Dispose();
        };

        if (SmokeTest)
        {
            Environment.ExitCode = 1;
            _window.RunSmokeTestOnLoad();
        }

        TraceStartup("activating");
        _window.Activate();
        _logger.LogInformation(1, "Window activated");
    }
}
