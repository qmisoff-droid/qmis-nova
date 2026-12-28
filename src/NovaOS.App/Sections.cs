using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace NovaOS.App;

public sealed partial class MainWindow
{
    private FrameworkElement BuildSection(int index) => index switch
    {
        1 => BuildSetupSection(),
        2 => BuildOptimizationSection(),
        3 => BuildStoreSection(),
        4 => BuildDiagnosticsSection(),
        5 => BuildRecoverySection(),
        6 => BuildBenchmarksSection(),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    private FrameworkElement BuildSetupSection()
    {
        (string Icon, string Title, string Detail)[] steps =
        [
            ("\uE895", T("Обновления и драйверы", "Updates and drivers"), T("Проверка обновлений Windows и доступных обновлений драйверов.", "Check for Windows updates and available driver updates.")),
            ("\uE192", T("Лицензия Windows", "Windows license"), T("Проверка статуса лицензии и активация средствами Windows с действительным ключом или цифровой лицензией.", "Check license status and activate through Windows with a valid key or digital license.")),
            ("\uE719", T("Установка программ", "App installation"), T("Выбор программ для пакетной установки через WinGet.", "Choose apps for batch installation through WinGet.")),
            ("\uE72E", T("Конфиденциальность и оформление", "Privacy and appearance"), T("Просмотр параметров конфиденциальности и персонализации Windows.", "Review Windows privacy and personalization settings.")),
            ("\uE945", T("Питание, автозагрузка и игры", "Power, startup, and gaming"), T("Обзор параметров электропитания, запуска приложений и игрового режима.", "Review power settings, startup apps, and Game Mode.")),
            ("\uE9D5", T("Итог настройки", "Setup summary"), T("Отчёт будет показывать выполненные операции и их результат.", "The report will list completed operations and their outcomes."))
        ];
        var page = Stack(16);
        var count = Label(string.Empty, 13, true, true);
        var progress = new ProgressBar { Maximum = steps.Length };
        AutomationProperties.SetName(progress, T("Просмотр этапов", "Setup preview steps"));
        var detail = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var current = 0;
        Button? back = null;
        Button? next = null;

        void ShowStep(int index)
        {
            current = index;
            var step = steps[current];
            count.Text = T($"Шаг {current + 1} из {steps.Length}", $"Step {current + 1} of {steps.Length}");
            progress.Value = current + 1;
            detail.Content = SectionLead(step.Icon, step.Title, step.Detail);
            back!.IsEnabled = current > 0;
            next!.IsEnabled = current < steps.Length - 1;
        }

        back = ActionButton(T("Назад", "Back"), () => ShowStep(current - 1));
        next = ActionButton(T("Далее", "Next"), () => ShowStep(current + 1));
        var navigation = Stack(8);
        navigation.Orientation = Orientation.Horizontal;
        navigation.Children.Add(back);
        navigation.Children.Add(next);
        var preview = Stack(16);
        preview.Children.Add(count);
        preview.Children.Add(progress);
        preview.Children.Add(detail);
        preview.Children.Add(navigation);
        AutomationProperties.SetLiveSetting(count, AutomationLiveSetting.Polite);
        ShowStep(0);
        page.Children.Add(Notice(T("Предварительный просмотр мастера. Системные действия появятся на следующем этапе.", "Preview the setup steps. System actions are planned for a later stage.")));
        page.Children.Add(Card(preview));
        return page;
    }

    private FrameworkElement BuildOptimizationSection()
    {
        var page = Stack(16);
        string[][] plans =
        [
            [T("Сбалансированный план питания", "Balanced power plan"), T("Просмотр приложений автозагрузки", "Review startup apps")],
            [T("Проверка параметров игрового режима", "Review Game Mode settings"), T("Просмотр фоновых приложений", "Review background apps")],
            [T("Обзор режима экономии заряда", "Review energy-saving options"), T("Настройка отключения экрана при простое", "Adjust screen timeout")]
        ];
        var profiles = SectionPicker(T("Профиль", "Profile"),
            T("Сбалансированный", "Balanced"), T("Игровой", "Gaming"), T("Ноутбук", "Laptop"));
        var plan = Stack(5);
        void ShowPlan()
        {
            plan.Children.Clear();
            if (profiles.SelectedIndex < 0)
            {
                return;
            }

            foreach (var item in plans[profiles.SelectedIndex])
            {
                plan.Children.Add(Label("•  " + item, muted: true));
            }
        }

        profiles.SelectionChanged += (_, _) => ShowPlan();
        ShowPlan();
        var profile = Stack();
        profile.Children.Add(SectionLead("\uE713", T("Предпросмотр профиля", "Profile preview"),
            T("Выберите профиль, чтобы просмотреть предлагаемые параметры.", "Choose a profile to review the proposed settings.")));
        profile.Children.Add(profiles);
        profile.Children.Add(plan);
        page.Children.Add(Notice(T("Чтение параметров, применение и откат появятся на следующих этапах.", "Reading, applying, and rolling back settings are planned for later stages.")));
        page.Children.Add(Card(profile));

        (string Icon, string Title, string Option, string Effect, string Tradeoff)[] tweaks =
        [
            ("\uE9D9", T("Производительность", "Performance"), T("Настройка визуальных эффектов", "Adjust visual effects"), T("Снижение нагрузки от анимаций.", "Reduce the overhead of animations."), T("В интерфейсе станет меньше анимаций.", "The interface will use fewer animations.")),
            ("\uE7FC", T("Игры", "Gaming"), T("Настройка игрового режима Windows", "Configure Windows Game Mode"), T("Windows сможет отдавать приоритет игровому процессу.", "Windows can prioritize gameplay."), T("Эффект зависит от игры и конфигурации ПК.", "The effect varies by game and PC configuration.")),
            ("\uE72E", T("Конфиденциальность", "Privacy"), T("Настройка разрешений приложений", "Adjust app permissions"), T("Ограничение доступа приложений к выбранным данным и устройствам.", "Restrict app access to selected data and devices."), T("Некоторые функции приложений могут потребовать повторного разрешения.", "Some app features may need permission again.")),
            ("\uE790", T("Внешний вид", "Appearance"), T("Выбор темы и акцента Windows", "Choose a Windows theme and accent"), T("Настройка цветов интерфейса.", "Customize interface colors."), T("Темы сторонних приложений могут отличаться.", "Third-party apps may use their own themes.")),
            ("\uE768", T("Автозагрузка", "Startup"), T("Проверка приложений автозагрузки", "Review startup apps"), T("Меньше приложений запускается при входе.", "Fewer apps start at sign-in."), T("Отключённые приложения потребуется запускать вручную.", "Disabled apps need to be opened manually.")),
            ("\uE74D", T("Очистка", "Cleanup"), T("Просмотр временных файлов", "Review temporary files"), T("Освобождение места на диске после очистки.", "Free up disk space after cleanup."), T("Приложения могут заново создать кэш. Удаление файлов необратимо.", "Apps may rebuild their caches. File deletion is permanent.")),
            ("\uE945", T("Энергопотребление", "Power"), T("Настройка режима питания", "Adjust power mode"), T("Баланс быстродействия и расхода энергии.", "Balance performance and power use."), T("Экономия заряда может снизить производительность.", "Energy-saving settings may reduce performance."))
        ];
        foreach (var tweak in tweaks)
        {
            var detail = Stack(5);
            detail.Children.Add(Label(tweak.Option, strong: true));
            detail.Children.Add(Label(T("Текущий статус появится после подключения чтения параметров.", "Current status will be available when settings can be read."), muted: true));
            detail.Children.Add(Label(T("Ожидаемый эффект", "Expected effect"), 13, strong: true));
            detail.Children.Add(Label(tweak.Effect));
            detail.Children.Add(Label(T("Что учесть", "Trade-off"), 13, strong: true));
            detail.Children.Add(Label(tweak.Tradeoff));
            page.Children.Add(SectionExpander(tweak.Icon, tweak.Title, detail));
        }
        return page;
    }

    private FrameworkElement BuildStoreSection()
    {
        (int Category, string Name, string Publisher)[] apps =
        [
            (1, "Firefox", "Mozilla"), (1, "Google Chrome", "Google"),
            (2, "7-Zip", "Igor Pavlov"), (2, "Visual Studio Code", "Microsoft"),
            (3, "Discord", "Discord"), (3, "Steam", "Valve"),
            (4, "OBS Studio", "OBS Project"), (4, "VLC", "VideoLAN"),
            (5, ".NET Desktop Runtime", "Microsoft"), (5, "Visual C++ Redistributable", "Microsoft")
        ];
        string[] categories =
        [
            T("Все категории", "All categories"), T("Браузеры", "Browsers"), T("Инструменты", "Utilities"),
            T("Игры и общение", "Gaming and chat"), T("Мультимедиа", "Media"), T("Среды выполнения", "Runtimes")
        ];
        var page = Stack(16);
        var search = new TextBox { Header = T("Поиск в каталоге", "Search the catalog"), PlaceholderText = T("Название или издатель", "Name or publisher") };
        var category = SectionPicker(T("Категория", "Category"), categories);
        var results = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var summary = Label(string.Empty, 13, strong: true);
        AutomationProperties.SetLiveSetting(summary, AutomationLiveSetting.Polite);
        var selected = new HashSet<string>();
        var selection = new Button { Content = T("Просмотреть выбор", "Review selection") };
        selection.Click += async (_, _) => await ShowDialogAsync(T("Выбранные программы", "Selected apps"),
            string.Join(Environment.NewLine, apps.Where(app => selected.Contains(app.Name)).Select(app => "•  " + app.Name)));
        void UpdateSelection()
        {
            summary.Text = T($"Выбрано приложений: {selected.Count}", $"Apps selected: {selected.Count}");
            selection.IsEnabled = selected.Count > 0;
        }

        void FilterApps()
        {
            var query = search.Text.Trim();
            var cards = new List<FrameworkElement>();
            foreach (var app in apps)
            {
                if ((category.SelectedIndex > 0 && category.SelectedIndex != app.Category) ||
                    (!app.Name.Contains(query, StringComparison.OrdinalIgnoreCase) && !app.Publisher.Contains(query, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var check = new CheckBox { Content = Label(app.Name, strong: true), IsChecked = selected.Contains(app.Name) };
                AutomationProperties.SetName(check, app.Name);
                check.Checked += (_, _) => { selected.Add(app.Name); UpdateSelection(); };
                check.Unchecked += (_, _) => { selected.Remove(app.Name); UpdateSelection(); };
                var appInfo = Stack(4);
                appInfo.Children.Add(check);
                appInfo.Children.Add(Label($"{app.Publisher}  ·  {categories[app.Category]}", 13, muted: true));
                cards.Add(Card(appInfo));
            }
            results.Content = cards.Count > 0 ? Tiles(cards.ToArray()) : Notice(T("По этому запросу ничего не найдено.", "No apps match your search."));
        }

        search.TextChanged += (_, _) => FilterApps();
        category.SelectionChanged += (_, _) => FilterApps();
        page.Children.Add(Notice(T("Установка через WinGet и индикатор прогресса появятся на следующих этапах.", "WinGet installation and progress tracking are planned for later stages.")));
        page.Children.Add(Tiles(search, category));
        var selectionPanel = Stack(8);
        selectionPanel.Children.Add(summary);
        selectionPanel.Children.Add(selection);
        page.Children.Add(Card(selectionPanel));
        page.Children.Add(results);
        UpdateSelection();
        FilterApps();
        return page;
    }

    private FrameworkElement BuildDiagnosticsSection()
    {
        var page = Stack(16);
        page.Children.Add(Notice(T("Запуск проверок, уведомления и экспорт отчёта появятся на следующих этапах.", "Running checks, alerts, and report export are planned for later stages.")));
        (string Icon, string Title, string Detail)[] checks =
        [
            ("\uEDA2", T("Накопители", "Storage health"), T("Состояние дисков и диагностические сведения для поддерживаемых накопителей.", "Drive health and diagnostic data for supported drives.")),
            ("\uE950", T("Драйверы", "Device drivers"), T("Поиск устройств, для которых Windows сообщает об ошибках драйверов.", "Find devices for which Windows reports driver errors.")),
            ("\uE7B8", T("Системные файлы", "System files"), T("Проверка целостности системных файлов штатными средствами Windows.", "Verify system file integrity using built-in Windows tools.")),
            ("\uE9D5", T("Диагностический отчёт", "Diagnostic report"), T("Результаты выполненных проверок и сведения о выявленных проблемах.", "Review check results and details of detected issues."))
        ];
        foreach (var check in checks)
        {
            page.Children.Add(SectionExpander(check.Icon, check.Title, Label(check.Detail, muted: true)));
        }
        return page;
    }

    private FrameworkElement BuildRecoverySection()
    {
        var page = Stack(16);
        page.Children.Add(Notice(T("Создание точек восстановления, история изменений и откат появятся на следующих этапах.", "Restore points, change history, and rollback are planned for later stages.")));
        page.Children.Add(Tiles(
            Card(SectionLead("\uE72E", T("Точки восстановления", "Restore points"), T("Перед системными изменениями NOVA будет создавать точку восстановления.", "NOVA will create a restore point before making system changes."))),
            Card(SectionLead("\uE81C", T("История изменений", "Change history"), T("Журнал будет показывать применённые настройки и доступные способы их отката.", "The history will show applied settings and available ways to roll them back.")))));
        var details = Stack(8);
        details.Children.Add(Label(T("Выберите конкретную настройку в журнале, чтобы вернуть её предыдущее значение, если настройка поддерживает откат.", "Select an individual setting in the history to restore its previous value when rollback is supported."), muted: true));
        page.Children.Add(SectionExpander("\uE7A7", T("Откат отдельной настройки", "Roll back a setting"), details));
        return page;
    }

    private FrameworkElement BuildBenchmarksSection()
    {
        var page = Stack(16);
        page.Children.Add(Notice(T("Coming Soon · Тесты, графики температур и история результатов появятся в будущих версиях.", "Coming Soon · Tests, temperature charts, and result history are planned for future releases.")));
        page.Children.Add(Tiles(
            Card(SectionLead("\uE950", T("Процессор", "CPU"), T("Тесты одноядерной и многоядерной нагрузки.", "Single-core and multi-core workload tests."))),
            Card(SectionLead("\uE7F4", T("Видеокарта", "GPU"), T("Тесты графической нагрузки.", "Graphics workload tests."))),
            Card(SectionLead("\uE964", T("Оперативная память", "Memory"), T("Проверка скорости и стабильности памяти.", "Memory speed and stability tests."))),
            Card(SectionLead("\uEDA2", T("Накопители", "Storage"), T("Проверка скорости чтения и записи.", "Read and write performance tests.")))));
        page.Children.Add(SectionExpander("\uE8B7", T("Внешние инструменты", "External tools"),
            Label(T("В будущих версиях возможна интеграция с установленными CPU-Z, 3DMark и MemTest86, если это позволяют технические и лицензионные условия.", "Future releases may integrate with installed copies of CPU-Z, 3DMark, and MemTest86, subject to technical and licensing requirements."), muted: true)));
        return page;
    }

    private FrameworkElement SectionLead(string icon, string title, string detail)
    {
        var lead = Stack(9);
        var glyph = Glyph(icon, 22);
        glyph.Foreground = Accent;
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        lead.Children.Add(glyph);
        lead.Children.Add(Label(title, 19, strong: true));
        lead.Children.Add(Label(detail, muted: true));
        return lead;
    }

    private Expander SectionExpander(string icon, string title, UIElement detail)
    {
        var header = new Grid { ColumnSpacing = 10 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var glyph = Glyph(icon, 17);
        glyph.Foreground = Accent;
        header.Children.Add(glyph);
        var caption = Label(title, 14, strong: true);
        caption.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(caption, 1);
        header.Children.Add(caption);
        return new Expander
        {
            Header = header,
            Content = detail,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(14)
        };
    }

    private ComboBox SectionPicker(string title, params string[] choices)
    {
        var picker = new ComboBox { Header = title, HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var choice in choices)
        {
            picker.Items.Add(choice);
        }
        picker.SelectedIndex = 0;
        return picker;
    }
}
