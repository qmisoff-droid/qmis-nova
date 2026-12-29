using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Automation;
using NovaOS.Infrastructure;
using Windows.Storage.Pickers;
using System.Runtime.InteropServices;
using System.Diagnostics;

namespace NovaOS.App;

public sealed partial class MainWindow
{
    private readonly LocalMonitor monitor=new();
    private readonly Queue<(long Time,double? Cpu,double? Ram)> samples=new();
    private bool polling, lowSpaceNotified;
    private TextBlock uptime=null!, health=null!;
    private bool advanced;
    private string UptimeText()=>RuntimeInformation.OSDescription+"   ·   "+T("Время работы","Uptime")+" "+TimeSpan.FromMilliseconds(Environment.TickCount64).ToString(@"d\.hh\:mm");
    private GpuCounters? gpu;
    private (double? Busy,double? Dedicated) ReadGpu()
    {
        try { return (gpu??=new GpuCounters()).Read(); }
        catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException or UnauthorizedAccessException){return default;}
    }
    private TextBlock usage=null!, hardware=null!, disks=null!, network=null!;
    private Canvas graph=null!;
    private string Missing=>T("Нет данных","Unavailable");
    private WindowsSnapshot? snapshot;
    private DateTime? snapshotTime;
    private bool checkingWindows;
    private string SnapshotText()
    {
        if(snapshot is not { } x)return T("Локальная проверка ещё не выполнена","Local check not run yet");
        string Count(int? n)=>n?.ToString()??Missing;
        return $"{snapshotTime:t}  ·  "+T("Кэш Windows Update","Windows Update cache")+"   "+Count(x.Updates)
            +"  ·  "+T("из них драйверов","including drivers")+"   "+Count(x.Drivers)
            +"\n"+T("Устройства с ошибками","Devices reporting errors")+"   "+Count(x.Devices)
            +"\n"+T("Лицензия Windows","Windows license")+"   "+(x.Licensed switch{true=>T("Активирована","Activated"),false=>T("Активация не подтверждена","Activation not confirmed"),_=>Missing})
            +"\n"+(string.IsNullOrWhiteSpace(x.Storage)?T("Состояние дисков недоступно","Drive health unavailable"):x.Storage)
            +"\nLibreHardwareMonitor · "+(x.SensorState switch{
                "Missing"=>T("Провайдер WMI не обнаружен","WMI provider not found"),
                "Denied"=>T("Нет доступа к датчикам","Sensor access denied"),
                "Ready"=>"CPU "+Temp(x.Temperature)+"   /   GPU "+Temp(x.GpuTemperature),
                _=>T("Ошибка чтения датчиков","Sensor read error")});
        string Temp(double? v)=>v is double c?$"{c:F1} °C":T("нет подходящего датчика","no matching sensor");
    }
    private FrameworkElement WindowsStatus()
    {
        var box=Stack(8);
        box.Children.Add(Label(T("Состояние Windows","Windows status"),17,true));
        box.Children.Add(Label(SnapshotText()));
        box.Children.Add(Label(T("По локальному кэшу без поиска в интернете. Данные могут устареть.","Offline cache only. Results may be stale."),12,false,true));
        var read=ActionButton(checkingWindows?T("Читаем…","Reading…"):T("Обновить сведения","Refresh details"),async ()=>{
            if(checkingWindows||smoke)return;
            checkingWindows=true;RefreshPage();
            try{
                var result=await Task.Run(()=>WindowsSnapshot.Read(lifetime.Token));
                snapshot=result;snapshotTime=DateTime.Now;
                if(result.Devices>0)Notify(T("Есть устройства с ошибками. Откройте диагностику.","Device errors detected. Open Diagnostics."));
                else Notify(T("Сведения обновлены","Details refreshed"));
            }catch{Notify(T("Часть служб недоступна или проверка превысила лимит времени","Services unavailable or check timed out"));}
            finally{checkingWindows=false;if(!closed && page is 0 or 1)RefreshPage();}
        });
        read.IsEnabled=!checkingWindows;
        box.Children.Add(read);return Card(box);
    }
    private ProgressRing cpuGauge=null!,ramGauge=null!;
    private FrameworkElement Dashboard()
    {
        var s=Stack(16);
        var top=Stack(14);
        bool hidden;
        try{hidden=Operations.Read("HideComputer")!=false;}catch{hidden=true;}
        top.Children.Add(Label(hidden?T("Этот компьютер","This PC"):Environment.MachineName,22,true));
        uptime=SectionHint;
        health=Label(T("Свободное место · ожидаем данные","Disk space · waiting for samples"));
        top.Children.Add(health);
        top.Children.Add(ActionButton(T("Открыть мастер настройки","Start setup"),()=>Go(1),true));
        top.Children.Add(ActionButton(T("Диагностика","Diagnostics"),()=>Go(4)));
        top.Children.Add(ActionButton(T("Установить программы","Install apps"),()=>Go(3)));
        var perf=Stack(10);
        usage=Label(T("Сбор показателей…","Sampling…"),17,true);
        var gauges=new StackPanel{Spacing=10,Orientation=Orientation.Horizontal};
        perf.Children.Add(Label(T("Нагрузка за минуту","Last minute"),19,true));
        ProgressRing Meter(string name,Brush color){
            var ring=new ProgressRing{IsIndeterminate=false,IsActive=true,Width=34,Height=34,Maximum=100,Foreground=color,Visibility=Visibility.Collapsed};
            AutomationProperties.SetName(ring,name);
            gauges.Children.Add(ring);gauges.Children.Add(Label(name,13,true));
            return ring;
        }
        cpuGauge=Meter("CPU",Accent);ramGauge=Meter("RAM",new SolidColorBrush(Microsoft.UI.Colors.Gray));
        perf.Children.Add(gauges);
        perf.Children.Add(usage);
        graph=new Canvas{Height=95,HorizontalAlignment=HorizontalAlignment.Stretch};
        graph.SizeChanged+=(_,_)=>Draw();
        graph.Background=new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        var point=Label(T("Выберите точку графика","Select a graph sample"),12,false,true);
        void Inspect(double fraction){
            if(samples.Count==0)return;
            long time=Environment.TickCount64;
            var target=time-(1-Math.Clamp(fraction,0,1))*60000;
            var near=samples.MinBy(x=>Math.Abs(x.Time-target));
            string F(double? n)=>n.HasValue?$"{n:F1}%":Missing;
            point.Text=Math.Abs(near.Time-target)>3000?Missing:$"−{(time-near.Time)/1000} s    CPU {F(near.Cpu)}    RAM {F(near.Ram)}";
        }
        graph.PointerMoved+=(_,e)=>Inspect(e.GetCurrentPoint(graph).Position.X/Math.Max(1,graph.ActualWidth));
        graph.Tapped+=(_,e)=>Inspect(e.GetPosition(graph).X/Math.Max(1,graph.ActualWidth));
        var graphHost=new ContentControl{Content=graph,IsTabStop=true,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        AutomationProperties.SetName(graphHost,T("График. Стрелками выберите отсчёт","Chart. Use arrows to select a sample"));
        double cursor=1;
        graphHost.KeyDown+=(_,e)=>{
            if(e.Key is Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right){
                cursor=Math.Clamp(cursor+(e.Key==Windows.System.VirtualKey.Left?-1:1)/30d,0,1);
                Inspect(cursor);e.Handled=true;
            }
        };
        AutomationProperties.SetLiveSetting(point,Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        perf.Children.Add(graphHost);
        perf.Children.Add(point);
        perf.Children.Add(Label(T("60 с   ·   CPU — цветная линия   /   RAM — серая","60 s   ·   CPU — accent   /   RAM — grey"),12,false,true));
        network=Label("");
        perf.Children.Add(network);
        s.Children.Add(Pair(Card(perf,true),Card(top),760));
        var mode=new ToggleSwitch{Header=T("Расширенные сведения","Advanced details"),IsOn=advanced,
            OnContent=T("Вкл.","On"),OffContent=T("Выкл.","Off")};
        mode.Toggled+=(_,_)=>{advanced=mode.IsOn;SaveAppearance();_=UpdateMonitor();};
        s.Children.Add(mode);
        hardware=Label(Missing); disks=Label(Missing);
        var system=Stack(10);system.Children.Add(Label(T("Оборудование","Hardware"),18,true));system.Children.Add(hardware);
        var volumes=Stack(10);volumes.Children.Add(Label(T("Хранилище","Storage"),18,true));volumes.Children.Add(disks);
        s.Children.Add(Pair(Card(system),Card(volumes)));
        s.Children.Add(WindowsStatus());
        if(!smoke){timer.Start();_=UpdateMonitor();}
        return s;
    }
    private void Draw()
    {
        graph.Children.Clear();
        for(int i=0;i<5;i++){
            var rule=new Line{X1=0,X2=graph.ActualWidth,Y1=2+i*22.75,Y2=2+i*22.75,Stroke=TitleText.Foreground,Opacity=.10,StrokeThickness=1};
            graph.Children.Add(rule);
        }
        var now=Environment.TickCount64;
        for(int i=0;i<2;i++){
            Polyline? line=null;long previous=0;
            foreach(var p in samples){
                if(now-p.Time>60000)continue;
                double? v=i==0?p.Cpu:p.Ram;
                if(v is null){line=null;continue;}
                if(line==null || p.Time-previous>5000){
                    line=new Polyline{Stroke=i==0?Accent:new SolidColorBrush(Microsoft.UI.Colors.Gray),StrokeThickness=2,Points=new PointCollection()};
                    graph.Children.Add(line);
                }
                line.Points.Add(new Windows.Foundation.Point(graph.ActualWidth*(1-(now-p.Time)/60000d),93-.91*v.Value));
                previous=p.Time;
            }
        }
    }
    private async Task UpdateMonitor()
    {
        if(polling||closed||page!=0)return;
        polling=true;
        try{
            var (m,g)=await Task.Run(()=>(monitor.Read(),ReadGpu()));
            if(closed||page!=0)return;
            long now=Environment.TickCount64;
            samples.Enqueue((now,m.Cpu,m.Memory));
            while(samples.Count>0 && now-samples.Peek().Time>60000)samples.Dequeue();
            string Percent(double? v)=>v.HasValue?$"{v:F0}%":Missing;
            void SetGauge(ProgressRing ring,double? v){
                ring.Visibility=v.HasValue?Visibility.Visible:Visibility.Collapsed;
                if(v.HasValue)ring.Value=v.Value;
            }
            SetGauge(cpuGauge,m.Cpu); SetGauge(ramGauge,m.Memory);
            usage.Text="CPU   "+Percent(m.Cpu)+"       RAM   "+Percent(m.Memory)+(m.Total>0?$"   ·   {(m.Total-m.Available)/1073741824d:F1} / {m.Total/1073741824d:F1} GiB":"");
            network.Text=T("Сеть","Network")+"   ·   "+(m.Rates is { } rate
                ? $"↓ {rate.Rx/1024:N1} KiB/s    ↑ {rate.Tx/1024:N1} KiB/s    ·    "+T("Интерфейсы","Interfaces")+$" {m.Interfaces}"
                :m.LinkState switch{
                    "Offline"=>T("Нет активных интерфейсов","No active interfaces"),
                    "Sampling"=>T("Ожидаем второй отсчёт","Waiting for second sample"),
                    "Denied"=>T("Недостаточно прав","Access denied"),_=>Missing});
            hardware.Text=$"CPU   {m.Processor??Missing}\n{m.Frequency??Missing} MHz · {T("номинал","nominal")}\nGPU   {m.Graphics??Missing}\n{T("Плата","Board")}   {m.Board??Missing}\nBIOS   {m.Bios??Missing}\n"+T("Занятость GPU (макс. движок)   ","GPU busiest engine   ")+Percent(g.Busy)+"\nVRAM · Σ   "+(g.Dedicated is double used?$"{used/1048576d:N0} MiB":Missing)+"\n"+T("Температуры CPU и GPU — в состоянии Windows","CPU and GPU temperatures in Windows status");
            disks.Text=T("Свободно на дисках","Free disk space")+"\n"+(m.Drives.Count==0?Missing:string.Join("\n",m.Drives.Select(d=>$"{d.Name}   {d.Free/1073741824d:F1} / {d.Size/1073741824d:F1} GiB   ({100d*d.Free/d.Size:F0}%)")));
            uptime.Text=UptimeText();
            if(advanced && (g.Busy==null || g.Dedicated==null))
                hardware.Text+="\n"+T("PDH · нет отсчётов для ","PDH · no readings for ")+
                    string.Join(", ",new[]{g.Busy==null?"GPU Engine":null,g.Dedicated==null?"GPU Adapter Memory":null}.Where(x=>x!=null));
            if(!advanced)hardware.Text=$"CPU   {m.Processor??Missing}\nGPU   {m.Graphics??Missing}\n"+T("Занятость движка GPU   ","GPU busiest engine   ")+Percent(g.Busy);
            var low=m.Drives.Where(d=>d.Free < .1*d.Size).Select(d=>d.Name).ToArray();
            health.Text=low.Length>0?T("Меньше 10% свободного места на ","Less than 10% free on ")+string.Join(", ",low)
                :m.Drives.Count==0?T("Диски · нет данных","Drives · unavailable"):T("На доступных томах свободно не менее 10%","At least 10% free on reported volumes");
            if(low.Length>0 && !lowSpaceNotified){Notify(health.Text,InfoBarSeverity.Warning);lowSpaceNotified=true;}
            if(low.Length==0)lowSpaceNotified=false;
            Draw();
        }catch(Exception e){if(!closed&&page==0){cpuGauge.Visibility=ramGauge.Visibility=Visibility.Collapsed;usage.Text=Missing+" · "+e.GetType().Name;health.Text=hardware.Text=disks.Text=network.Text=Missing;graph.Children.Clear();}}
        finally{polling=false;if(closed)gpu?.Dispose();}
    }
    private string report="";
    private CancellationTokenSource? inspection;
    private FrameworkElement Diagnostics()
    {
        var s=Stack();
        var check=Stack(10);
        check.Children.Add(Label(ViewModel.Heading,18,true));
        check.Children.Add(Label(ViewModel.Description,14,false,true));
        var result=Label(ViewModel.Status);
        AutomationProperties.SetLiveSetting(result,Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        check.Children.Add(result);
        var run=ActionButton(ViewModel.CheckLabel,()=>{},true);run.Command=ViewModel.CheckCommand;
        var stop=ActionButton(ViewModel.CancelLabel,()=>{});stop.Command=ViewModel.CancelCommand;
        result.SetBinding(TextBlock.TextProperty,new Microsoft.UI.Xaml.Data.Binding{Source=ViewModel,Path=new PropertyPath("Status"),Mode=Microsoft.UI.Xaml.Data.BindingMode.OneWay});
        check.Children.Add(Pair(run,stop,460));s.Children.Add(Card(check,true));
        var info=Stack();
        info.Children.Add(Label(T("Диски, драйверы и Windows","Drives, drivers and Windows"),18,true));
        info.Children.Add(Label(T("Состояние физических дисков, ошибки устройств, статус лицензии и последние установленные исправления. Отсутствие записей не гарантирует исправность.","Physical disk health, device errors, license status and recent hotfixes. Missing entries do not imply a healthy system.")));
        var output=Label(report.Length==0?T("Отчёта пока нет. Запустите сбор данных.","No report yet. Run inspection to collect data."):report);output.IsTextSelectionEnabled=true;
        info.Children.Add(ActionButton(T("Собрать отчёт","Run inspection"),async ()=>{
            if(inspection!=null)return;
            inspection=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            output.Text=T("Получаем данные…","Reading…");
            try{
                var details=await Task.Run(()=>Inspection.Query(true,inspection.Token));
                report=SnapshotText()+"\n"+DateTimeOffset.Now.ToString("u")+"\n"+RuntimeInformation.OSDescription+"\n"+ViewModel.Status+"\n"+(details.Length==0?Missing:details);
                Notify(T("Отчёт собран","Report collected"));
            }catch(Exception ex){report=ex is OperationCanceledException?T("Отмена или тайм-аут","Cancelled or timed out"):Missing+" · "+ex.GetType().Name;}
            finally{inspection.Dispose();inspection=null;if(!closed&&page==4)RefreshPage();}
        },true));
         info.Children.Add(ActionButton(ViewModel.CancelLabel,()=>inspection?.Cancel()));
        info.Children.Add(output);
        info.Children.Add(ActionButton(T("Экспорт в TXT","Export TXT"),async ()=>{
            if(report.Length==0){Notify(T("Сначала соберите отчёт","Run inspection first"));return;}
            try{
                var picker=new FileSavePicker{SuggestedFileName="NOVA-report"};
                picker.FileTypeChoices.Add("Text",new List<string>{".txt"});
                WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
                var file=await picker.PickSaveFileAsync();
                if(file!=null){await Windows.Storage.FileIO.WriteTextAsync(file,report);Notify(T("Сохранено","Saved"));}
            }catch{Notify(T("Не удалось сохранить отчёт","Could not save report"));}
        }));
        info.Children.Add(ActionButton(T("Проверить системные файлы (SFC)","Verify system files (SFC)"),async ()=>{
            if(!await Confirm("SFC /verifyonly",T("Требуется UAC. Проверка без исправления. Результат появится в консоли Windows и журнале CBS.","Requires UAC. Verification only. See Windows console and CBS log.")))return;
            try{
                using var process=Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,"sfc.exe")){
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,ArgumentList={"/verifyonly"}});
                if(process==null)throw new IOException();
                await process.WaitForExitAsync();
                report+="\nSFC /verifyonly · "+process.ExitCode+" · %windir%\\Logs\\CBS\\CBS.log";
                Notify(T("SFC завершена. Проверьте CBS.log","SFC ended. Review CBS.log"));
                if(!closed&&page==4)RefreshPage();
            }catch{Notify(T("SFC недоступна или UAC отклонён","SFC unavailable or UAC denied"));}
        }));
        s.Children.Add(Card(info));
        s.Children.Add(ActionButton(T("Проверить обновления в Windows","Open Windows Update"),async ()=>{try{if(!await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:windowsupdate")))Notify(Missing);}catch{Notify(Missing);}}));
        s.Children.Add(ActionButton(T("Восстановление","Recovery"),()=>Go(5)));
        return s;
    }
    private FrameworkElement Recovery()
    {
        var s=Stack();
        s.Children.Add(Label(T("Защита системы","System protection"),18,true));
        s.Children.Add(Label(T("Точка восстановления требует прав администратора и включённой защиты системы. Она не заменяет резервные копии личных файлов.","A restore point requires elevation and System Protection. Back up personal files separately.")));
        s.Children.Add(ActionButton(T("Создать точку восстановления","Create restore point"),async ()=>{
            if(!await Confirm(T("Точка восстановления","Restore point"),T("Разрешить Windows создать точку восстановления?","Allow Windows to create a restore point?")))return;
            try{await Operations.RestorePoint(lifetime.Token);Notify(T("Точка восстановления подтверждена","Restore point confirmed"));}
            catch(Exception e){Notify(T("Операция недоступна","Operation unavailable")+" · "+e.Message);}
        },true));
        void Utility(string caption,string filename){
            s.Children.Add(ActionButton(caption,async ()=>{
                if(!await Confirm(caption,T("Откроется системное окно. Проверьте последствия перед подтверждением изменений.","Windows will open. Review the effects before confirming any changes.")))return;
                try{Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,filename)){UseShellExecute=true,WorkingDirectory=Environment.SystemDirectory});}
                catch{Notify(Missing);}
            }));
        }
        Utility(T("Защита системы Windows","Windows System Protection"),"SystemPropertiesProtection.exe");
        Utility(T("Открыть мастер восстановления","Open System Restore"),"rstrui.exe");
        s.Children.Add(Label(T("Журнал изменений","Change log"),18,true));
        try{var log=Operations.History();s.Children.Add(Label(string.IsNullOrWhiteSpace(log)?T("Журнал пуст. Здесь появятся подтверждённые изменения.","No changes yet. Confirmed changes will appear here."):log));}catch{ s.Children.Add(Label(Missing)); }
        s.Children.Add(ActionButton(T("Перейти к откату настроек","Review and undo settings"),()=>Go(2)));
        return Card(s,true);
    }
    private FrameworkElement Benchmarks()
    {
        var s=Stack();
        foreach(var device in new[]{"CPU","GPU","RAM",T("Накопители","Storage")}){
            var box=Stack(6);box.Children.Add(Label(device,18,true));box.Children.Add(Label("Coming Soon",14,false,true));s.Children.Add(Card(box));
        }
        return s;
    }
}
