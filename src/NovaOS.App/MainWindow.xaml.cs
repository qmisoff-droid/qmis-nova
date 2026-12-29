using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Composition.SystemBackdrops;
using NovaOS.Presentation;
using NovaOS.Infrastructure;
using System.Text.Json;
using Windows.UI;
using Windows.UI.ViewManagement;
using Windows.Storage.Pickers;

namespace NovaOS.App;

public sealed partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }
    private readonly CancellationTokenSource lifetime = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly bool smoke = Environment.GetCommandLineArgs().Contains("--smoke-test");
    private readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NOVA-Toolkit");
    private int page, themeIndex, accentIndex, material;
    private bool ru, rebuilding, closed, dialogOpen;
    private string T(string russian,string english) => ru ? russian : english;
    private string[] Titles => [T("Обзор","Overview"),T("Мастер настройки","Setup wizard"),T("Оптимизация","Optimization"),
        T("Приложения","App Store"),T("Диагностика","Diagnostics"),T("Восстановление","Recovery"),
        T("Бенчмарки","Benchmarks"),T("Настройки","Settings")];
    private SolidColorBrush Accent => new(accentIndex switch {
        1=>Color.FromArgb(255,131,105,234),2=>Color.FromArgb(255,16,167,148),
        3=>Color.FromArgb(255,229,93,135),_=>new UISettings().GetColorValue(UIColorType.Accent)});
    public MainWindow(MainViewModel viewModel)
    {
        ViewModel=viewModel;
        InitializeComponent();
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1160,810));
        ru=ViewModel.LanguageLabel=="English";
        try {
            Directory.CreateDirectory(DataFolder);
            var file=Path.Combine(DataFolder,"appearance.json");
            if (!smoke && File.Exists(file) && JsonSerializer.Deserialize<int[]>(File.ReadAllText(file)) is
                [>=0 and <=2, >=0 and <=3, >=0 and <=2, 0 or 1, ..] a)
            {
                advanced=a.Length>4 && a[4]==1;themeIndex=a[0]; accentIndex=a[1]; material=a[2];
                if(ru!=(a[3]==1)){ViewModel.LanguageCommand.Execute(null);ru=!ru;}
            }
        } catch { Notify(T("Не удалось загрузить настройки","Settings unavailable")); }
        Nav.SelectionChanged+=(_,e)=>{
            if(!rebuilding && e.SelectedItem is NavigationViewItem { Tag: int n } && n!=page) Go(n);
        };
        timer.Tick+=async (_,_)=>await UpdateMonitor();
        Closed+=(_,_)=>{closed=true;timer.Stop();if(!polling)gpu?.Dispose();lifetime.Cancel();CancelWorkflows();};
        ApplyAppearance();
        BuildMenu();
    }
    private void ApplyAppearance()
    {
        Root.RequestedTheme=(ElementTheme)themeIndex;
        Mark.Background=Accent;
        try {
            SystemBackdrop=null;
            if(material==0 && MicaController.IsSupported()) SystemBackdrop=new MicaBackdrop();
            else if(material!=2 && DesktopAcrylicController.IsSupported()) SystemBackdrop=new DesktopAcrylicBackdrop();
        } catch {SystemBackdrop=null;}
        Root.Background=SystemBackdrop is null
            ? new SolidColorBrush(Root.ActualTheme==ElementTheme.Dark ? Color.FromArgb(255,26,28,34) : Color.FromArgb(255,245,246,250))
            : null;
    }
    private void BuildMenu()
    {
        rebuilding=true;
        Nav.MenuItems.Clear();
        string[] icons=["\uE80F","\uE945","\uE9D9","\uE719","\uE9D2","\uE777","\uE9D5","\uE713"];
        for(int i=0;i<8;i++) Nav.MenuItems.Add(new NavigationViewItem{Content=Titles[i],Tag=i,Icon=new FontIcon{Glyph=icons[i]}});
        rebuilding=false;
        Go(page);
    }
    private void Go(int index)
    {
        rebuilding=true;
        page=index;
        Nav.SelectedItem=Nav.MenuItems[index];
        rebuilding=false;
        Scroller.ChangeView(null,0,null,true);
        RefreshPage();
    }
    private void RefreshPage()
    {
        if(closed)return;
        timer.Stop();
        TitleText.Text=Titles[page];
        try {
            Host.Content=page switch {
                0=>Dashboard(),1=>Wizard(),2=>Optimization(),3=>Store(),
                4=>Diagnostics(),5=>Recovery(),6=>Benchmarks(),_=>SettingsPage()};
            if(!smoke && new UISettings().AnimationsEnabled)
                Host.ContentTransitions=new TransitionCollection{new EntranceThemeTransition{FromVerticalOffset=10}};
        } catch(Exception ex) {
            if(smoke) throw;
            Host.Content=Label(T("Раздел недоступен","Section unavailable")+" · "+ex.GetType().Name);
        }
    }
    private StackPanel Stack(double gap=14)=>new(){Spacing=gap};
    private TextBlock Label(string text,double size=14,bool bold=false,bool muted=false)=>new(){
        Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Opacity=muted ? 0.75 : 1,
        FontWeight=bold?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal};
    private Button ActionButton(string text,Action click,bool primary=false)
    {
        var b=new Button{Content=Label(text),CornerRadius=new CornerRadius(8),Padding=new Thickness(14,8,14,8)};
        AutomationProperties.SetName(b,text);
        if(primary)b.Style=(Style)Application.Current.Resources["AccentButtonStyle"];
        b.Click+=(_,_)=>click();
        return b;
    }
    private Border Card(UIElement child)
    {
        var b=new Border{Child=child,CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Padding=new Thickness(20)};
        void Paint(){
            bool dark=Root.ActualTheme==ElementTheme.Dark;
            b.Background=new SolidColorBrush(dark?Color.FromArgb(176,42,44,51):Color.FromArgb(205,255,255,255));
            b.BorderBrush=new SolidColorBrush(dark?Color.FromArgb(22,255,255,255):Color.FromArgb(20,0,0,0));
            if(new AccessibilitySettings().HighContrast)b.Background=null;
        }
        Paint(); b.ActualThemeChanged+=(_,_)=>Paint();return b;
    }
    private void Notify(string message){if(!closed){Notice.Message=message;Notice.IsOpen=true;}}
    private async Task<bool> Confirm(string title,string message)
    {
        if(dialogOpen || closed || smoke)return false;
        dialogOpen=true;
        try {
            var d=new ContentDialog{XamlRoot=Root.XamlRoot,Title=title,Content=Label(message),
                PrimaryButtonText=T("Продолжить","Continue"),CloseButtonText=T("Отмена","Cancel"),
                DefaultButton=ContentDialogButton.Close,RequestedTheme=Root.RequestedTheme};
            return await d.ShowAsync()==ContentDialogResult.Primary;
        }catch{return false;}finally{dialogOpen=false;}
    }
    private void SaveAppearance()
    {
        if(smoke)return;
        try{File.WriteAllText(Path.Combine(DataFolder,"appearance.json"),JsonSerializer.Serialize(new[]{themeIndex,accentIndex,material,ru?1:0,advanced?1:0}));}
        catch{Notify(T("Не удалось сохранить настройки","Cannot save preferences"));}
    }
    private FrameworkElement SettingsPage()
    {
        var s=Stack();
        void Choice(string name,string[] items,int selected,Action<int> change){
            var box=new ComboBox{Header=name,ItemsSource=items,SelectedIndex=selected,HorizontalAlignment=HorizontalAlignment.Stretch};
            box.SelectionChanged+=(_,_)=>{
                if(box.SelectedIndex<0 || box.SelectedIndex==selected)return;
                change(box.SelectedIndex);
                SaveAppearance();
                ApplyAppearance();BuildMenu();
            };
            s.Children.Add(box);
        }
        Choice(T("Язык","Language"),["English","Русский"],ru?1:0,i=>{ru=i==1;ViewModel.LanguageCommand.Execute(null);});
        Choice(T("Тема","Theme"),[T("Системная","System"),T("Светлая","Light"),T("Тёмная","Dark")],themeIndex,i=>themeIndex=i);
        Choice(T("Акцент графиков","Chart accent"),["Windows",T("Ирис","Iris"),T("Мята","Mint"),T("Роза","Rose")],accentIndex,i=>accentIndex=i);
        Choice(T("Материал окна","Window material"),["Mica","Acrylic",T("Сплошной фон","Solid")],material,i=>material=i);
        s.Children.Add(Label("NOVA OS Toolkit  ·  "+ViewModel.Version+"  ·  x64",13,false,true));
        return Card(s);
    }
    internal void RunSmokeTestOnLoad()=>Root.Loaded+=VerifyStartup;
    private async void VerifyStartup(object sender,RoutedEventArgs args)
    {
        Root.Loaded-=VerifyStartup;
        App.TraceStartup("root loaded");
        try{
            for(int i=1;i<=8;i++){Go(i%8);await Task.Delay(60);App.TraceStartup("page "+page);}
            await UpdateMonitor();
            await Task.Delay(350);
            await UpdateMonitor();
            if(samples.Count<2)throw new InvalidOperationException("Monitor did not return samples.");
            App.TraceStartup("read-only monitor sampled");
            await ViewModel.CheckCommand.ExecuteAsync(null);
            if(ViewModel.State==CheckState.Passed){App.TraceStartup("verified");Environment.ExitCode=0;}
        }finally{Close();}
    }
}
