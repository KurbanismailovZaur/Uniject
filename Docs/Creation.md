# Создание объектов

## Как изменить источник

1. Найди вызов `From…` в [Bindings](../Runtime/Bindings/) и соответствующий класс в [InstanceGetters](../Runtime/InstanceGetters/). Начни с [BindingToTypeToBuilder](../Runtime/Bindings/BindingToTypeToBuilder.cs) и [BindingToTypeFromBuilder](../Runtime/Bindings/BindingToTypeFromBuilder.cs). Проверь обобщённый вызов, перегрузку с `Type`, сокращённую форму и цепочку с `To`.
2. Сохрани проверку совместимости типов и доступные следующие шаги цепочки. Различай ошибку настройки и ошибку получения объекта. Проверь, где передаются [InjectContext](Container.md) и [CreateOptions](../Runtime/Bindings/CreateOptions.cs).
3. Найди повторные использования источника в [фабриках](../Runtime/Bindings/Factories/) и [пулах](../Runtime/Bindings/Pools/). У этих привязок свои наборы методов и значения по умолчанию.

## Когда происходит внедрение

| Путь в [Container](../Runtime/Container.cs) или источник | Что получает зависимости |
|---|---|
| `Instantiate(Type)` | Параметры конструктора |
| `Instantiate(GameObject)` или `Instantiate(Component)` | Только цели из [InjectTargets](../Runtime/Components/InjectTargets.cs) на том же объекте клона. Обхода всей иерархии нет |
| `AddComponent` | Новый компонент сразу после добавления. Его `Awake` может выполниться раньше |
| `FromInstance`, `FromMethod`, поиск существующего компонента | Сам источник не вызывает `Inject` на результате. Учитывай отдельную инъекцию через контекст |

`FromComponentInNewPrefab` возвращает существующий компонент копии. `FromNewComponentOnNewPrefab` после клонирования добавляет и инъецирует новый. При изменениях проверь префаб с `InjectTargets` и без него, чтобы исключить пропуск и двойное внедрение.

## Выбор объекта и размещение

- `FromComponentOnConsumer`, `FromNewComponentOnConsumer`, `FromComponentInParents` и `FromComponentInChildren` требуют живой `MonoBehaviour` в `ConsumerInstance`. Прямой запрос и прогрев не дают потребителя. Поиск по родителям и детям включает собственный объект и неактивные объекты.
- [FromComponentInHierarchy](../Runtime/InstanceGetters/InstanceGetterFromComponentInHierarchy.cs) обходит контексты от владельца привязки к родителям, исключая логические дочерние контексты. Сначала Unity ищет первое совпадение, включая неактивные объекты. Если оно скрыто логическим дочерним контекстом, поиск продолжается обходом с пропуском закрытых ветвей. Для фабрики зарегистрируй компонент отдельно и используй `FromResolve()`. `FromNewComponentOnRoot` добавляет компонент на объект ближайшего контекста владельца.
- Для обычной привязки [SetGameObjectNameAndParent](../Runtime/InstanceGetters/InstanceGetter.cs) применяет `UnderTransform` в первую очередь. Иначе используется родитель из `GetInfoAboutNearestParentForGameObjects` или перенос в сцену `SceneContext`. Прямой `Instantiate(prefab)` этот шаг пропускает. При добавлении источника, которому нужно размещение, передай `needsPlacement: true` в `ConfigureInstanceGetter`. Так остальные источники не обходят иерархию ради неиспользуемого `CreateOptions`.

## Фабрики и пулы

`BindFactory` и `BindPool` регистрируют конкретный тип фабрики или пула. Именно его кеширует `AsCached()`. Каждое обращение к [Factory.Create](../Runtime/Factory.cs) создаёт корневой контекст контракта результата. `FromResolve()` при этом может вернуть уже кешированный объект. Владелец результата отвечает за его освобождение.

Фабрика без параметра по умолчанию использует конструктор и передаёт источнику `CreateOptions.Default`. В `Factory<TParam, TResult>` аргумент `origin` передаётся отдельно от контекста. Если вызвать `AsCached()` или `AsTransient()` без явного источника параметризованной фабрики, билдер выберет `FromComponentInNewPrefab()`.

- [Pool](../Runtime/Pool.cs) прогревается при создании пула. При расширении он вызывает тот же источник с корневым контекстом результата. Источник обязан выдавать разные ненулевые ссылки. `MaxSize` учитывает свободные и выданные экземпляры, `-1` снимает лимит. При удвоении пустой пул начинает с одного объекта.
- `Reset` вызывается при создании свободного экземпляра, при возврате через `Despawn` и при приёме через `Adopt`. Выдача готового объекта через `Spawn` его не сбрасывает.
- **При очистке пула компонентов уничтожается весь GameObject.** `Clear` и `Dispose` затрагивают свободные и выданные объекты, включая принятые через `Adopt`. Проверь общий объект при `FromNewComponentOn`. Опция `WithoutGameObjectActivation` отключает только `SetActive`. Кеширование пула не регистрирует его на автоматическое освобождение.
- У [CollectionPool](../Runtime/CollectionPool.cs) ключ включает точный тип коллекции и запрошенный размер. Возврат через несовместимый тип, в том числе `object[]` вместо `string[]`, оставляет коллекцию у вызывающего кода. После `Clear` можно вернуть ранее выданные коллекции. `Dispose` завершает работу пула. Возвращай временные коллекции тому же пулу в `finally`. [Общий пул](../Runtime/StaticCollectionPool.cs) пересоздаётся при `SubsystemRegistration`.
