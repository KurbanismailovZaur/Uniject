# Changelog

All notable changes to Uniject are documented in this file.

## [2.0.0] - 2026-12-20

### Breaking change

- Uniject now requires **Unity 6.7 (6000.7.0f1) or later**. Upgrade the Editor before installing this version. See the [migration guide](https://mashabela.notion.site/Upgrading-from-1-1-3-43cb35befbee81b890abf253155899a1) or [руководство по переходу](https://mashabela.notion.site/1-1-3-2-0-0-43cb35befbee81148feee92f03824328).

### Added

- Automatic [Reflection Baking](https://mashabela.notion.site/1-4-Reflection-Baking-43cb35befbee81de858dc33c9c0bf062) for supported constructors and injection methods during Unity script compilation. Package Manager installs `com.unity.nuget.mono-cecil` 1.11.6 for this Editor step. Set `UNIJECT_DISABLE_BAKING` and recompile to use reflection throughout.
- Tests for generated calls, reflection fallback, reentrant resolution, Player stripping, first use and steady-state allocations.

### Fixed

- A missing local binding in a subcontainer can no longer recursively enter its own parent binding. The circular dependency is reported and the container can retry after the error.
- Removing an equivalent multicast handler from `SignalBus` no longer leaves an empty delegate on Mono.
- `[Inject]` now survives managed code stripping on Medium and High levels. Since Unity 6.6, UnityLinker kept the marked members but removed the attribute itself, so IL2CPP builds skipped inject methods without an error and ignored `[Inject]` when choosing a constructor. `[Inject]` stays optional on constructors and guarantees that a marked constructor is kept.
- `SignalBus` and `SceneLoader` constructors are marked with `[Inject]`, so `SignalBusInstaller` and `SceneLoaderInstaller` work on Medium and High stripping levels.

### Changed

- Cached resolution, registration, eager initialization, injection queues and disposal allocate fewer temporary objects. `InjectContext.ParameterInfo` is retrieved on first use from cached metadata.
- Context scans use Unity hierarchy queries while respecting nested context boundaries. Tick dispatch uses a struct enumerator. Collection rentals, object pools and repeated signal subscriptions reuse more of their storage.
- The exception for a type without a public constructor suggests marking the constructor with `[Inject]`, because code stripping is a common cause.

### Performance

- In Unity 6.7 Editor Play Mode on Windows with Mono, the geometric mean speedup over commit `98c5cabe` was 2.70× across 174 comparable CPU scenarios. Of these, 161 ran faster, 3 were unchanged and 10 ran slower. See the [measurements and methodology](https://mashabela.notion.site/Performance-6a7b35befbee8307979f0179602f57d1).

## [1.1.3] - 2026-10-06

### Changed

- Now StaticCollectionPool disposed when starts game, it is needed because Unity 6.6 static fields must be cleaned between sessions.
- Now Context finally return list to CollectionPool, it is also needed for Unity 6.6 to correctly work with static fields. 

## [1.1.2] - 2026-10-06

### Added

- PDF doc and sample.

## [1.1.1] - 2026-10-06

### Changed

- Remove unused usings.

## [1.1.0] - 2026-10-04

### Added

- Added a standalone `SignalBus` for synchronous, type-specific signals with `Subscribe<T>`, `Unsubscribe<T>`, and `Fire<T>` overloads, supporting classes, structs, and container-managed disposal through `DisposeWithContainer()`.
- Added `SignalBusInstaller`, a `MonoInstaller` that registers a cached `SignalBus` with container-managed disposal.
- Added editor tests for signal delivery, subscription changes, disposal, and container integration.
- Added CPU performance and managed allocation tests for signal dispatch and subscription cycles with 0, 1, 10, and 100 subscribers.

### Changed

- Renamed `IProvider<T>.HasData` to `HasObject` and `IProvider<T>.Data` to `Object`. This is a breaking API change; update provider implementations and usages to the new property names.

## [1.0.3] - 2026-10-03

### Removed

- Removed `FromComponentInHierarchy()` from factory bindings, including bindings configured through `To<T>()`.

## [1.0.2] - 2026-09-24


### Changed

- Specified Unity 6000.0.0f1 in the package compatibility metadata.

## [1.0.1] - 2026-09-24

### Added

- Declared package dependencies on Unity Test Framework (`com.unity.test-framework` 1.6.0) and Performance Testing (`com.unity.test-framework.performance` 3.2.0).

### Changed

- Specified Unity 6000.0.44f1 in the package compatibility metadata.

### Fixed

- Fixed editor test assembly configuration for installations through OpenUPM or a Git URL by marking the assembly as a test assembly.

## [1.0.0] - 2026-09-23

### Added

- Initial public release of Uniject, a dependency injection framework for Unity.
- Fluent bindings with transient and cached lifetimes, non-lazy resolution, parent containers, and subcontainers.
- Constructor and method injection through `[Inject]`, queued injection, and injection context support.
- Unity component bindings for existing objects, newly created GameObjects, prefabs, Resources, and component lookup in hierarchies.
- Scene and GameObject contexts with installer-based setup and global installers.
- Factories, parameterized factories, custom factories, object pools, and collection pools.
- Entry points, tickable lifecycle management, additive scene loading, and opt-in container-managed disposal through `DisposeWithContainer`.
- Editor, runtime, performance, and memory tests, along with package documentation and an MIT license.
