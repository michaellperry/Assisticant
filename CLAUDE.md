# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

Assisticant is a .NET MVVM/data-binding library that uses automatic dependency tracking instead of `INotifyPropertyChanged`. Models store state in `Observable<T>`; derived values are `Computed<T>`; view models are plain classes (no base class) that get wrapped in a proxy which raises `PropertyChanged` on the UI thread. On WPF the proxy is `ForView`. On .NET MAUI there is no proxy, and the source generators in `SourceGenerators/` write `INotifyPropertyChanged` instead. Distributed as two NuGet packages, `Assisticant` and `Assisticant.SourceGenerators` (the version of both lives in `NuGet/Core/assisticant.nuspec`).

## Building and testing

This is a legacy Windows-centric solution (`Assisticant.sln`): old-style `.csproj` files targeting .NET Framework 4.8, an SDK project targeting `netstandard1.4` and `netstandard2.1`, and Xamarin.Android/iOS projects. A full build needs Visual Studio/MSBuild on Windows with the Xamarin workloads; it will not fully build with `dotnet build` on macOS/Linux. CI is GitHub Actions on Windows: `build.yaml` builds the core and WPF projects and runs their tests, and `release.yml` packs both packages and tests them. Neither builds the Xamarin projects, whose tooling hosted machines no longer have.

- Build: `msbuild Assisticant.sln /p:Configuration=Release` (restore NuGet packages first; test projects use `packages.config`)
- Tests use MSTest (`[TestClass]`/`[TestMethod]`) with FluentAssertions 4.19. On any OS with the .NET 8+ SDK, run them with `.claude/skills/assisticant-tests/scripts/run-tests.sh [filter]` (e.g. `"FullyQualifiedName~SubscriptionTest"`). It builds a throwaway SDK-style project against `Assisticant.Netstandard` and runs everything except the WPF-only `NotifyDataErrorInfoTests`. Baseline: 108 passed, 4 skipped. On Windows you can also use `vstest.console.exe` against the built test DLL.
- When writing tests, use the `assisticant-tests` skill (`.claude/skills/assisticant-tests/SKILL.md`). It covers the house style and the shared `UpdateScheduler` harness.
- The generators have a demo that checks itself: `dotnet run --project SourceGenerators/Assisticant.SourceGenerators.Demo`. CI does not run it, so run it after changing a generator.
- `Assisticant.Netstandard` can be built alone with `dotnet build Assisticant.Netstandard/Assisticant.Netstandard.csproj`.
- Packaging: `NuGet/pack.ps1` on Windows. It builds and packs `Assisticant` and `Assisticant.SourceGenerators` with the version in `NuGet/Core/assisticant.nuspec`. The nuspec pulls DLLs from fixed `bin\...\Release` paths, so output paths in the csproj files must not change.

## Project layout — one source folder, many projects

All core source lives in `Assisticant/`, but it is compiled by several projects that each select a subset of files and set a platform define:

| Project | Assembly | Define | Contents |
|---|---|---|---|
| `Assisticant/Assisticant.Framework.csproj` | `Assisticant` (net48) | `NETFRAMEWORK` | Platform-neutral core |
| `Assisticant/Assisticant.WPF.csproj` | `Assisticant.XAML` (net48) | `WPF` | WPF layer; references Framework |
| `Assisticant.Netstandard/…csproj` | `Assisticant` (netstandard1.4, netstandard2.1) | `NETSTANDARD1_4` | Core files **linked** from `../Assisticant/` |
| `Android/`, `iOS/` | `Assisticant.Android` / `.iOS` | — | Imperative binding extensions; reference Netstandard |
| `Assisticant/Assisticant.Universal.csproj` | — | `UNIVERSAL` | UWP/PCL build; **not in the solution** (stale) |

Consequences when editing:
- **Adding a core file** means adding a `<Compile>` entry to `Assisticant.Framework.csproj` *and* a linked `<Compile Include="..\Assisticant\..." Link="..."/>` in `Assisticant.Netstandard.csproj`. Old-style csproj files do not glob.
- Platform differences are handled with `#if WPF` / `#if NETFRAMEWORK` / `#if NETSTANDARD1_4` inside shared files.
- The .NET Framework assemblies are strong-named with `Common/Mallardsoft.snk`; `Common/CommonProperties.cs` is linked into them for shared assembly attributes.
- Two test projects live in `Assisticant.UnitTest/`. `Assisticant.UnitTest.Portable.csproj` (references Netstandard) compiles nearly all the tests. `Assisticant.UnitTest.WPF.csproj` (references Framework + WPF) compiles only `NotifyDataErrorInfoTests.cs`, because it needs the WPF proxy. Put new core tests in the Portable project.

