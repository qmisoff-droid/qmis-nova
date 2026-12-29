using NovaOS.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using NovaOS.Infrastructure;
using System.Text.Json;

namespace NovaOS.App;

public sealed partial class MainWindow
{
    private sealed class Plan
    {
        public Plan() { }
        public int Step { get; set; } = -1;
        public bool[] Selected { get; set; } = [true,true,true,true,true];
        public int Profile { get; set; }
        public bool[] Reviewed { get; set; } = new bool[5];
        public List<string> Packages { get; set; } = [];
        public List<string> Results { get; set; } = [];
    }

    private Plan? _flowPlan;
    private CancellationTokenSource? _flowJob;
    private string _flowStatus = "", _flowInstalled = "", _flowQuery = "";
    private int _flowCategory;
    private bool _flowClosed;
    private string PlanPath => Path.Combine(DataFolder, "wizard.json");
    private Plan CurrentPlan
    {
        get
        {
            if (_flowPlan != null) return _flowPlan;
            try
            {
                if (File.Exists(PlanPath))
                {
                    if (new FileInfo(PlanPath).Length > 262144) throw new InvalidDataException();
                    var state = JsonSerializer.Deserialize<Plan>(File.ReadAllText(PlanPath));
                    if (state is not { Selected.Length: 5, Step: >= -1 and <= 5, Profile: >= 0 and <= 2,
                        Reviewed.Length: 5, Packages: not null, Results: not null })
                        throw new InvalidDataException();
                    if(state.Step is >=0 and <5 && !state.Selected[state.Step])state.Step=-1;
                    state.Packages = state.Packages.Where(id=>Operations.Ids.Contains(id)).Distinct().ToList();
                    return _flowPlan = state;
                }
            }
            catch (Exception) { Notify(T("Не удалось прочитать план.", "Could not load the plan.")); }
            return _flowPlan = new();
        }
    }

    private void SavePlan()
    {
        try
        {
            var temp = PlanPath + "." + Guid.NewGuid().ToString("N");
            File.WriteAllText(temp, JsonSerializer.Serialize(CurrentPlan));
            File.Move(temp, PlanPath, true);
        }
        catch (Exception) { Notify(T("План сохранён только в памяти.", "Plan saved in memory only.")); }
    }

    private void CancelWorkflows()
    {
        _flowClosed = true;
        _flowJob?.Cancel();
    }

    private void FlowResult(string message)
    {
        _flowStatus = message;
        var entries = CurrentPlan.Results;
        entries.Add($"{DateTime.Now:g}   {message}");
        CurrentPlan.Results = entries.TakeLast(50).ToList();
        SavePlan();
    }

