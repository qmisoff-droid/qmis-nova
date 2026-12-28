# NOVA OS Toolkit

**0.1.0-rc.1 — кандидат в технический предварительный выпуск, не полноценный Toolkit.** Это минимальное окно WinUI 3 для Windows x64, проверенное на Windows Server 2025 в CI. Оно поддерживает RU/EN и проверяет чтение собственных библиотек NOVA. Настройка Windows, Dashboard, мониторинг, установка ПО, диагностика ОС, восстановление и бенчмарки не реализованы в этом кандидате. Проверка файлов не определяет состояние Windows и не гарантирует подлинность DLL.

## Получение и запуск

**[Скачать пакет NOVA 0.1.0-rc.1 x64](https://github.com/qmisoff-droid/qmis-nova/actions/runs/52400721079/artifacts/18092828986)** (98 МБ, вход в GitHub; доступен до 12 января 2027 г., 01:39 МСК). [Windows CI](https://github.com/qmisoff-droid/qmis-nova/actions/runs/52400721079) завершён успешно: 10/10 тестов, загрузка окна и проверка четырёх DLL, упаковка. Официальный GitHub Release пока не опубликован; клиентские Windows 10/11 не проверены.

1. Распакуйте внешний архив артефакта, затем `NOVA-0.1.0-rc.1-win-x64.zip` в отдельную папку целиком. Сверьте SHA-256 внутреннего ZIP с файлом `.sha256` командой `Get-FileHash .\NOVA-0.1.0-rc.1-win-x64.zip -Algorithm SHA256`. Ожидается `dcce6efc76bffa9fd372cbca67ddf8aa9cb2f08c17e6383d1320dee784d35f30`.
2. Запустите `NovaOS.App.exe` из распакованного каталога на Windows x64 под обычной учётной записью. Это неподписанная тестовая сборка; защитные механизмы Windows должны оставаться включёнными.
3. Нажмите «Проверить файлы». Если все четыре DLL читаются, окно покажет результат «4 из 4». Переключите язык кнопкой в верхней строке; проверку можно отменить и повторить.

**NOT VERIFIED:** запуск на клиентских Windows 10/11 под обычной учётной записью, ручная проверка RU/EN, доступности и DPI. До публикации архива проведите [проверки RC](docs/POST_RELEASE.md#перед-публикацией).

## Сборка из исходников

Потребуются Windows x64, PowerShell 7, [.NET SDK 10.0.405](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) и доступ к NuGet. Версии пакетов заданы в [Directory.Packages.props](Directory.Packages.props). Подробности поддержки ОС и поставки описаны в [архитектуре](docs/ARCHITECTURE.md).

Выполните эти команды из корня репозитория в PowerShell 7.

```powershell
./scripts/build.ps1
./scripts/smoke.ps1
./scripts/package.ps1
./artifacts/app/NovaOS.App.exe
```

Первая команда восстанавливает пакеты, собирает [NOVA.sln](NOVA.sln) в Release x64, запускает тесты и публикует приложение в `artifacts/app/`. Вторая открывает окно, проверяет загрузку и чтение библиотек, затем закрывает его. Третья формирует ZIP и SHA-256 в `artifacts/release/`. Четвёртая запускает приложение для обычной работы. Отчёт тестов сохраняется в `artifacts/tests/tests.trx`.

Для проверки логики на Windows или Linux достаточно .NET SDK. Запустите тесты из корня проекта.

```sh
dotnet test tests/NovaOS.Tests/NovaOS.Tests.csproj -c Release -p:Platform=x64
```

Полная сборка XAML требует Windows. [GitHub Actions](.github/workflows/build.yml) использует одно задание Windows x64 для PR с изменениями кода или сборочных файлов. Старые запуски того же PR отменяются. Отдельный триггер push отключён, чтобы не дублировать задание PR. Срок хранения пакета — 14 дней, отчёта тестов — три дня.

## Документация

- [Статус](docs/STATUS.md) и [результаты проверок](docs/reviews/stage-0.md)
- [Исходное ТЗ](docs/SPEC.md), [архитектура](docs/ARCHITECTURE.md) и [интерфейс](docs/DESIGN.md)
- [Правила](AGENTS.md), [план этапов](ROADMAP.md), [решения](DECISIONS.md), [идеи](IDEAS.md) и [изменения](CHANGELOG.md)

По поручению владельца незавершённая функциональность отложена: см. [ограничения и список доработок](docs/POST_RELEASE.md).

## Команда Codex

Главный агент распределяет задачи и проверяет результат. В одной сессии могут одновременно работать до трёх субагентов. Роли определены в [файлах проекта](.codex/agents/), лимит задан в [конфигурации](.codex/config.toml).

| Роль | Зона ответственности | Модель | Уровень рассуждения |
| --- | --- | --- | --- |
| [architect](.codex/agents/architect.toml) | Архитектура и контракты | GPT-6.3 Astra | `xhigh` |
| [frontend](.codex/agents/frontend.toml) | WinUI 3, XAML и MVVM | GPT-6.2 Sol | `high` |
| [backend](.codex/agents/backend.toml) | Логика .NET и взаимодействие с Windows | GPT-6.2 Sol | `high` |
| [security](.codex/agents/security.toml) | Права, согласие владельца и сохранность данных | GPT-6.3 Astra | `high` |
| [tester](.codex/agents/tester.toml) | Сборка, тесты и соответствие требованиям | GPT-6.2 Sol | `medium` |
| [documentation](.codex/agents/documentation.toml) | Статус, решения и отчёты | GPT-6.2 Sol | `medium` |

В локальном Codex настройки проекта загружаются для доверенного репозитория. Доступность моделей зависит от среды. Подробности и границы проверки приведены в [отчёте о настройке](docs/reviews/team-setup.md).
