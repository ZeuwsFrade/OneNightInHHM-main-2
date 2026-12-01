# Материалы курсовой по оптимизации HHM

Трек А, собственный проект. Исходная версия игры — `78861c0`. Оптимизированная версия — изменения в текущем рабочем дереве.

| Материал | Где находится |
| --- | --- |
| Условия и определения метрик, воспроизводимый маршрут, обоснование изменений | [Методика](Методика.md) |
| Итоги, проверки и выводы для записки | [Результаты](Результаты.md), [график](Results/release-comparison.png) |
| Показатели по прогонам и итоговое сравнение | [runs.csv](Results/runs.csv), [comparison.csv](Results/comparison.csv) |
| Исходные покадровые значения и состав сборок | [Results/before](Results/before), [Results/after](Results/after) |
| Скриншоты меню и уровня, трассы Profiler | `Results/before/diagnostic`, `Results/after/diagnostic` |
| Микрозамеры операций взаимодействия | `Results/before/interaction/interaction-gc.csv`, `Results/after/interaction/interaction-gc.csv` |
| Снимки Memory Profiler | `Results/before/memory/sample-scene.snap`, `Results/after/memory/sample-scene.snap` |
| Windows Release, запускаемый файл | `Builds/before/release/HHM.exe` и `Builds/after/release/HHM.exe`. Для запуска нужна вся папка `release`. |
| Текст коммита | [COMMIT.txt](COMMIT.txt) |

## Как открыть доказательства

- Unity Profiler. Откройте **Window → Analysis → Profiler**, загрузите `diagnostic/unity-profiler.raw` кнопкой Load. Для сравнения захватов в Profile Analyzer используйте одинаковые диапазоны кадров, по возможности со включённым фильтром Main Thread.
- Memory Profiler. В окне **Window → Analysis → Memory Profiler** импортируйте оба `.snap` и откройте Compare. Снимки получены отдельно от Unity Profiler и разбираются вместе с максимальными значениями счётчиков памяти из `runs.csv`.
- Frame Debugger. `frame-debugger.csv` в папках `before` и `after` перечисляет события одного кадра, их типы и объекты. Сравнение количественных показателей по 20-секундному маршруту находится в CSV замеров.

Локальные Windows-сборки, трассы `.raw` и снимки `.snap` исключены из Git через [Kursach/.gitignore](.gitignore). Для сдачи единым архивом включите их отдельно. Снимки памяти следует передавать только получателю курсовой работы.

## Воспроизведение

1. Для исходной версии используйте отдельную копию проекта с коммитом `78861c0`. Перенесите в неё измерительный код и соответствующие файлы `.meta` из текущей версии. Код находится в `Assets/Editor/HHMCourseBuild.cs` и `Assets/Scripts/HHMCourseBenchmark.cs`. Для оптимизированной версии используйте рабочую версию с теми же файлами. Основной Editor можно оставить открытым, если сборка идёт из отдельных копий.
2. Запустите команды из корня текущего проекта в PowerShell. Замените пути к копиям проекта. Сборочный скрипт использует установленный Unity 6000.3.10f1.

   ```powershell
   .\Kursach\Tools\Build.ps1 before -ProjectPath 'C:\path\to\before'
   .\Kursach\Tools\Build.ps1 after  -ProjectPath 'C:\path\to\after'
   .\Kursach\Tools\Measure.ps1 before
   .\Kursach\Tools\Measure.ps1 after
   python .\Kursach\Tools\Summarize.py
   ```

3. Для экспорта одного кадра передайте путь соответствующей копии в `FrameDebugger.ps1`. Скрипт копирует служебный C# в Editor этой копии и открывает её для захвата. Запускайте его отдельно от замеров Player.

Для маркировки исходного состояния подходит тег `kursach-before` на `78861c0`. Тег `kursach-after` можно поставить на коммит оптимизированной версии после внесения изменений в Git.