## Core architecture

**Dependency tracking** (`Precedent.cs`, `Observable.cs`, `Computed.cs`, `Fields/`):
- `Precedent` is the base for anything that can be depended on. `Observable` (a sentry for mutable state) and `Computed` (a cached derivation) both derive from it; `Computed` is also a dependent.
- While a `Computed` runs its update delegate, it is the thread's "current update". Every `Precedent.OnGet()` read during that time records itself as a precedent of the current computed (`RecordDependent`/`AddPrecedent`). There is no explicit dependency declaration.
- `Observable.OnSet()` calls `MakeDependentsOutOfDate()`, which invalidates dependents transitively. Computeds are lazy: they recompute on the next read. The `Invalidated` event is the hook used by subscriptions and view proxies.
- `Fields/Observable<T>`, `Fields/Computed<T>` and `ComputedSubscription` are the typed wrappers users see; `Collections/` provides `ObservableList`/`ObservableDictionary` and `ComputedList`/`ComputedDictionary`. `ComputedList` uses a `RecycleBin` to reuse child objects across recomputations.
- Weak references (`WeakArray`, `WeakHashSet`) keep precedent→dependent links from causing leaks (see `MemoryLeakTest`).
- `NamedPrecedents.cs` and the visualizer classes support debugging (`Precedent.DebugMode`).

**Update batching / threading** (`UpdateScheduler.cs`): invalidations schedule UI updates rather than firing them synchronously. `UpdateScheduler.Initialize(runOnUIThread)` (called from `ForView.Initialize`) sets how updates get marshalled to the UI thread. Updates scheduled before initialization are queued. `Begin()`/`End()` capture a batch. Observables can be changed from any thread (callers lock), and `PropertyChanged` is still raised only on the UI thread.
- **Contract: `runOnUIThread` must always dispatch asynchronously, never run its action inline** — even when `Initialize`/`ScheduleUpdate` is already called from the UI thread. `Observable<T>.Value`'s setter raises `Invalidated` (which schedules the update through this delegate) *before* it stores the new value (`Fields/Observable.cs`). An inline dispatcher lets a subscriber's read race ahead of the store and observe the stale value. Every built-in adapter honors this: WPF's `ForView` uses `Dispatcher.BeginInvoke` (always posts); Android's `BindingManagerExtensions` hops through `ThreadPool.QueueUserWorkItem` before `RunOnUiThread`. When wiring a new platform (e.g. MAUI), use a delegate that always queues — e.g. `IDispatcher.DispatchDelayed(TimeSpan.Zero, action)` — not `MainThread.BeginInvokeOnMainThread` or an `IsMainThread` inline-execute check, both of which run synchronously when already on the main thread and reproduce this bug class.

**View-model proxying** (`Metas/`, `Descriptors/`, `XamlTypes/`, `ForView.cs`, `ViewModelLocatorBase.cs`):
- `ForView.Wrap(obj)` creates a `PlatformProxy<T>` around any plain object. `ViewModelLocatorBase.ViewModel(() => ...)` does this lazily per property (keyed by `[CallerMemberName]`) and returns the unwrapped instance in design mode.
- `TypeMeta` reflects the view-model type into `MemberMeta`s (properties, `Observable`/`Computed` fields, and methods exposed as commands via `CommandMeta`/`MethodCommand`). `ViewProxy` builds a `MemberSlot` per member. Each slot wraps the getter in a `Computed`, so when its dependencies change the slot fires `PropertyChanged` for that member. Child objects and collections are recursively wrapped (`AtomSlot`, `CollectionSlot`, `ListSlot`, `PassThroughSlot`).
- The platform layer exposes the proxy's members to the binding engine: `Descriptors/` uses `ICustomTypeDescriptor`/`TypeDescriptionProvider` for WPF (plus `INotifyDataErrorInfo` via `Validation/`), and `XamlTypes/` uses `IXamlMetadataProvider` for UWP.
- `ForView.Unwrap<T>(dataContext)` gets the original object back from a proxy (e.g. in code-behind event handlers).