    private async Task RunFlow(string name, Func<CancellationToken,Task> run, string? warning = null)
    {
        if (_flowJob != null || _flowClosed) return;
        using var job = new CancellationTokenSource();
        _flowJob = job;
        var severity=InfoBarSeverity.Informational;
        try
        {
            if (warning != null && !await Confirm(name, warning)) return;
            job.Token.ThrowIfCancellationRequested();
            _flowStatus = name + "…";
            RefreshPage();
            await run(job.Token);
        }
        catch (OperationCanceledException)
        {
            FlowResult(name + T(" · Остановлено. Проверьте уже начатые операции.",
                " · Stopped. Check operations that had already started."));
        }
        catch (Exception ex)
        {
            severity=InfoBarSeverity.Error;
            var reason = ex switch
            {
                UnauthorizedAccessException => T("Недостаточно прав.", "Access denied."),
                FileNotFoundException => T("Установите Microsoft App Installer.", "Install Microsoft App Installer."),
                System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } => T("Запрос UAC отклонён.", "UAC declined."),
                InvalidOperationException e when e.Message.StartsWith("Restore point", StringComparison.Ordinal) =>
                    T("Точка восстановления не подтверждена. Проверьте защиту системы и лимит частоты.", e.Message),
                InvalidOperationException e when e.Message.StartsWith("WinGet 0x", StringComparison.Ordinal) =>
                    e.Message + T(" — проверьте сеть, наличие программы и условия пакета.", " — check network, install status and package terms."),
                InvalidOperationException { Message: "Official WinGet source unavailable." } =>
                    T("Официальный источник WinGet недоступен.", "Official WinGet source unavailable."),
                InvalidOperationException { Message: "No recorded change." } =>
                    T("Нет сохранённого изменения.", "No recorded change."),
                InvalidOperationException { Message: "Undo the interrupted change first." } =>
                    T("Сначала отмените прерванное изменение.", "Undo the interrupted change first."),
                InvalidOperationException => T("Состояние изменилось. Проверьте текущее значение.", "State changed. Check the current value."),
                _ => T("Проверьте журнал и доступность службы Windows.", "Check change history and Windows service availability.") + $" (0x{ex.HResult:X8})"
            };
            FlowResult(_flowStatus + T(" · Ошибка. ", " · Error. ") + reason);
        }
        finally
        {
            _flowJob = null;
            if (!_flowClosed)
            {
                RefreshPage();
                if (_flowStatus.Length > 0) Notify(_flowStatus,severity);
            }
        }
    }

    private StackPanel FlowPanel()
    {
        var panel = Stack();
        if (_flowStatus.Length > 0)
        {
            var live = Label(_flowStatus);
            AutomationProperties.SetLiveSetting(live, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            panel.Children.Add(live);
        }
        if (_flowJob != null)
        {
            panel.Children.Add(new ProgressBar { IsIndeterminate = true });
            var stop=ActionButton(T("Остановить","Stop"),()=>{
                _flowJob?.Cancel();
                if(!_flowClosed)RefreshPage();
            });
            if(_flowJob.IsCancellationRequested){
                stop.IsEnabled=false;
                stop.Content=T("Ожидание остановки…","Waiting for stop…");
            }
            panel.Children.Add(stop);
        }
        return panel;
    }

    private Button WindowsPage(string name, string uri) => ActionButton(name, async () =>
    {
        try
        {
            if (await Windows.System.Launcher.LaunchUriAsync(new Uri(uri))) return;
        }
        catch (Exception) { }
        Notify(T("Раздел Windows недоступен.", "Windows settings page unavailable."));
    });

    private string QueueSummary() => CurrentPlan.Packages.Count == 0
        ? T("Очередь пуста", "Queue empty") : string.Join(", ", CurrentPlan.Packages);

    private FrameworkElement Wizard()
    {
        var state = CurrentPlan;
        var step = state.Step;
        var panel = FlowPanel();
        string[] titles = [T("Обновления и драйверы","Updates and drivers"), T("Лицензия","License"),
            T("Программы","Software"), T("Конфиденциальность и оформление","Privacy and appearance"),
            T("Питание, автозагрузка и игры","Power, startup and games"), T("Итоговый отчёт","Summary")];
        var content = Stack();
        panel.Children.Add(Card(content,true));
        if(step==-1){
            content.Children.Add(Label(T("План настройки","Setup plan"),22,true));
            content.Children.Add(Label(T("Выберите шаги. NOVA сохраняет выбор автоматически. Каждое изменение требует отдельного подтверждения.",
                "Choose steps. NOVA saves your selection automatically. Each change needs separate confirmation.")));
            var preview=Label("");
            var start=ActionButton(T("Начать по плану","Start plan"),()=>NavigateStep(WizardRoute.Move(state.Selected,-1,1)),true);
            void UpdatePreview(){
                var rows=Enumerable.Range(0,5).Where(i=>state.Selected[i]).Select(i=>titles[i]).ToList();
                start.IsEnabled=rows.Count>0;
                if(state.Selected[2])rows.Add(QueueSummary());
                if(state.Selected[3] || state.Selected[4])rows.Add(ProfilePreview());
                preview.Text=rows.Count==0?T("Выберите хотя бы один шаг","Choose at least one step"):string.Join("\n",rows);
            }
            foreach(int i in Enumerable.Range(0,5)){
                var choice=new CheckBox{Content=titles[i],IsChecked=state.Selected[i]};
                choice.Click+=(_,_)=>{
                    state.Selected[i]=choice.IsChecked==true;
                    if(!state.Selected[i])state.Reviewed[i]=false;
                    SavePlan();
                    UpdatePreview();
                };
                content.Children.Add(choice);
            }
            UpdatePreview();
            content.Children.Add(start);
            content.Children.Add(Label(T("Предпросмотр","Preview"),17,true));
            content.Children.Add(preview);
            return panel;
        }
        int total=state.Selected.Count(x=>x)+1;
        int position=state.Selected.Take(step).Count(x=>x)+1;
        content.Children.Add(Label($"{position} / {total}    {titles[step]}", 20, true));
        var progress = new ProgressBar { Maximum = total, Value = position };
        AutomationProperties.SetName(progress, titles[step]);
        content.Children.Add(progress);
        content.Children.Add(Label(T("Переход между шагами ничего не применяет. Действия в параметрах Windows выполняются вручную и не отслеживаются.",
            "Moving between steps changes nothing. Actions in Windows Settings are manual and not tracked."), 14, false, true));
        void OpenGroup(SettingGroup group){_settingGroup=group;Go(2);}
        switch (step)
        {
            case 0:
                content.Children.Add(WindowsPage(T("Центр обновления Windows","Windows Update"), "ms-settings:windowsupdate"));
                content.Children.Add(WindowsPage(T("Необязательные обновления драйверов","Optional driver updates"), "ms-settings:windowsupdate-optionalupdates"));
                content.Children.Add(ActionButton(T("Диагностика","Diagnostics"), () => Go(4)));
                break;
            case 1:
                content.Children.Add(Label(T("Проверьте цифровую лицензию или введите действительный ключ только в окне Windows.",
                    "Check your digital license or enter a valid product key only in Windows Settings.")));
                content.Children.Add(WindowsPage(T("Активация Windows","Windows activation"), "ms-settings:activation"));
                break;
            case 2:
                content.Children.Add(Label(QueueSummary()));
                if(_packageStages.Count>0)content.Children.Add(Label(PackageReport()));
                if(state.Packages.Count>0 && _flowJob==null)
                    content.Children.Add(ActionButton(T("Установить очередь","Install queue"),async ()=>await InstallQueue(),true));
                content.Children.Add(ActionButton(T("Выбрать программы","Choose apps"), () => Go(3), state.Packages.Count==0));
                break;
            case 3:
                content.Children.Add(WindowsPage(T("Конфиденциальность","Privacy"), "ms-settings:privacy"));
                content.Children.Add(WindowsPage(T("Персонализация","Personalization"), "ms-settings:personalization"));
                content.Children.Add(ActionButton(T("Видимость имени ПК","Computer name visibility"),()=>OpenGroup(SettingGroup.Privacy)));
                content.Children.Add(ActionButton(T("Оформление проводника","Explorer appearance"),()=>OpenGroup(SettingGroup.Appearance)));
                break;
            case 4:
                content.Children.Add(WindowsPage(T("Электропитание","Power"), "ms-settings:powersleep"));
                content.Children.Add(WindowsPage(T("Автозагрузка","Startup"), "ms-settings:startupapps"));
                content.Children.Add(ActionButton(T("Выбрать схему питания","Choose a power plan"),()=>OpenGroup(SettingGroup.Power)));
                content.Children.Add(ActionButton(T("Автозагрузка NOVA","NOVA startup"),()=>OpenGroup(SettingGroup.Startup)));
                content.Children.Add(ActionButton(T("Игровой режим","Game Mode"),()=>OpenGroup(SettingGroup.Gaming)));
                break;
            default:
                for (int i = 0; i < 5; i++)
                    content.Children.Add(Label(titles[i] + (!state.Selected[i] ? T(" · исключено"," · excluded") : state.Reviewed[i] ? T(" · просмотрено", " · reviewed") : T(" · пропущено", " · skipped"))));
                if(state.Selected[2])content.Children.Add(Label(QueueSummary()));
                if(state.Selected[3] || state.Selected[4])content.Children.Add(Label(ProfilePreview()));
                content.Children.Add(Label(T("Последние операции NOVA","Recent NOVA operations"), 16, true));
                var report = Label(state.Results.Count > 0 ? string.Join("\n",state.Results) : T("Записей нет","No entries"));
                report.IsTextSelectionEnabled = true;
                content.Children.Add(report);
                break;
        }
        if(step is 0 or 1){
            content.Children.Add(ActionButton(T("Проверить локально и записать результат","Run local check and record result"),async ()=>{
                if(smoke || checkingWindows)return;
                await RunFlow(titles[step], async token=>{
                    var result=await Task.Run(()=>WindowsSnapshot.Read(token));
                    token.ThrowIfCancellationRequested();
                    snapshot=result;
                    snapshotTime=DateTime.Now;
                    string Count(int? n)=>n?.ToString()??Missing;
                    FlowResult(titles[step]+" · "+(step==0
                        ? T("Кэш обновлений","Cached updates")+" "+Count(result.Updates)+" · "+T("драйверы","drivers")+" "+Count(result.Drivers)+" · "+T("ошибки устройств","device errors")+" "+Count(result.Devices)
                        : result.Licensed switch{true=>T("Активирована","Activated"),false=>T("Активация не подтверждена","Activation not confirmed"),_=>Missing}));
                });
            },true));
            content.Children.Add(Label(SnapshotText()));
        }
        if (step < 5)
        {
            var reviewed = new CheckBox { Content = T("Шаг просмотрен", "Step reviewed"), IsChecked = state.Reviewed[step] };
            reviewed.Click += (_, _) => { state.Reviewed[step] = reviewed.IsChecked == true; SavePlan(); };
            content.Children.Add(reviewed);
        }
        void NavigateStep(int target) { state.Step = target; SavePlan(); Scroller.ChangeView(null,0,null,true); RefreshPage(); }
        var buttons = new Grid { ColumnSpacing = 8 };
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var back = ActionButton(T("Назад", "Back"), () => NavigateStep(WizardRoute.Move(state.Selected,step,-1)));
        back.IsEnabled = _flowJob==null;
        var next = ActionButton(step == 5 ? T("К плану", "Plan") : T("Далее","Next"), () => NavigateStep(step==5?-1:WizardRoute.Move(state.Selected,step,1)), true);
        next.IsEnabled=_flowJob==null;
        Grid.SetColumn(next,1);
        buttons.Children.Add(back);
        buttons.Children.Add(next);
        panel.Children.Add(buttons);
        if(step<5 && _flowJob==null)panel.Children.Add(ActionButton(T("Изменить план","Edit plan"),()=>NavigateStep(-1)));
        return panel;
    }

    private string KeyTitle(string key) => key switch
    {
        "ShowExtensions" => T("Расширения файлов", "File extensions"),
        "ShowHidden" => T("Скрытые файлы", "Hidden files"),
        "Transparency" => T("Эффекты прозрачности", "Transparency effects"),
        "NovaStartup" => T("Автозагрузка NOVA","Launch NOVA at sign-in"),
        "HideComputer" => T("Скрывать имя ПК в обзоре","Hide computer name on Dashboard"),
        "DragContents" => T("Содержимое окна при перемещении","Show window contents while dragging"),
        "TooltipMotion" => T("Анимация подсказок","Tooltip animation"),
        "MenuMotion" => T("Анимация меню","Menu animation"),
        "ComboMotion" => T("Раскрытие списков","Combo box animation"),
        "TaskbarAnimations" => T("Оформление · анимации панели задач","Appearance · taskbar animations"),
        "GameMode" => T("Игровой режим", "Game Mode"),
        _ => key
    };
    private string KeyInfo(string key) => key switch
    {
        "NovaStartup" => T("Запись Run для установленной в стандартную папку NOVA. Окно откроется при входе и потребует ресурсов. Windows может блокировать запуск.", "Run entry for NOVA installed in its default folder. Opens a window at sign-in and consumes resources. Windows can block startup."),
        "HideComputer" => T("При следующем открытии обзора заменяет имя ПК общей подписью. Отчёты и модели оборудования остаются видимыми.", "Replaces the PC name next time Dashboard opens. Reports and hardware models remain visible."),
        "DragContents" => T("При отключении Windows может выводить только контур окна. Меньше перерисовок, содержимое при перемещении не видно.", "Off allows outline-only dragging. Fewer redraws, but contents may disappear while dragging."),
        "TooltipMotion" => T("При отключении стандартные подсказки появляются без перехода. Собственные эффекты программ могут сохраниться.", "Off removes transitions from standard tooltips. Custom app animations may remain."),
        "ShowExtensions" => T("Показывает типы файлов. При переименовании можно случайно изменить расширение.",
            "Shows file types. Renaming a file may accidentally change its extension."),
        "ShowHidden" => T("Показывает скрытые объекты. Будьте осторожны при удалении.",
            "Shows hidden items. Take care when deleting files."),
        "Transparency" => T("Добавляет полупрозрачные поверхности. Может снизить контрастность.",
            "Adds translucent surfaces. Contrast may decrease."),
        "MenuMotion" => T("Плавное открытие стандартных меню. Без анимации они появляются сразу, но переход может казаться резким.",
            "Animate standard menus. Disabling the effect makes them appear immediately but more abruptly."),
        "ComboMotion" => T("Плавное раскрытие стандартных списков. Отключение убирает визуальную подсказку. Не все приложения учитывают этот параметр.",
            "Slide open standard lists. Disabling removes a visual cue. Some apps ignore this preference."),
        "TaskbarAnimations" => T("Включает анимации панели задач. Эффект зависит от версии Windows и настроек специальных возможностей.",
            "Enables taskbar animations. Effects depend on Windows version and accessibility settings."),
        _ => T("Windows отдаёт приоритет игре. Фоновые задачи могут замедлиться.",
            "Windows prioritizes games. Background tasks may slow down.")
    };
    private string ToggleText(bool? value) => value switch
    {
        true => T("Вкл.", "On"), false => T("Выкл.", "Off"), _ => T("Нет данных", "Unknown")
    };
    private string[] Profiles() => [T("Сбалансированный","Balanced"), T("Игровой","Gaming"), T("Ноутбук","Laptop")];
    private static bool ManualOnly(string key)=>!SettingGroups.InProfile(key);
    private bool TargetValue(string key) => key switch
    {
        "ShowExtensions" => true, "Transparency" => CurrentPlan.Profile == 0,
        "GameMode" => CurrentPlan.Profile == 1, "DragContents" or "TooltipMotion" or "TaskbarAnimations" or "MenuMotion" or "ComboMotion" => CurrentPlan.Profile == 0, _ => false
    };
    private SettingGroup _settingGroup;
    private string GroupTitle(SettingGroup group)=>group switch{
        SettingGroup.Performance=>T("Производительность","Performance"),
        SettingGroup.Gaming=>T("Игры","Gaming"),
        SettingGroup.Privacy=>T("Конфиденциальность","Privacy"),
        SettingGroup.Appearance=>T("Внешний вид","Appearance"),
        SettingGroup.Startup=>T("Автозагрузка","Startup"),
        SettingGroup.Cleanup=>T("Очистка","Cleanup"),
        SettingGroup.Power=>T("Питание","Power"),
        _=>T("Все категории","All categories")};

    private string ProfilePreview()
    {
        var lines=new List<string>();
        foreach(var key in Operations.Keys.Where(SettingGroups.InProfile)){
            bool? actual;
            try{actual=Operations.Read(key);}
            catch{lines.Add(KeyTitle(key)+" · "+Missing);continue;}
            var target=TargetValue(key);
            if(actual!=target)lines.Add(KeyTitle(key)+"   "+ToggleText(actual)+" → "+ToggleText(target));
        }
        return Profiles()[CurrentPlan.Profile]+" · "+T("Сравнение со всеми настройками профиля","Full profile comparison")+"\n"+
            (lines.Count==0?T("Все значения совпадают","All settings match"):string.Join("\n",lines));
    }

    private FrameworkElement Energy()
    {
        var box=Stack(10);
        box.Children.Add(Label(T("Питание","Power"),19,true));
        string[] names=[T("Сбалансированная","Balanced"),T("Экономия энергии","Power saver"),T("Высокая производительность","High performance")];
        int current;
        int[] available;
        try{
            current=Operations.ActivePlan();
            available=Operations.AvailablePlans();
            if(available.Length<2 || !available.Contains(current))throw new NotSupportedException();
        }
        catch{
            box.Children.Add(Label(T("Нет доступной пары стандартных схем. Проверьте параметры Windows.","Two standard plans are required. Check Windows power settings.")));
            box.Children.Add(WindowsPage(T("Параметры питания","Power settings"),"ms-settings:powersleep"));
            return Card(box);
        }
        var detail=T("Активная схема Windows. Экономия может снизить скорость, высокая производительность увеличивает нагрев и расход батареи. Нужна доступная схема и разрешение политики. UAC для точки восстановления. Для отката верните прежнюю схему.",
            "Active Windows plan. Power saver can reduce performance. High performance can increase heat and battery use. Requires an available plan and policy permission. UAC for the restore point. Undo returns to the previous plan.");
        box.Children.Add(Label(detail,14,false,true));
        var plan=new ComboBox{Header=T("Сейчас · ","Current · ")+names[current],ItemsSource=available.Select(i=>names[i]).ToArray(),SelectedIndex=Array.IndexOf(available,current)};
        box.Children.Add(plan);
        async Task ChangePlan(int target,bool undo){
            var name=names[current]+" → "+names[target];
            await RunFlow(name,async token=>{
                if(Operations.ActivePlan()!=current)throw new InvalidOperationException();
                if(undo)await Operations.Undo("PowerPlan",token);
                else await Operations.SelectPlan(target,current,token);
                FlowResult(name+" · "+names[Operations.ActivePlan()]);
            },detail);
        }
        var apply=ActionButton(T("Сменить схему","Switch plan"),async ()=>await ChangePlan(available[plan.SelectedIndex],false),true);
        apply.IsEnabled=false;
        plan.SelectionChanged+=(_,_)=>apply.IsEnabled=_flowJob==null && plan.SelectedIndex>=0 && available[plan.SelectedIndex]!=current;
        box.Children.Add(apply);
        try{
            if(Operations.UndoTarget("PowerPlan") is int old && available.Contains(old))
                box.Children.Add(ActionButton(T("Вернуть · ","Restore · ")+names[old],async ()=>await ChangePlan(old,true)));
        }catch(InvalidOperationException){}catch{box.Children.Add(Label(T("Журнал недоступен","History unavailable")));}
        return Card(box);
    }
    private FrameworkElement Optimization()
    {
        var panel = FlowPanel();
        var summary = Stack();
        var profiles = new ComboBox { Header = T("Профиль","Profile"), ItemsSource = Profiles(), SelectedIndex = CurrentPlan.Profile };
        profiles.SelectionChanged += (_,_) =>
        {
            if (profiles.SelectedIndex < 0 || profiles.SelectedIndex == CurrentPlan.Profile) return;
            CurrentPlan.Profile = profiles.SelectedIndex;
            SavePlan();
            RefreshPage();
        };
        summary.Children.Add(Pair(profiles,Label(ProfilePreview()),640));
        summary.Children.Add(Label(T("Подтверждайте каждое изменение отдельно. Может потребоваться повторный вход в Windows.",
            "Confirm changes individually. You may need to sign in again."),14,false,true));
        panel.Children.Add(Card(summary,true));
        var groups=Enum.GetValues<SettingGroup>();
        var filter=new ComboBox{Header=T("Категория","Category"),ItemsSource=groups.Select(GroupTitle).ToArray(),
            SelectedIndex=(int)_settingGroup,HorizontalAlignment=HorizontalAlignment.Stretch};
        filter.SelectionChanged+=(_,_)=>{
            if(filter.SelectedIndex<0 || groups[filter.SelectedIndex]==_settingGroup)return;
            _settingGroup=groups[filter.SelectedIndex];
            RefreshPage();
        };
        panel.Children.Add(filter);
        bool VisibleGroup(SettingGroup group)=>_settingGroup==SettingGroup.All || _settingGroup==group;
        if(VisibleGroup(SettingGroup.Power))panel.Children.Add(Energy());
        SettingGroup last=SettingGroup.All;
        foreach (var key in Operations.Keys.OrderBy(SettingGroups.For))
        {
            var group=SettingGroups.For(key);
            if(!VisibleGroup(group))continue;
            if(group!=last && _settingGroup==SettingGroup.All)panel.Children.Add(Label(GroupTitle(group),19,true));
            last=group;
            bool? actual;
            bool failed=false;
            try { actual = Operations.Read(key); } catch { actual = null; failed=true; }
            var item = Stack(9);
            item.Children.Add(Label(KeyTitle(key) + "   ·   " + ToggleText(actual),17,true));
            item.Children.Add(Label(KeyInfo(key)));
            item.Children.Add(Label(T("Текущий пользователь · UAC для точки восстановления · индивидуальный откат по журналу","Current user · UAC for restore point · individual undo from history"),12,false,true));
            if(failed || actual==null && (ManualOnly(key) || key is "TooltipMotion" or "DragContents" or "MenuMotion" or "ComboMotion")){
                item.Children.Add(Label(T("Чтение недоступно. Изменения заблокированы.","Cannot read state. Changes blocked.")));
                panel.Children.Add(Card(item));
                continue;
            }
            var target = ManualOnly(key) ? actual!=true : TargetValue(key);
            string? previous=null;
            try{previous=Operations.PreviousFlag(key) is bool b?ToggleText(b):T("Значение по умолчанию","Default value");}
            catch(InvalidOperationException){}catch{item.Children.Add(Label(T("Журнал недоступен","History unavailable")));}
            async Task Change(bool undo, bool value)
            {
                var name = KeyTitle(key) + " · "+ToggleText(actual)+" → " + (undo ? previous : ToggleText(value));
                await RunFlow(name, async token =>
                {
                    if (!undo && Operations.Read(key) != actual) throw new InvalidOperationException(T("Состояние изменилось.", "State changed."));
                    if (undo) await Operations.Undo(key,token);
                    else await Operations.Apply(key,value,token);
                    FlowResult(name + " · " + ToggleText(Operations.Read(key)));
                }, KeyInfo(key) + "\n" + T("Настройка текущего пользователя. Для точки восстановления может потребоваться UAC. Откат возвращает сохранённое значение.",
                    "Current user only. Creating a restore point may require UAC. Undo restores the saved value."));
            }
            var apply = ActionButton((ManualOnly(key)?T("Изменить","Change"):T("По профилю","Profile target")) + " · " + ToggleText(target), async () => await Change(false,target), true);
            apply.IsEnabled = _flowJob == null && actual != target;
            item.Children.Add(apply);
            if (actual == target || actual == null)
                item.Children.Add(ActionButton(T("Вручную","Manual") + " · " + ToggleText(!target), async () => await Change(false,!target)));
            if(previous!=null)item.Children.Add(ActionButton(T("Вернуть · ","Restore · ")+previous, async () => await Change(true,false)));
            panel.Children.Add(Card(item));
        }
        if(VisibleGroup(SettingGroup.Startup))panel.Children.Add(WindowsPage(T("Автозагрузка","Startup"),"ms-settings:startupapps"));
        if(VisibleGroup(SettingGroup.Privacy))panel.Children.Add(WindowsPage(T("Конфиденциальность","Privacy"),"ms-settings:privacy"));
        if(VisibleGroup(SettingGroup.Power))panel.Children.Add(WindowsPage(T("Электропитание","Power"),"ms-settings:powersleep"));
        if(VisibleGroup(SettingGroup.Cleanup)){
            var cleanup=Stack(8);
            cleanup.Children.Add(Label(GroupTitle(SettingGroup.Cleanup),18,true));
            cleanup.Children.Add(Label(T("Проверьте выбранные файлы в Windows. NOVA не удаляет их и не сможет отменить удаление.",
                "Review files in Windows. NOVA does not delete them and cannot undo deletion.")));
            cleanup.Children.Add(WindowsPage(T("Управление хранилищем Windows","Windows storage settings"),"ms-settings:storagesense"));
            panel.Children.Add(Card(cleanup));
        }
        panel.Children.Add(ActionButton(T("К мастеру","Back to setup"), () => Go(1)));
        return panel;
    }

    private readonly Dictionary<string,PackageStage> _packageStages=[];
    private string PackageReport()=>string.Join("\n",_packageStages.Select(pair=>pair.Key+" · "+(pair.Value switch{
        PackageStage.Succeeded=>T("WinGet завершён успешно","WinGet succeeded"),
        PackageStage.Running=>T("Выполняется","Running"),
        PackageStage.Failed=>T("Ошибка последней попытки","Failed at last attempt"),
        PackageStage.Cancelled=>T("Отменено","Cancelled"),
        _=>T("Не запускалось","Not started")})));

    private async Task InstallQueue()
    {
        var queue=CurrentPlan.Packages;
        var batch=queue.ToArray();
        if(batch.Length==0 || smoke)return;
        await RunFlow(T("Установка приложений","Install apps"),async token=>{
            _packageStages.Clear();
            _flowInstalled="";
            await PackageQueue.Run(batch, Operations.Install, (id,stage)=>{
                _packageStages[id]=stage;
                if(stage==PackageStage.Running){
                    _flowStatus=$"{Array.IndexOf(batch,id)+1} / {batch.Length}    {id}…";
                    if(!_flowClosed)RefreshPage();
                }
                if(stage==PackageStage.Succeeded){
                    queue.Remove(id);
                    FlowResult(id+T(" · WinGet завершён успешно"," · WinGet succeeded"));
                }
            },token);
            _flowStatus=T("Очередь выполнена","Queue completed");
            }, string.Join("\n",batch) + "\n\n" + T(
                "Установщики могут потребовать согласие и изменить систему. Отмена останавливает очередь после текущей установки. Удаление через параметры Windows. Если создать точку восстановления не удастся, установка не начнётся.",
                "Installers may require consent and change the system. Cancellation stops the queue after the current installation. Uninstall in Windows Settings. If a restore point cannot be created, installation is blocked."));
    }

    private FrameworkElement Store()
    {
        var panel = FlowPanel();
        var queue = CurrentPlan.Packages;
        var basket = Stack(10);
        var caption = Label("",16,true);
        basket.Children.Add(caption);
        basket.Children.Add(Label(T("WinGet • источник winget. Для точки восстановления нужен UAC. Windows может ограничивать частоту создания точек.",
            "WinGet • winget source. A restore point requires UAC. Windows may rate-limit restore points."),14,false,true));
        var install = ActionButton(T("Установить очередь","Install queue"), async () => await InstallQueue(),true);
        if(_packageStages.Count>0)basket.Children.Add(Label(PackageReport()));
        basket.Children.Add(install);
        basket.Children.Add(ActionButton(T("Показать установленные программы","List installed apps"), async () =>
            await RunFlow("WinGet", async token =>
            {
                _flowInstalled = "";
                _flowInstalled = await Operations.ListApps(token);
                _flowStatus = T("Список обновлён","List refreshed");
            })));
        if (_flowInstalled.Length > 0)
        {
            var output = Label(_flowInstalled,13);
            output.IsTextSelectionEnabled = true;
            basket.Children.Add(new ScrollViewer { Content = output, MaxHeight = 220 });
        }
        panel.Children.Add(Card(basket,true));
        void UpdateQueue()
        {
            caption.Text = T("Очередь", "Queue") + $"   {queue.Count}\n" + QueueSummary();
            install.IsEnabled = queue.Count > 0 && _flowJob == null;
        }
        UpdateQueue();
        string[] groups = [T("Все","All"),T("Браузеры","Browsers"),T("Игры и общение","Gaming and chat"),
            T("Медиа","Media"), T("Инструменты","Tools")];
        int Group(string id) => id switch
        {
            "Mozilla.Firefox" or "Google.Chrome" => 1,
            "Discord.Discord" or "Valve.Steam" => 2,
            "OBSProject.OBSStudio" or "VideoLAN.VLC" => 3,
            _ => 4
        };
        var search = new TextBox { Header = T("Поиск по WinGet ID","Search WinGet IDs"), Text = _flowQuery };
        var category = new ComboBox { Header = T("Категория","Category"), ItemsSource = groups, SelectedIndex = _flowCategory };
        var products = Stack(10);
        void Filter()
        {
            products.Children.Clear();
            foreach (var id in Operations.Ids)
            {
                if ((_flowCategory != 0 && Group(id) != _flowCategory) ||
                    !id.Contains(_flowQuery.Trim(),StringComparison.OrdinalIgnoreCase)) continue;
                var entry = new CheckBox { Content = id, IsChecked = queue.Contains(id), IsEnabled = _flowJob == null };
                entry.Click += (_,_) =>
                {
                    if (_flowJob != null) return;
                    queue.Remove(id);
                    if (entry.IsChecked == true) queue.Add(id);
                    SavePlan();
                    UpdateQueue();
                };
                products.Children.Add(entry);
            }
            if (products.Children.Count == 0){
                products.Children.Add(Label(T("Ничего не найдено. Измените запрос или категорию.","No results. Try another name or category.")));
                products.Children.Add(ActionButton(T("Сбросить фильтры","Reset filters"),()=>{search.Text="";category.SelectedIndex=0;}));
            }
        }
        search.TextChanged += (_,_) => { _flowQuery = search.Text; Filter(); };
        category.SelectionChanged += (_,_) =>
        {
            if (category.SelectedIndex < 0) return;
            _flowCategory = category.SelectedIndex;
            Filter();
        };
        Filter();
        panel.Children.Add(Pair(search,category,540));
        panel.Children.Add(Card(products));
        panel.Children.Add(ActionButton(T("К мастеру","Back to setup"), () => Go(1)));
        return panel;
    }
}
