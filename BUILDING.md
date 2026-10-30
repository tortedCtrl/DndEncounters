# Сборка D&D Encounters

Требуется установленный .NET 9 SDK.

- Windows x64: запустить `build-windows.bat` двойным щелчком. Исполняемый файл будет в `publish\win-x64\DndEncounters.exe`.
- Linux x64: `./build.sh linux-x64`
- macOS Apple Silicon: `./build.sh osx-arm64`
- macOS Intel: `./build.sh osx-x64`
- Windows ARM64: `./build.sh win-arm64`

Сборка выполняется для выбранной ОС и архитектуры. Создать универсальный один exe, который напрямую работает на Linux/macOS, невозможно: для каждой платформы нужен свой исполняемый файл.

## Иконка приложения

Положите вашу готовую иконку в корень проекта рядом с `DndEncounters.csproj` и `MainWindow.axaml` под именем `icon.ico`. Для надёжной совместимости используйте настоящий Windows ICO-файл с несколькими размерами (16×16, 32×32, 48×48 и 256×256); PNG, просто переименованный в `.ico`, не подойдёт. Проект подключает файл как Avalonia-ресурс, а окно ссылается на `/icon.ico`. Чтобы заменить значок, замените `icon.ico` новым ICO-файлом с тем же именем и пересоберите приложение. Если имя или путь меняется, синхронно обновите `Icon` в `MainWindow.axaml` и `AvaloniaResource` в `DndEncounters.csproj`. В исходном архиве файла иконки нет, поэтому его нужно добавить отдельно.

## Структура проекта

```
DndEncounters.csproj, App.axaml, MainWindow.axaml   — проект, приложение, разметка окна
MainWindow.axaml.cs        — состояние окна (данные) и конструктор
Models/                    — данные: Monster, Hero, Encounter, EncounterMember, EncounterDifficulty
Logic/                     — правила и вспомогательная логика без интерфейса
    MonsterRules.cs        — правила D&D: опыт, сложность, модификаторы
    CombatRules.cs         — участники боя, инициатива, порядок ходов
    ModelCloner.cs         — глубокие копии моделей
    TextHelpers.cs         — разбор и форматирование чисел и текста
    MonsterTextBuilder.cs  — текстовое описание статблока
Services/                  — работа с файлами: AppDataStore (сохранение), MonsterPdfExporter (PDF)
Views/                     — экраны; все файлы — части одного класса MainWindow (partial class)
    MainWindow.Navigation.cs  — меню, тема, главная, настройки
    MainWindow.Pages.cs       — создание страницы, прокрутка, строка статуса
    MainWindow.Controls.cs    — общие элементы: заголовки, карточки, поля, сворачиваемые блоки
    MainWindow.RichText.cs    — редактор и отображение форматированного текста
    MainWindow.Filters.cs     — фильтры и выбор монстров/героев
    MainWindow.Images.cs      — загрузка и выбор изображений
    MainWindow.Toasts.cs      — всплывающие уведомления
    MainWindow.SidePanel.cs   — выезжающая боковая панель боя
    Monsters/   — редактор монстра (поля, сохранение), коллекция, экспорт в PDF
    Heroes/     — коллекция и редактор героев
    Encounters/ — редактор и коллекция энкаунтеров, шкала сложности
    Combat/     — экран боя, карточка участника, боковые панели добавления
```

Правила, чтобы структура не расползалась:

- Новый экран — новый файл `Views/<Раздел>/MainWindow.<Экран>.cs` с `public partial class MainWindow`.
- Чистая логика (без элементов интерфейса) — в `Logic/`, данные — в `Models/`, работа с файлами — в `Services/`.
- Статические классы из `Logic/` подключены через `global using static` в `GlobalUsings.cs`, поэтому их методы (`ParseInt`, `FormatXp`, `Combatants` и т. д.) вызываются без имени класса.