**Mobile** (`Android/`, `iOS/`): there is no XAML, so binding is imperative. `Binding/BindingManager` (in core) plus per-control extension methods (`TextBindingExtensions`, `ButtonBindingExtensions`, list/table views, etc.) subscribe computeds to native controls. The manager is initialized from the Activity/ViewController.

**Timers** (`Timers/`): time-dependent observables (`FloatingDateTime`, `RisingTimeSpan`, `DroppingTimeSpan`, …) that invalidate dependents when a time threshold is crossed. They are driven by `FloatingTimeZone`, which is also initialized with the UI-thread dispatcher.

## Binding on platforms without `ForView` (MAUI, and any platform without an XAML type-descriptor bridge)

`ForView.Wrap`/`ViewModelLocatorBase` are WPF-only (`#if WPF` in `ForView.cs`; the proxy layer needs `ICustomTypeDescriptor`, which doesn't exist outside WPF/UWP). MAUI binds to the view model itself, so the view model has to raise its own change notifications. **On MAUI, use the source generators** (`SourceGenerators/README.md`, and the `assisticant-source-generators` skill):

- `[NotifyPropertyChanged]` on the class makes `{Binding}` update for its `[Observable]` and `[Computed]` properties.
- A `[Computed]` method that returns a sequence generates an `ObservableCollection<T>`, for `ItemsSource`.
- `[Command]` generates an `ICommand` whose `CanExecuteChanged` is raised automatically.

Two rules hold with or without the generators:

- **The UI-thread dispatcher must always be asynchronous** — see the `UpdateScheduler` contract above. This is the single most common source of "the VM says X but the control still shows the old value" bugs on MAUI. A MAUI application has to call `UpdateScheduler.Initialize` itself; nothing does it by default.
- Assisticant's `IValidation`/`INotifyDataErrorInfo` support is WPF-only; don't plan `ValidatesOnNotifyDataErrors` in MAUI XAML.

A view model **without** the generators can still be shown on MAUI, with the imperative pattern that Android and iOS use (`Assisticant.Binding.BindingManager`), but not with `{Binding}`:

- **It has no `INotifyPropertyChanged`.** `{Binding}` reads each property once and never updates. Push every property through `BindingManager.Bind(() => vm.Property, value => control.Foo = value)`, bound in `OnAppearing`, with `Unbind()` + dispose in `OnDisappearing`.
- **`ObservableList<T>`/`ObservableDictionary` have no `INotifyCollectionChanged`** (see `Collections/ObservableList.cs`). On WPF, `ForView.Wrap` hides this by mirroring lists into an `ObservableCollection<object>` (`Metas/ListSlot.cs`). Elsewhere, snapshot with `list.ToArray()` and reassign `ItemsSource` after the mutating method returns — not on every `Add`/`Clear`, which can observe a partial list mid-mutation.

## NuGet packages

- `NuGet/Core`: the main `Assisticant` package. Modern .NET gets `netstandard2.1`, .NET Framework gets `net48`, and WPF on modern .NET gets the `net48` build in `net5.0-windows7.0`. The Xamarin libraries are copied from the published 1.5.8 package, so don't change `Android/` or `iOS/` source without deciding how to build it.
- The `netstandard2.1` and .NET Framework builds must stay one assembly to the compiler: same name, version (`Common/CommonProperties.cs`) and key (`Common/Mallardsoft.snk`). A library that targets modern .NET gets `netstandard2.1`, and the Windows application that uses it gets the .NET Framework build from `net5.0-windows7.0`, WPF or not. `WpfWithLibrary` and `WindowsWithLibrary` in `NuGet/PackageTest` fail to compile when they differ.
- `SourceGenerators`: the `Assisticant.SourceGenerators` package. It is always released with `Assisticant`, at the same version.
- `NuGet/PackageTest`: applications that install the packed files. They run in CI on every pull request.
- To release, set the version in `NuGet/Core/assisticant.nuspec`, merge, and run the `Release` workflow on `master` with `dry-run` cleared. nuget.org trusts that workflow, so there is no API key.
- `NuGet/App`: `Assisticant.App`, which drops starter `Models/` and `ViewModels/` source (`.cs.pp` transforms) into a consuming project.
- `NuGet/Snippets`: Visual Studio code snippets.
