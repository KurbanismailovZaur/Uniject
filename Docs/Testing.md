# Проверки Uniject

Запускай Unity CLI из корня Unity-проекта, в который подключён пакет. Начни с `unity status --json`, сверь путь проекта и состояние редактора. После правок C# проверь компиляцию. Для встроенного пакета тесты доступны автоматически. Если пакет подключён как зависимость и тесты не видны, проверь наличие `com.codomaster.uniject` в массиве `testables` файла `Packages/manifest.json`.

## Выбор тестов

Основные проверки находятся в [Tests/Editor](../Tests/Editor/) в сборке `Uniject.Editor.Tests`. В таблице указаны классы и группы по префиксу.

| Изменение | Какие тесты открыть | Что проверить |
|---|---|---|
| Привязка или новый источник | `ContainerBindingTests`, `ContainerResolve…`, `ContainerInjectContextTests` | Полная и короткая цепочки, две выдачи, запрос из дочернего контейнера |
| Ошибки разрешения | `ContainerTryResolveTests`, `ContainerCircularDependencyTests` | Отсутствие вложенной зависимости, цикл, успешный запрос после ошибки |
| Рефлексия и внедрение | `InjectionPlanTests`, `ReflectionCache…`, `ContainerInstantiateTests`, `ContainerInjectTests` | Приоритет конструктора, наследование метода, отсутствие и дублирование метки |
| Сборка и завершение | `ContainerBuildTests`, `ContainerNonLazyTests`, `ContainerEntryPointsTests`, `ContainerDisposeWithContainerTests`, `ContainerChildContainerOwnershipTests` | Порядок, повторный вызов, очистка при исключении |
| Контексты и обработчики | `Context…`, `TickableManagerTests`, `SignalBusTests` | Вложенные контексты, неактивные объекты, смена подписок во время обхода |
| Фабрики и пулы | `ContainerFactory…`, `ContainerParameterizedFactory…`, `ContainerPool…`, `CollectionPoolTests`, `StaticCollectionPoolTests` | Повторное использование, рост до лимита, возврат, освобождение |

Пример запуска отдельных групп при закрытом редакторе. Подставь нужный класс или префикс. В отчёте проверь имена, число выполненных тестов, ошибки и пропуски.

```powershell
unity test . --mode EditMode --filter 'Uniject.Tests.ReflectionCache' --output Library/Uniject-Reflection.xml
unity test . --mode PlayMode --filter 'Uniject.Tests.ContainerPoolRuntimeTests' --output Library/Uniject-Pool.xml
```

## Генерация и сравнение производительности

1. В Unity 6.7 запусти [InjectionPlanTests](../Tests/Editor/InjectionPlanTests.cs) с обычными настройками. Проверь закрытые и виртуальные методы, закрытый обобщённый тип, выбор конструктора, ошибки, вложенные вызовы и порядок внедрения при пользовательском перечислителе. Повтори после перекомпиляции с `UNIJECT_DISABLE_BAKING`. Верни исходные символы. Для отдельной сборки с классами без обращений к Unity API проверь, что компилятору доступен `UnityEngine.CoreModule` и созданы оба метода.
2. Запускай исходную и изменённую версии по очереди на одной машине, с одинаковыми редактором, платформой, backend, версией Performance Testing, сценами и режимом запуска. Новые измерения CPU перенеси в обе копии. Для изолированного проекта включи в список сборки [сцену фикстуры](../Tests/Runtime/Fixtures/Scenes/SceneLoaderRequested.unity) перед запуском. Рабочий список сцен игры сохрани отдельно.
3. Для каждой серии используй собственное имя XML и сразу сохраняй JSON с результатами Performance Testing. Следующая серия может его перезаписать. Сопоставляй полные имена с параметрами, проверяй единицы и пропущенные сценарии.
4. Для каждой операции сравни медианы времени в наносекундах. Сначала возьми медиану отсчётов внутри запуска, затем медиану независимых запусков. Ускорение равно времени до изменения, делённому на время после него. Для сводного результата используй среднее геометрическое этих отношений. Отдельно укажи число ускорившихся и замедлившихся сценариев.
5. [InjectionPlanCpuTests](../Tests/Performance/CPU/InjectionPlanCpuTests.cs) измеряет повторную инъекцию, полный цикл от регистрации до освобождения и первое обращение. В последнем случае сбрасываются только записи типов фикстуры в кешах метаданных и делегатов. Метаданные CLR уже прогреты. Это измерение не включает запуск приложения.

Пример для отдельной копии проекта с закрытым редактором, где `Results` уже создана.

```powershell
unity test . --mode EditMode --filter 'Uniject.Tests' --output Results/edit.xml --json -- -nographics
unity test . --mode PlayMode --filter 'Uniject.Tests' --output Results/play.xml --json -- -nographics
```

## Когда нужны другие проверки

- **Сцены и уничтожение объектов.** В [Tests/Runtime](../Tests/Runtime/) запускай `SceneLoaderTests` и `ContainerPoolRuntimeTests` в Play Mode. Учитывай отложенный `Destroy`. Фикстура загрузчика добавляет [тестовую сцену](../Tests/Runtime/Fixtures/Scenes/SceneLoaderRequested.unity) в список сборки и удаляет её при очистке. Сравни список до и после запуска.
- **Удаление кода при сборке.** [ReflectionCacheTests](../Tests/Editor/ReflectionCacheTests.cs) проверяют атрибуты, [ReflectionCacheConstructorTests](../Tests/Editor/ReflectionCacheConstructorTests.cs) — выбор конструктора. [InjectionPlayerTests](../Tests/Runtime/InjectionPlayerTests.cs) проверяет выбор и внедрение в Play Mode. При изменении защиты от stripping проверь также IL2CPP Player с Medium и High. Различай сборку и фактический запуск на устройстве. Оставь два публичных конструктора с разным числом параметров. Пометь короткий `[Inject]`, длинный сохрани через `[Preserve]`, чтобы выбор оставался возможным. Проверь, что контейнер вызвал короткий. Вызови `Inject` для закрытого метода с меткой и проверь эффект. Исключи прямые вызовы проверяемых членов из тестового кода.
- **Производительность и память.** Сопоставь [CPU](../Tests/Performance/CPU/), [аллокации](../Tests/Performance/Memory/README.md) и [удержание ссылок](../Tests/Editor/Memory/) для изменённого пути. Сравнивай первый вызов и повторное использование отдельно в одинаковых условиях. `AllocationsPerOperation` считает события выделения памяти. Для удержания ссылок используй категорию `MemoryRetention` в Edit Mode.
- **Только Markdown.** Проверь относительные ссылки, точный регистр путей и наличие `.meta` у новых импортируемых файлов и папок. Проверки документации внешнего проекта могут пропускать пакет.
