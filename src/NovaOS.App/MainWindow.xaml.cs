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
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory,"Assets","Nova.ico"));
        Brand.Source=new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory,"Assets","Nova.png")));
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
        Nav.MenuItems.Clear();Nav.FooterMenuItems.Clear();
        string[] icons=["\uE80F","\uE945","\uE9D9","\uE719","\uE9D2","\uE777","\uE9D5","\uE713"];
        for(int i=0;i<8;i++){
            var item=new NavigationViewItem{Content=Titles[i],Tag=i,Icon=new FontIcon{Glyph=icons[i]},Margin=new Thickness(4,3,4,3),CornerRadius=new CornerRadius(10)};
            AutomationProperties.SetName(item,Titles[i]);
            ToolTipService.SetToolTip(item,Titles[i]);
            if(i==7)Nav.FooterMenuItems.Add(item);else Nav.MenuItems.Add(item);
        }
        rebuilding=false;
        Go(page);
    }
    private void Go(int index)
    {
        rebuilding=true;
        if(page!=index)Notice.IsOpen=false;
        page=index;
        Nav.SelectedItem=index==7?Nav.FooterMenuItems[0]:Nav.MenuItems[index];
        rebuilding=false;
        Scroller.ChangeView(null,0,null,true);
        RefreshPage();
    }
    private void RefreshPage()
    {
        if(closed)return;
        timer.Stop();
        TitleText.Text=Titles[page];
        SectionHint.Text=page switch {
            0=>UptimeText(),
            1=>T("План настройки хранится на этом компьютере","Your setup plan stays on this computer"),
            2=>T("Просмотрите изменения профиля и подтвердите каждое отдельно","Review the profile and approve each change separately"),
            3=>T("Выберите программы для установки через WinGet","Choose applications to install with WinGet"),
            4=>T("Локальная проверка и экспорт отчёта","Local checks and report export"),
            5=>T("Точки восстановления и история изменений","Restore points and change history"),
            6=>T("Тесты появятся в следующих версиях","Tests are planned for future releases"),
            _=>T("Язык и внешний вид","Language and appearance")};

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
    private StackPanel Stack(double gap=16)=>new(){Spacing=gap};
    private TextBlock Label(string text,double size=14,bool bold=false,bool muted=false)=>new(){
        Text=text,FontSize=size,TextWrapping=TextWrapping.Wrap,Opacity=muted ? 0.75 : 1,
        FontWeight=bold?Microsoft.UI.Text.FontWeights.SemiBold:Microsoft.UI.Text.FontWeights.Normal};
    private Button ActionButton(string text,Action click,bool primary=false)
    {
        var b=new Button{Content=Label(text),CornerRadius=new CornerRadius(10),MinHeight=40,Padding=new Thickness(18,9,18,9)};
        AutomationProperties.SetName(b,text);
        if(primary){
            b.Style=(Style)Application.Current.Resources["AccentButtonStyle"];
            if(!new AccessibilitySettings().HighContrast){
                var color=Accent.Color;
                double L(byte v)=>v<11?v/3294.6:Math.Pow((v/255d+.055)/1.055,2.4);
                b.Background=Accent;
                b.Foreground=new SolidColorBrush(.2126*L(color.R)+.7152*L(color.G)+.0722*L(color.B)>.179?Microsoft.UI.Colors.Black:Microsoft.UI.Colors.White);
            }
        }
        b.Click+=(_,_)=>click();
        return b;
    }
    private Grid Pair(FrameworkElement first, FrameworkElement second,double threshold=680)
    {
        var g=new Grid{ColumnSpacing=16,RowSpacing=16};
        g.ColumnDefinitions.Add(new ColumnDefinition());g.ColumnDefinitions.Add(new ColumnDefinition());
        g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        g.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        g.Children.Add(first);g.Children.Add(second);
        void Arrange(){
            bool two=g.ActualWidth>=threshold;
            Grid.SetColumnSpan(first,two?1:2);Grid.SetColumnSpan(second,two?1:2);
            Grid.SetColumn(second,two?1:0);Grid.SetRow(second,two?0:1);
            g.RowSpacing=two?0:16;
        }
        Arrange();g.SizeChanged+=(_,_)=>Arrange();return g;
    }
    private Border Card(UIElement child,bool featured=false)
    {
        var b=new Border{Child=child,CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Padding=new Thickness(20)};
        void Paint(){
            bool dark=Root.ActualTheme==ElementTheme.Dark;
            b.Background=new SolidColorBrush(dark?Color.FromArgb(210,36,39,49):Color.FromArgb(230,255,255,255));
            b.BorderBrush=new SolidColorBrush(dark?Color.FromArgb(22,255,255,255):Color.FromArgb(20,0,0,0));
            if(featured){
                var a=Accent.Color;
                var brush=new LinearGradientBrush{StartPoint=new Windows.Foundation.Point(0,0),EndPoint=new Windows.Foundation.Point(1,1)};
                brush.GradientStops.Add(new GradientStop{Color=Color.FromArgb(dark?(byte)58:(byte)38,a.R,a.G,a.B),Offset=0});
                brush.GradientStops.Add(new GradientStop{Color=((SolidColorBrush)b.Background).Color,Offset=1});
                b.Background=brush;
            }
            if(new AccessibilitySettings().HighContrast){b.Background=null;b.BorderBrush=TitleText.Foreground;}
        }
        Paint(); b.ActualThemeChanged+=(_,_)=>Paint();return b;
    }
    private void Notify(string message,InfoBarSeverity severity=InfoBarSeverity.Informational){
        if(closed)return;
        Notice.Severity=severity; Notice.Message=message;Notice.IsOpen=true;
    }
    private async Task<bool> Confirm(string title,string message)
    {
        if(dialogOpen || closed || smoke)return false;
        dialogOpen=true;
        try {
            var detail=Stack(12);
            detail.Children.Add(Label(message));
            var d=new ContentDialog{XamlRoot=Root.XamlRoot,Title=Label(title,21,true),
                Content=new ScrollViewer{MaxHeight=320,Content=detail},CornerRadius=new CornerRadius(16),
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
        var choices=new List<FrameworkElement>();
        void Choice(string name,string[] items,int selected,Action<int> change){
            var box=new ComboBox{Header=name,ItemsSource=items,SelectedIndex=selected,HorizontalAlignment=HorizontalAlignment.Stretch};
            box.SelectionChanged+=(_,_)=>{
                if(box.SelectedIndex<0 || box.SelectedIndex==selected)return;
                change(box.SelectedIndex);
                SaveAppearance();
                ApplyAppearance();BuildMenu();
            };
            choices.Add(Card(box));
        }
        Choice(T("Язык","Language"),["English","Русский"],ru?1:0,i=>{ru=i==1;ViewModel.LanguageCommand.Execute(null);});
        Choice(T("Тема","Theme"),[T("Системная","System"),T("Светлая","Light"),T("Тёмная","Dark")],themeIndex,i=>themeIndex=i);
        Choice(T("Акцент интерфейса","Interface accent"),["Windows",T("Ирис","Iris"),T("Мята","Mint"),T("Роза","Rose")],accentIndex,i=>accentIndex=i);
        Choice(T("Материал окна","Window material"),["Mica","Acrylic",T("Сплошной фон","Solid")],material,i=>material=i);
        s.Children.Add(Pair(choices[0],choices[1],580));
        s.Children.Add(Pair(choices[2],choices[3],580));
        s.Children.Add(Label("NOVA OS Toolkit  ·  "+ViewModel.Version+"  ·  x64",13,false,true));
        return s;
    }
    // Capture only the appearance controls, never hardware, account data or user files.
    private async Task PreviewSettings()
    {
        if(Environment.GetEnvironmentVariable("NOVA_PREVIEW")!="settings" || page!=7)return;
        try{
            // RenderTargetBitmap omits compositor backdrops. Use the actual solid fallback for this capture.
            var background=Root.Background;
            Root.Background=new SolidColorBrush(Root.ActualTheme==ElementTheme.Dark ? Color.FromArgb(255,26,28,34) : Color.FromArgb(255,245,246,250));
            await Task.Delay(350);
            var image=new Microsoft.UI.Xaml.Media.Imaging.RenderTargetBitmap();
            await image.RenderAsync(Root,870,0);
            Root.Background=background;
            var pixels=await image.GetPixelsAsync();
            using var stream=new Windows.Storage.Streams.InMemoryRandomAccessStream();
            var encoder=await Windows.Graphics.Imaging.BitmapEncoder.CreateAsync(Windows.Graphics.Imaging.BitmapEncoder.JpegEncoderId,stream);
            using var reader=Windows.Storage.Streams.DataReader.FromBuffer(pixels);
            var bytes=new byte[pixels.Length];reader.ReadBytes(bytes);
            encoder.SetPixelData(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8,Windows.Graphics.Imaging.BitmapAlphaMode.Ignore,
                (uint)image.PixelWidth,(uint)image.PixelHeight,96,96,bytes);
            await encoder.FlushAsync();
            stream.Seek(0);
            using var output=new Windows.Storage.Streams.DataReader(stream);
            await output.LoadAsync((uint)stream.Size);
            var jpg=new byte[stream.Size];output.ReadBytes(jpg);
            var data=Convert.ToBase64String(jpg);
            for(int i=0;i<data.Length;i+=3000)App.TraceStartup("appearance-jpeg "+data.Substring(i,Math.Min(3000,data.Length-i)));
        }catch(Exception e){App.TraceStartup("Preview unavailable "+e.GetType().Name);}
    }
    internal void RunSmokeTestOnLoad()=>Root.Loaded+=VerifyStartup;
    private async void VerifyStartup(object sender,RoutedEventArgs args)
    {
        Root.Loaded-=VerifyStartup;
        App.TraceStartup("root loaded");
        try{
            // Exercise the new routes in memory. Never start a check, install or setting change.
            _flowPlan=new Plan();
            for(int i=1;i<=8;i++){
                Go(i%8);
                await Task.Delay(60);
                if(page==1){
                    for(int step=0;step<=5;step++){
                        CurrentPlan.Step=step;
                        RefreshPage();
                        await Task.Delay(60);
                    }
                    App.TraceStartup("wizard plan, steps and summary rendered");
                }
                if(page==2){
                    foreach(var group in Enum.GetValues<SettingGroup>()){
                        _settingGroup=group;
                        RefreshPage();
                        await Task.Delay(60);
                    }
                    App.TraceStartup("optimization groups rendered");
                }
                if(page==7)await PreviewSettings();
                App.TraceStartup("page "+page);
            }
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
