using System.Reflection;
using System.Globalization;
using System.Resources;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using NovaOS.Core;

namespace NovaOS.Presentation;

public enum CheckState { Ready, Running, Passed, Incomplete, Cancelled, Failed }

public sealed class MainViewModel : ObservableObject
{
    private static readonly ResourceManager Resources =
        new("NovaOS.Presentation.Strings", typeof(MainViewModel).Assembly);
    private readonly InstallationCheck _check;
    private readonly ILogger<MainViewModel> _log;
    private CultureInfo _culture;
    private CheckResult? _result;
    private CheckState _state;

    public MainViewModel(InstallationCheck check, ILogger<MainViewModel> log, CultureInfo culture)
    {
        _check = check;
        _log = log;
        _culture = culture;
        CheckCommand = new AsyncRelayCommand(RunAsync);
        CancelCommand = CheckCommand.CreateCancelCommand();
        LanguageCommand = new RelayCommand(SwitchLanguage);
    }

    public IAsyncRelayCommand CheckCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand LanguageCommand { get; }
    public string Heading => Text(nameof(Heading));
    public string Description => Text(nameof(Description));
    public string CheckLabel => Text(nameof(CheckLabel));
    public string CancelLabel => Text(nameof(CancelLabel));
    public string LanguageLabel => Text(nameof(LanguageLabel));
    public string Version => "v" + (typeof(MainViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? typeof(MainViewModel).Assembly.GetName().Version?.ToString(3));

    public CheckState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
                OnPropertyChanged(nameof(Status));
        }
    }

    public string Status => State switch
    {
        CheckState.Passed => string.Format(_culture, Text("Passed"), _result!.Total),
        CheckState.Incomplete => string.Format(_culture, Text("Incomplete"),
            string.Join(", ", _result!.Unavailable.Select(c => $"NovaOS.{c}.dll"))),
        _ => Text(State.ToString())
    };

    private string Text(string key) => Resources.GetString(key, _culture)
        ?? throw new MissingManifestResourceException(key);

    private void SwitchLanguage()
    {
        _culture = CultureInfo.GetCultureInfo(_culture.TwoLetterISOLanguageName == "ru" ? "en" : "ru");
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(CheckLabel));
        OnPropertyChanged(nameof(CancelLabel));
        OnPropertyChanged(nameof(LanguageLabel));
        OnPropertyChanged(nameof(Status));
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        State = CheckState.Running;
        _log.LogInformation(100, "Component check started");
        try
        {
            // Opening a local file can block before the first asynchronous read.
            _result = await Task.Run(() => _check.RunAsync(cancellationToken), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            State = _result.Succeeded ? CheckState.Passed : CheckState.Incomplete;
            _log.LogInformation(101, "Component check completed: {Result}", State);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            State = CheckState.Cancelled;
            _log.LogInformation(102, "Component check cancelled");
        }
        catch (Exception)
        {
            // The UI and logs must not reveal local paths or exception payloads.
            State = CheckState.Failed;
            _log.LogError(103, "Component check failed");
        }
    }
}
