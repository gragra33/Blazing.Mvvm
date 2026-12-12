# Design: .NET 11 upgrade, package and CI updates

Spec: [spec.md](spec.md). No ADR folder: the user chose to keep the decisions in this file.

Evidence tags: **[S]** from a source, **[T]** tested in a scratch project, **[C]** read from the code.

## 1. Target frameworks (R1 to R5, D1)

### Changes

- Replace `net8.0;net9.0;net10.0` with `net10.0;net11.0` in the 18 projects that use it. Replace `net8.0-windows;net9.0-windows;net10.0-windows` with `net10.0-windows;net11.0-windows` in the 4 Windows hybrid projects.
- MAUI samples (`Blazing.Mvvm.Sample.HybridMaui`, `HybridSample.MAUI`): `net10.0-android;net10.0-ios;net10.0-maccatalyst;net11.0-android;net11.0-ios;net11.0-maccatalyst`, and the Windows append `net10.0-windows10.0.19041.0;net11.0-windows10.0.19041.0`. Update the commented Tizen line in the same way.
- `Blazing.Mvvm.AnalyzerTest`: `net9.0` to `net11.0`.
- `Blazing.Mvvm.Analyzers` stays on `netstandard2.0` (R4).

### Preprocessor guards (D1)

| Location | Guard | Change |
| --- | --- | --- |
| `MvvmComponentBase.cs:281-294` | `#if NET9_0_OR_GREATER` | Remove the guard and the `#else` branch. Keep the `RendererInfo.IsInteractive` code. |
| `MvvmLayoutComponentBase.cs:275-288` | `#if NET9_0_OR_GREATER` | Same. |
| `TransientViewModelDisposalTests.cs:1079-1105` | `#if NET9_0_OR_GREATER` | Remove the guard and any `#else` branch. |
| `TransientViewModelFactoryTests.cs:215-239` | `#if NET10_0_OR_GREATER` | Remove the guard. |
| `DisposalTrackingViewModels.cs:213-225` | `#if NET10_0_OR_GREATER` | Remove the guard. |
| `ComponentTestBase.cs:23-38` | `#if NET10_0` | Remove the guard. .NET 11 needs the same `ComponentsMetrics` registration. With `#if NET10_0` kept, 93 tests fail on net11.0 (`ComponentsMetrics could not resolve`) [T: review]. |
| `MockServiceProvider.cs:46-52` | `#if NET10_0` | Remove the guard. Also make `MockServiceProvider.GetService` (`MockServiceProvider.cs:27`) return `null` for `IComponentPropertyActivator` (new in ASP.NET Core 11), so that Blazor uses its default activator. Without this, 71 tests fail on net11.0 with `NullReferenceException` in `ComponentFactory.PerformPropertyInjection` [T: review]. |
| `EditContextObservableValidatorHandlerTests.cs:42,102,106` | none | `EditContext.Validate()` is obsolete in ASP.NET Core 11 (CS0618, an error with `TreatWarningsAsErrors`) [T: review]. `ValidateAsync` does not exist on net10.0. Use `#if NET11_0_OR_GREATER` with `await ValidateAsync(TestContext.Current.CancellationToken)` (xUnit1051 is an error in this project), and `#else` with `Validate()`. This is a test-only change. The library needs no change, because `OnValidationRequested` still runs synchronous handlers [T: review]. |

Decision: remove the guards that are always true. Rejected: keep them. Dead `#else` branches make a reader think that .NET 8 is still supported.

XML docs that describe .NET 8 behavior change with the guards: `MvvmComponentBase.cs:275`, `MvvmLayoutComponentBase.cs:269` and `LibraryConfiguration.cs:68`.

## 2. Packages (R6 to R9)

Rule for the libraries (R7): a package in the dependency graph of a library in `src/Libraries` keeps the minimum version per target framework in `src/Directory.Packages.props`. For `net10.0` that is 10.0.16, the first release without GHSA-rqwp-67g9-2w53. For `net11.0` it is 11.0.1, the latest servicing release; the advisory does not cover 11.0 (R23). `dotnet pack` writes pinned transitive packages into the nuspec, so `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Logging` and the other `Microsoft.Extensions.*` packages in `src/Directory.Packages.props` also stay at 10.0.16 for net10.0 [review finding 2]. All other packages take the latest compatible version.

Two props files set the versions (a third, `src/Tests/Directory.Packages.props`, was removed by R23):

| File | Role |
| --- | --- |
| `src/Directory.Packages.props` | The library minimums (net10.0 10.0.16, net11.0 11.0.1) and every version that is the same for all projects. |
| `src/Tests/Directory.Packages.props` | **Removed** (R23). It raised the net10.0 group to 10.0.15 only because the library minimum was lower. `src/Tests` now uses the `src` file. |
| `samples/Directory.Packages.props` | Imports the `src` file and sets no version (R23). |

### Library dependencies (`src/Directory.Packages.props`)

| Package | net10.0 | net11.0 | Note |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.Components.Web | 10.0.16 | 11.0.1 | Minimum kept (R7). |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.16 | 11.0.1 | Now per framework. bunit 2.15.2 for net11 needs 11.0.0 or later [S: nuspec], and transitive pinning gives NU1109 if the pin is lower. |
| Microsoft.Extensions.Logging.Abstractions | 10.0.16 | 11.0.1 | Same. |
| Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging | 10.0.16 | 11.0.1 | In the library graph through `Components.Web`. |
| CommunityToolkit.Mvvm | 8.4.2 | 8.4.2 | Already latest. |

`Microsoft.Extensions.Hosting.Abstractions` is not a library dependency. Only `HybridSample.Blazor.Core.csproj:17` uses it. It follows the sample rule below.

### Analyzer (R8)

| Package | Version | Reason |
| --- | --- | --- |
| Microsoft.CodeAnalysis.CSharp, .Workspaces | **5.0.0** (held, latest is 5.12.0) | SDK 10.0.100 ships Roslyn 5.0.0 [S: dotnet/sdk `eng/Version.Details.xml` at v10.0.100]. A compiler rejects an analyzer built against a newer Roslyn (CS9057) [S: Microsoft Learn]. 5.12.0 loads only on SDK 11. 5.0.0 loads on all .NET 10 and .NET 11 SDKs. |
| Microsoft.CodeAnalysis.Analyzers | 5.12.0 | Build-time only. Its DLLs reference Roslyn 4.12 [T]. |
| Microsoft.CodeAnalysis.CSharp.Analyzer.Testing, .CodeFix.Testing | 1.1.4 | Already latest. No test framework dependency [S: nuspec]. |

Rejected: Roslyn 5.12.0. It breaks the analyzer for every consumer on a .NET 10 SDK.

### Tests

| Package | Old | New | Notes |
| --- | --- | --- | --- |
| xunit | 2.9.3 | **xunit.v3 4.0.4** (Microsoft.Testing.Platform v2) | See the decision below. |
| xunit.runner.visualstudio | 3.1.5 | **removed** | VSTest adapter. Not used in MTP mode. Without it the MTP command still passes all tests and writes the `.trx` files [T: review]. |
| Microsoft.NET.Test.Sdk | 18.8.1 | **removed** | VSTest host. Same reason. |
| bunit, bunit.web.query | 2.7.2 | 2.15.2 | Has net10.0 and net11.0 groups [S]. For net10.0 it needs ASP.NET Core 10.0.13 or later, which the library minimum 10.0.16 meets (R23). Holding bunit at 2.11.3 (the newest that accepts 10.0.10) fails with `TypeLoadException` against AngleSharp 1.11.0 [T: review]. |
| AngleSharp | 1.5.2 | 1.11.1 | Transitive pin for bunit. bunit 2.15.2 was built against 1.10.1; 1.11.x passes the tests [T: review]. |
| Moq.AutoMock | 4.0.2 | 4.0.3 | |
| Shouldly | 4.3.0 | 4.3.0 | Already latest stable. |
| System.Security.Cryptography.Pkcs | 9.0.23 | 11.0.1 | Keep the pin. Without it, 9.0.6 comes in transitively with NU1902/NU1903 [T]. |

Decision (the user's choice): xunit v3 on Microsoft.Testing.Platform (MTP).

- The test projects get `<OutputType>Exe</OutputType>` and reference `xunit.v3` 4.0.4.
- A new `global.json` at the repository root holds only `{ "test": { "runner": "Microsoft.Testing.Platform" } }`. It does not pin the SDK version. `dotnet test` on SDK 10 and later then runs the tests in MTP mode [S: https://xunit.net/docs/getting-started/v3/microsoft-testing-platform].
- The CI test step changes from `--logger "trx;LogFilePrefix=..."` to the MTP form: `dotnet test --project <csproj> --no-build --configuration Release --report-xunit-trx` [T: research, review]. Use the default file name. Each run writes `TestResults/<user>_<machine>_<timestamp>.trx`, so no file overwrites another (R13). A fixed `--report-xunit-trx-filename` makes both frameworks write the same name, so do not use it. The "Upload test results" glob `**/*.trx` stays the same.
- Add `TestResults/` to `.gitignore`.
- `ci-cd-test-run.ps1:217-218` matches `Passed!.*Failed:\s+0`. MTP prints `Test run summary: Passed!` and `failed: 0` on separate lines, so the pattern never matches [T: review]. Change the pass pattern to `Test run summary: Passed!` and the fail pattern to `Test run summary: Failed!`.
- Fix the xUnit1051 warnings in `Blazing.Mvvm.Analyzers.Tests` (`MvvmNavLinkTypeSafetyAnalyzerTests.cs:59`, `ViewDisposalBypassAnalyzerTests.cs:633,634,650,669,745`): pass `TestContext.Current.CancellationToken`.

Known regression to resolve (resolved, see section 7): `FetchDataTests` "ShouldShowTableWithData" (two tests) fail on both frameworks under xunit v3, also with bunit 2.7.2 [T: review]. The error is `ObjectDisposedException: The CancellationTokenSource has been disposed` at `FetchDataViewModel.cs:50`. The ViewModel is disposed twice: by `MvvmOwningComponentBase.DisposeAsyncCore` (its scope), and then by `BunitServiceProvider.DisposeAsync`. A likely cause is that xunit v3 calls `IAsyncDisposable.DisposeAsync` on the test class, where xunit v2 called only `Dispose`. This is not proven. The implementer finds the cause first. If the cause is in the library (two owners of one ViewModel), the implementer stops and reports, because that changes the scope. If the cause is in the test or the test ViewModel, the implementer fixes it there and records the cause here.

Rejected: `xunit.v3.mtp-off` with VSTest. It keeps the CI arguments, but the user chose MTP. Rejected: stay on xunit 2.9.3. The user asked for the latest major versions.

Analyzer tests compile their test code against `ReferenceAssemblies.Net.Net80` and ASP.NET Core 8.0.0 packages (`AnalyzerTestReferenceAssemblies.cs:7-14`). Move them to `Net.Net100` and ASP.NET Core 10.0.16 (R23), the lowest version that the library now supports. `Microsoft.CodeAnalysis.Analyzer.Testing` 1.1.4 has `Net100` [T: research].

### Samples and hybrid hosts

| Package | Old | New | Notes |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.Components.* (samples, `samples/Directory.Packages.props`) | net10 10.0.15 | net10 10.0.16, net11 11.0.1 | Remove the net8 and net9 groups. The samples use the `src` values (R23). |
| Microsoft.Maui.Controls, Microsoft.AspNetCore.Components.WebView.Maui | 10.0.0 | net10 10.0.130, net11 11.0.20 | 11.0.x has net11 assets only [S]. |
| Microsoft.AspNetCore.Components.WebView.Wpf, .WindowsForms | 10.0.0 | net10 10.0.130, net11 11.0.20 | Same [S] [T]. |
| Microsoft.AspNetCore.Components.WebView | 10.0.0 | net10 10.0.16, net11 11.0.1 | |
| Microsoft.Extensions.Logging.Debug, Microsoft.Extensions.Hosting, Microsoft.Extensions.Hosting.Abstractions | 10.0.10 | net10 10.0.16, net11 11.0.1 | From the `src` props (R23). `Hosting` and `Hosting.Abstractions` move together [review finding 2]. |
| Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging | 10.0.10 | net10 10.0.16, net11 11.0.1 | From the `src` props (R23). |
| Microsoft.AspNetCore.WebUtilities, WebAssembly.*, Components.Authorization | net10 10.0.10 or 10.0.15 | net10 10.0.16, net11 11.0.1 | |
| Microsoft.EntityFrameworkCore.InMemory | 9.0.0 | net10 10.0.16, net11 11.0.1 | 11.0.x has net11 assets only [T]. |
| Avalonia, .Desktop, .Markup.Xaml.Loader, .Themes.Fluent, .Themes.Simple | 11.2.0 | 12.2.1 | See the decision below. |
| Avalonia.Diagnostics | 11.2.0 | **removed** | No 12.x. The sample does not call `AttachDevTools` [C]. |
| Avalonia.ReactiveUI | 11.2.0 | **removed** | No 12.x. The sample uses no ReactiveUI code. It used only `DynamicData` `AddRange`, which comes in transitively [T]. |
| Tmds.DBus.Protocol | 0.21.3 | **removed** | Avalonia 12.2.1 depends on 0.94.1, which has no audit warning [T]. The pin is not necessary. |
| Refit | 7.2.22 | 18.2.1 | Add `Refit.Reflection` 18.2.1 to the four hosts that call `RestService.For<T>` [T]. 18.2.1 fixes three advisories that affect 17.1.0, published on 2026-12-11: GHSA-6c3c-gqqg-3w6c, GHSA-mrw5-f9mv-7w4v and GHSA-9j67-h845-c745 (request host and path changes, and a redirect that bypasses origin limits). Refit 18 changes some defaults, such as response size limits. With both interfaces, 17.1.0 and 18.2.1 send the same request URLs and headers on both frameworks [T: design review]. Reddit answers 403 to this machine on both versions, so the run check is: the same result as before the update. `IContactsService` has no registration in a host. |
| Markdig | 0.37.0 | 1.6.0 | `Markdown.ToHtml` is unchanged [T]. |
| Nito.AsyncEx.Coordination | 1.0.2 | 5.1.2 | `AsyncLock` has no breaking change [S] [T]. |
| Microsoft.SourceLink.GitHub | 10.0.303 | 11.0.101 | Needs SDK 10 or later [T]. |
| Nerdbank.GitVersioning | 3.10.91 | 3.10.94 | |

Decision: Avalonia 12. `Baksteen.Avalonia.Blazor/BlazorWebView.cs:194` replaces `_blazorWebView.RootComponents.AddRange(...)` and `using DynamicData;` with a `foreach` loop that calls `Add`. This compiles on Avalonia 12 for both Windows frameworks [T]. If the XAML fails to build under compiled bindings (now the default), add `x:DataType` to the failing views. Do not turn compiled bindings off for the whole project unless more than a few views fail.
Rejected: stay on Avalonia 11.3.x. The user asked for new major versions, and the build works [T].

## 3. CI/CD (R10 to R13)

| Item | Old | New |
| --- | --- | --- |
| `actions/checkout` | v6 | v7 |
| `actions/setup-dotnet` | v5 | v6 |
| `actions/upload-artifact` | v6 | v7 |
| `actions/download-artifact` | v7 | v8 |
| `actions/upload-pages-artifact` | v5 | v5 (latest) |
| `actions/deploy-pages` | v5 | v5 (latest) |
| `github/codeql-action` | v4 | v4 (latest) |
| `NuGet/login` | v1 | v1 (latest) |
| SDKs in build and CodeQL jobs | 8.0.x, 9.0.x, 10.0.x | 10.0.x, 11.0.x |
| SDK in publish and docs jobs | 10.0.x | 11.0.x for both. DocFX 2.82.0 ships a `net11.0` runner, and `docfx.json` moves to `net11.0`. |
| DocFX | 2.78.5 | 2.82.0 |

- DocFX 2.82.0 runs on .NET 10 or 11, and builds Blazor projects that target `net11.0` with the .NET 11 runner [T]. With the .NET 10 runner it fails to load the SDK 11 Razor generator [T]. So the docs job installs SDK 11.
- `docs/github-pages/docfx.json` and `docfx-xref.json` change `"TargetFramework": "net10.0"` to `"net11.0"`, so DocFX uses the newest API surface.
- `ci-cd-test-run.ps1` text that says "all three .NET SDK versions" changes to "both .NET SDK versions". The result patterns change for MTP (section 2, Tests).
- The upload v7 and download v8 artifact pair is compatible by the release notes [S]. It is not tested locally.

## 4. BLAZMVVM0022: follow the overload that C# binds (R14, R14.3, R15)

### Problem

To check a call in a method of an intermediate class, the analyzer read the method as syntax only, and `FindCallTarget` copied the C# overload rules. Each review found a C# rule that the lookup did not copy:

- Named arguments, `ref` and `in` parameters, and overloads that call each other (#83 review, first code review).
- Argument types and declaration order (Copilot review on PR #85).
- Generic overloads, `params` collections, omitted `params` tails, and the private, override and positional `bool` rules (full code review on PR #85). Seven of these cases give a false report also at `a801be5`.

Repro from the #83 review:

```csharp
public class A : MvvmComponentBase<Vm>
{
    protected new void Dispose(bool ignored) { }
    protected void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);
}
public class B : A
{
    protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
}
public class V : B, IDisposable
{
    void IDisposable.Dispose() => Dispose(true);
}
```

C# binds `base.Dispose(disposing: disposing)` to `A.Dispose(bool, int)`. The syntactic lookup followed `A.Dispose(bool ignored)`.

### Change: exact binding, cut to the core (the user's choice)

For a method declared in source on an intermediate class, or on the View itself, the analyzer gets the bound operations of the method from the compiler, and checks them with the same code that it uses for the View's own disposal method. The compiler resolves each call, so the analyzer follows the overload that C# binds.

History: the first version of this change grew over 11 code-review rounds to 699 code lines, with rules for shapes that a Blazor View does not contain (casts of `this` to generic and variant interfaces, downcasts, constraint graphs, pointer type arguments, `dynamic` conversions, iterator methods, chains of a thousand helpers). The user asked to check for over-engineering. With a second opinion from the design reviewer, the user chose to cut the analyzer back to the rules below. The review bar is now: a finding counts only for code that a View or its base classes would realistically contain. Every other shape is a known limit.

Rules:

- **Exact binding.** `ReachesMvvmBaseDisposal(method, disposing, search)` takes `OriginalDefinition`, and for a partial method its implementing part (`PartialImplementationPart`). For each declaration whose syntax tree is in this compilation (`Compilation.ContainsSyntaxTree`, which prevents an `ArgumentException` for a method in a referenced project), it gets the semantic model (`Compilation.GetSemanticModel`, one narrow RS1030 suppression with a justification) and the operation (`GetOperation`). The search seeds its model cache with the model of the operation block under analysis, and keeps one model for each other tree.
- **Calls that count.** An invocation in the body, outside lambdas and anonymous methods, counts when its receiver is this object and the method that runs reaches the MVVM base disposal. The operation walk is iterative.
- **Receiver is this object.** `this`, `base` or no receiver (`IInstanceReferenceOperation` with `ContainingTypeInstance`; the implicit receiver of an initializer, such as `Add` in `new Bag { 1 }`, is another object). A conditional access `x?.Dispose()` has a placeholder receiver: the analyzer takes the nearest enclosing conditional access whose part after `?.` holds the call, and uses its receiver. So `_cts?.Dispose()` is not this object, and `this?.Dispose()` is. A conversion of `this` that is not user-defined (a cast or `as`) is this object.
- **Method that runs.** A call on `base`, or a call that is not virtual, runs its bound target. A virtual call on this object runs the most derived override of the same virtual slot in the View type: the analyzer follows `OverriddenMethod` to the end of the slot, and takes the first method of that slot from the View type upward. A `new` method is another slot. For an interface target, the method that runs is `ViewType.FindImplementationForInterfaceMember(target)`, then the same-slot rule.
- **Helpers with other names.** A call on this object is followed whatever its name, when the method that runs has a body in this compilation. So a View override that reaches the base through `Cleanup()` counts.
- **Unknown bodies.** When the analyzer cannot see the body that runs, the call counts only when the bound target has the name of the disposal method, and (for `Dispose(bool)`) does not receive `false`. These cases are: a method without source in this compilation (another assembly, a referenced project, the MVVM base), an abstract method, an interface target without an implementation in the View type, and a dynamic call on this object. A dynamic call has no bound target, so it counts for any arguments when its name is the name of the disposal method. A call with another name in one of these cases does not count. So framework calls such as `StateHasChanged()` never count.
- **The `disposing` value.** Each check carries the known value of parameter 0 of the method being checked, when that parameter is a `bool`: `true`, `false` or unknown. At a call whose target has a `bool` parameter 0, the value that the call passes is: a constant (written or by default); the known value of the caller's parameter 0 when the argument is a reference to it (also through an identity conversion) and the caller cannot write to it (`SemanticModel.AnalyzeDataFlow` on the body: `WrittenInside` or `UnsafeAddressTaken`, or `Succeeded == false`); otherwise unknown. A `false` value to the MVVM base `Dispose(bool)`, or to a method without source, does not count. An intermediate method is checked with the value it receives.
- **Search.** The search is recursive. The active path (key: method and `disposing` value) stops cycles: a method already on the path does not count. Finished results (same key) stop repeated work. A search stops at a depth of 64 methods, and a call at that depth counts (a missed report, never a false report).
- **The method that runs decides** [Copilot review, second round]: for a call with no source body, the MVVM-base check uses the method that the call resolves to, not the bound interface method. So `((IDisposable)this).Dispose()` counts when it runs a disposal method of the MVVM base. Known limit: on `MvvmOwningComponentBase` it runs `OwningComponentBase` code, so it does not count.
- **Any MVVM base disposal counts** [code review 13, finding 1]: a call that reaches a disposal method of the MVVM base (`Dispose()`, `Dispose(bool)` without `false`, or `DisposeAsync()`) counts for both entry methods. So a View whose `DisposeAsync` reaches the base `Dispose()`, for example through `((IDisposable)this).Dispose()` in a `finally`, runs the base cleanup and is not reported. The name rule for unknown bodies is unchanged.
- **Partial entry method** [code review 13, finding 2]: the View's disposal method can be a partial method. The analyzer compares the implementing parts (`PartialImplementationPart ?? method`) when it matches the operation block with the interface implementation.
- **Top-level checks do not change.** `AnalyzeDisposalBlock` checks the View's own `Dispose()` or `DisposeAsync()`, and `AnalyzeNamedType` checks a re-listed interface method on an intermediate class. Each starts a new search with an unknown `disposing` value.

Decisions:

- Chosen: exact binding with a semantic model. It is exact for overload resolution, stays live in the IDE, and removes the code that copied the C# rules.
- Rejected: the syntactic lookup with more C# rules. Each review round found more rules, and seven false reports existed already at `a801be5`.
- Rejected: report at compilation end. Exact without RS1030, but in the IDE the diagnostic shows only after a build or with full solution analysis.
- Rejected: the full rule set of the first version (699 code lines). The extra rules served shapes that Views do not contain, and two of its caches had no measurable effect.

Known limits. Each one gives a missed report unless it says otherwise:

- No control flow: a base call counts wherever it is in the body or its local functions, also in a branch that the `disposing` value makes unreachable, or in a local function that nothing calls.
- A base call inside a lambda or an anonymous method does not count (as at `a801be5`). This can give a false report.
- A call through a local or a pattern variable that holds `this`, a property, an indexer, an event accessor, a delegate, or a static or extension method that receives `this`, is not followed. This can give a false report, as at `a801be5`.
- A virtual call inside the MVVM base, or inside a method without source, is not followed.
- A cast of `this` to a derived class does not change the dispatch: virtual calls still start from the View type.
- An interface target uses only the exact implementation lookup. A generic or variant interface whose lookup finds no method follows the unknown-body rule.
- A call to an iterator method counts like any other call, also when its result is discarded and its body never runs.
- A user-defined conversion of `this` is not this object. A conversion from `dynamic` that runs a user-defined operator at run time is not detected.
- The `disposing` value is followed through parameter 0 and constants only. A value from a field, a local or a computation is unknown, and an unknown value counts.
- A chain deeper than 64 followed methods counts at that depth.
- A method without source counts with its disposal name, also when it skips the base, except when it receives `false`.
- A helper with another name whose body is not in this compilation, or is abstract, does not count, also when it reaches the base. Example: a base component in a shared library or a referenced project has `ReleaseResources()`, which calls the MVVM base disposal, and the View's `Dispose()` calls only that helper. This can give a false report, as at `a801be5`. The rule is needed: without it, framework calls such as `StateHasChanged()` would count [design review 12].

## 4a. Standalone WebAssembly host: DevServer to Gateway (R20 to R22)

Facts [S: https://learn.microsoft.com/aspnet/core/release-notes/aspnetcore-11?view=aspnetcore-11.0#blazor, https://learn.microsoft.com/aspnet/core/blazor/debug?view=aspnetcore-11.0] [T: research scratch project, net10.0;net11.0]:

- DevServer 11.0.0 is deprecated. At startup it prints "Microsoft.AspNetCore.Components.WebAssembly.DevServer is deprecated and will be removed in a future release. Use Microsoft.AspNetCore.Components.Gateway instead." [T: both samples on net11.0].
- `Microsoft.AspNetCore.Components.Gateway` 11.0.0 supports apps that target .NET 11 or later. Its imported targets set `RunCommand` and `RunArguments`, so no host property is necessary. The .NET 11 `blazorwasm` template references it with `PrivateAssets="all"` and sets `StaticWebAssetSpaFallbackEnabled` to `true` for client-route fallback.
- A scratch app with DevServer 10.0.15 for net10.0 and Gateway 11.0.0 for net11.0 runs on both frameworks with `dotnet run`, and serves `/`, `/counter` and the `_framework` files with status 200.

Changes:

| File | Change |
| --- | --- |
| `src/Directory.Packages.props` | Remove the net11.0 `DevServer` version. Add `Microsoft.AspNetCore.Components.Gateway` 11.0.0 with the net11.0 condition. With no net11.0 DevServer version, a net11.0 DevServer reference fails restore (NU1010), which enforces R21. |
| `Blazing.Mvvm.Sample.Wasm.csproj`, `Blazing.Mvvm.Security.Wasm.csproj` | `DevServer` reference with the net10.0 condition. `Gateway` reference with the net11.0 condition and `PrivateAssets="all"` on the `PackageReference`. `PrivateAssets` on a `PackageVersion` has no effect [T: review], so do not copy the form of the existing DevServer `PackageVersion` lines. `StaticWebAssetSpaFallbackEnabled` `true` with the net11.0 condition, so that the net10.0 build stays the same. Gateway needs this property for `/` as well as for client routes: without it, `/` and `/counter` return 404 and only `/index.html` returns 200 [T: review]. It serves R20 and R22. Do not remove it as optional. |
| `HybridSample.Blazor.Core.csproj` | Remove the DevServer reference for both frameworks. DevServer has no `lib` folder. In a class library its targets only set `RunCommand`, and a library has no host [T: review]. Do not add Gateway. |
| `launchSettings.json` of both samples | No change. `inspectUri` stays, because the .NET 10 debug docs require it for net10.0 and the file is the same for both frameworks. `dotnet run` does not read `inspectUri`, so it cannot break the net11.0 run. Gateway ships no debug proxy, so F5 debugging on net11.0 with `inspectUri` probably does not attach. This is not tested. |

Rejected: `OverrideHtmlAssetPlaceholders` from the .NET 11 template. It changes how `index.html` is processed and is not part of the host move. Rejected: Gateway for both frameworks. Gateway does not support .NET 10.

Known limit: F5 debugging in Visual Studio and VS Code is not checked for either framework. The shared `launchSettings.json` keeps `inspectUri` for net10.0.

Results of the runs (T14, T15):

- On net11.0 the host is `blazor-gateway.dll`, with no DevServer deprecation line. Gateway logs `Failed to determine the https port for redirect.` with the `http` profile, because that profile has no HTTPS port. The pages still load. DevServer did not log this.
- In `Security.Wasm`, a full page load of `/admin` after a login without "Remember me" goes to `/login?returnUrl=admin`, on Gateway (net11.0) and on DevServer (net10.0) alike. The app keeps that session only in memory (`SessionLockService.cs:22`). With "Remember me", a full page load of `/admin` shows the Admin page on Gateway.

## 4b. Maintainer review of PR #85 (R23 to R39)

Source: review comment by gragra33 on PR #85, 2026-12-11, tested at `a801be5`. Review bar: realistic code and findings with a trigger.

### Packages (R23)

- `src/Directory.Packages.props`: every `net10.0` pin of `Microsoft.AspNetCore.*` and `Microsoft.Extensions.*` goes from 10.0.10 to 10.0.16, and every `net11.0` pin from 11.0.0 to 11.0.1 (`Microsoft.AspNetCore.Components.Gateway` too). The library nuspec then lists 10.0.16 and 11.0.1.
- `src/Tests/Directory.Packages.props` and `samples/Directory.Packages.props`: their `net10.0` groups raised the pins to 10.0.15 only because the library minimum was lower. With 10.0.16 in `src`, remove each `Update` that no longer raises a version. The tests file then has nothing left and goes, so `src/Tests` uses the `src` file. The samples file stays, because its `Import` of the `src` file is still needed [design review 13, minor 7].
- `AnalyzerTestReferenceAssemblies` moves its ASP.NET Core packages from 10.0.10 to 10.0.16, the new minimum. Section 2 and the trade-off in section 8 about tests on 10.0.15 are then out of date; update them.
- The `WebView.Wpf`, `WebView.WindowsForms` and `Components.WebView` pins use an exact condition (`'$(TargetFramework)' == 'net10.0-windows'`). Change them to `$(TargetFramework.StartsWith('net10.0-windows'))` and the net11 pair, so that R24's new target framework restores [design review 13, finding 1; tested in a scratch copy]. Check that the MAUI samples still restore.
- MAUI and WebView packages: take the newest patch per framework (net10 10.0.130, net11 11.0.20), and EF Core InMemory 10.0.16 / 11.0.1.
- Rejected: pin only `Microsoft.Extensions.Validation` (the user chose to raise the minimum).

### Library (R29 to R33)

- **R29, R30 (`MvvmOwningComponentBase`).** Align with `MvvmComponentBase`:
  - Track the subscribed ViewModel in `_subscribedViewModel`, set where the base subscribes (`MvvmOwningComponentBase.cs:121`). `Dispose(bool)` releases that instance, and does nothing to the ViewModel when nothing was subscribed, so it never resolves a ViewModel from a disposed scope.
  - Move the release of the View's subscriptions (`PropertyChanged`, deactivation, binding helper) into one private method. `DisposeAsync` calls it first, then `DisposeAsyncCore` (the scope), then `IDisposable.Dispose()`. `Dispose(bool)` calls it before `base.Dispose`, as now. The method is safe to call twice.
  - `DisposeAsync` collects exceptions from each step, and rethrows one as it is (`ExceptionDispatchInfo`) or several as an `AggregateException`, as `MvvmComponentBase.cs:160-216` does.
  - `OwningComponentBase` has `DisposeAsyncCore` on net10 and net11, so the method hides it. Decision: change it to `protected override ValueTask DisposeAsyncCore()`, call the base, and remove the pragma and the aspnetcore#25873 comment. The base disposes the scope (if one was created) and does not set `IsDisposed`, so the later `Dispose(bool)` runs in full: the release a second time, then `base.Dispose`, which finds no scope [design review 14, tested on net10 and net11]. So the release must be safe to call twice: it clears `_subscribedViewModel` before it calls `ViewModelViews.Remove`, as `MvvmComponentBase.cs:422` does, and a second call does nothing. A second `Remove` would deactivate a shared ViewModel under a live View. A derived View that overrides `DisposeAsyncCore` still compiles. The R17 reflection dump shows the member as changed from `new virtual` to `override`; record it as an intended change [design review 13, minor 1].
  - `Dispose(bool)` runs the release in a `try` and `base.Dispose(disposing)` in the `finally`, so a throwing `OnDeactivated` on a direct `Dispose()` call still disposes the scope [design review 13, minor 2].
- **R31 (shared `ObservableRecipient`).** No base sets `IsActive = true`: the ViewModel does it itself (`RecipientViewModelBase.OnInitialized`, `RecipientViewModelBase.cs:51`). The bases only set it to `false` on release. So a new internal static class `ViewModelViews` counts the Views of each `ObservableRecipient` instance in a `ConditionalWeakTable`, with a lock per entry, and never activates [design review 13, finding 2]:
  - `Add(recipient)`: the base calls it where it sets `_subscribedViewModel`, before `ViewModel.OnInitialized()`. The order matters for a singleton shared across circuits.
  - `Remove(recipient)`: the base calls it on release. When the count reaches 0, inside the lock, it sets `IsActive = false`.
  - A View that owns its transient ViewModel gives a count of 1, so its behavior does not change. A ViewModel that derives from `ObservableRecipient` directly and controls `IsActive` itself keeps working as now.
  - Rejected: never deactivate a ViewModel the View does not own. A scoped ViewModel would then keep handling messages after its last View is gone.
- **R32.** In each base, the release method calls `Remove` (which can call `OnDeactivated`) in a `try`, and disposes the binding helper in the `finally`.
- **R33 (`TwoWayBindingHelper`).** An internal constructor takes the component's dispatch delegate. The bases pass a delegate that runs the work through `ComponentBase.InvokeAsync` and passes an exception to `ComponentBase.DispatchExceptionAsync`. The dispatched work reads the property value, compares it, and checks the helper's disposed flag, so nothing is read on the raising thread [design review 13, minor 3]. The public constructor stays (R17) and keeps today's behavior. Rejected: change the public constructor (public API change).

### Samples (R24 to R28, R34)

- **R24.** `HybridSample.Wpf` targets `net10.0-windows10.0.19041.0;net11.0-windows10.0.19041.0`. Check that it starts and renders on both.
- **R25.** WebApp `Program.cs`: `app.MapStaticAssets();` before `MapRazorComponents<App>()`, and `@Assets["_framework/blazor.web.js"]` in `App.razor`. Check in a browser that a counter click works on both frameworks, and that a View owns its ViewModel across prerender and interactive rendering.
- **R26.** Remove the `StateHasChanged()` calls that BL0012 reports in Test003, Test010 and Test014, if the demo does not need them; else suppress BL0012 in the sample's `.editorconfig`. Make BLAZMVVM0021 appear in the build output, or correct the README table.
- **R27.** Find the cause of MSB3277 in `Baksteen.Avalonia.Blazor` and `HybridSample.Avalonia`. Fix it if a reference change or a binding redirect is enough; otherwise record the cause here.
- **R28.** Find why the MAUI Android build gets `versionCode ''` (likely Nerdbank.GitVersioning from `src/Directory.Build.props`, with `version.json` only under `src`). Fix it if a sample-only property (for example `ApplicationVersion`, `ApplicationDisplayVersion`, or turning off Nerdbank for the samples) is enough. Otherwise the docs (`running-different-net-versions.md`) say that Android, iOS and Mac Catalyst are not checked.
- **R34.** Security.Wasm: one redirect to the login page (remove the duplicate in `MainLayoutViewModel` or `RedirectToLogin`), navigate to `returnUrl` after a successful login, and remove the `RETURN URL:` line from `Login.razor`.

### Tests and CI (R35, R36)

- **R35.** Make the test wait for the final state without a race (for example wait for the command result, not for an intermediate state that can be missed). Run it 20 times.
- **R36.** Two new jobs in `ci-cd.yml`, on pull requests and pushes, not needed by `publish`:
  - `build-web-samples` on `ubuntu-latest`: SDK 10 and 11, builds the Server, Wasm, WebApp, Security.Wasm, SubpathHosting and AnalyzerTest samples in Release.
  - The Linux job also starts the WebApp sample on each framework and requests `/_framework/blazor.web.js` (expects 200), because a build alone would not catch R25 [design review 13, minor 6].
  - `build-hybrid-samples` on `windows-latest`: SDK 10 and 11, `dotnet workload install maui`, because restore of the MAUI projects covers all their target frameworks, not only Windows [design review 13, minor 5]. It builds WPF, WinForms, Avalonia and the two MAUI samples for the Windows framework (and Android if R28 is fixed).
  - `build-apple-samples` (the user's choice, 2026-12-12): `dotnet workload install maui`, builds both MAUI samples for iOS (a device build, `-r ios-arm64 -p:EnableCodeSigning=false`) and Mac Catalyst. As built: the first run used `-r iossimulator-arm64` and failed on `macos-latest` with `actool`: no simulator runtime matched the Xcode 26.0.1 SDK (23A339). The device build failed in the same way, because `actool` needs the simulator runtime for asset catalogs too, so the net10.0 leg downloaded it with `xcodebuild -downloadPlatform iOS`. The second run also found that the .NET 11 Mac Catalyst SDK needs `SupportedOSPlatformVersion` 17.0 or later; the samples set 17.0 for `net11.0-maccatalyst` only. The first run also found MT7199 on the iOS 27 SDK: the MAUI samples had no `UIApplicationSceneManifest`. Both samples now have the scene manifest and a `SceneDelegate`, as the MAUI 10 and 11 templates do. Each iOS and Mac Catalyst workload pack accepts one Xcode version (error E0191). The job was first a matrix: `net10.0` on `macos-latest` with Xcode 26.0.1 and the runtime download, and `net11.0` on the GitHub-hosted `xcode-27` image with Xcode 27.2. The download failed at random ("Unable to connect to simulator", exit code 70, in 2 of 4 runs; runner-images#15374 has no fix).
  - Decision (the user's choice, 2026-12-12): the job builds `net11.0` only, on `xcode-27` with Xcode 27.2 and SDK 11. This is what CommunityToolkit.Maui does: Apple CI for the newest .NET only. `net10.0` is built for Android and Windows in `build-hybrid-samples`. Rejected: `net10.0` on `macos-15`, the only image with Xcode 26.0.1 and its iOS 26.0 runtime, because it is the older image and GitHub will retire it. Rejected: SDK 10 for the `net10.0` builds, as dotnet/maui-samples does with one .NET version for each folder, because SDK 10 cannot restore a project that also targets `net11.0` (NETSDK1045) [T]. Rejected: a retry of the download, because the cause is not fixed. `.github/actionlint.yaml` declares the `xcode-27` label, which actionlint 1.7.12 does not know. Known risk: CI installs the newest workload set; if it moves a pack to another Xcode version, the job fails with E0191, which names the version. The job does not gate `publish`. Public repository: macOS minutes are free.
  - actionlint checks the file. Keeping the jobs out of `publish` is right: the samples are not shipped.

### Analyzer (R37, R38)

- Add the tests of R37 to `ViewDisposalBypassAnalyzerTests`. With exact binding they need no code change; if one fails, fix the cause in the analyzer within the rules of section 4.
- **R38.** Add a test: a View that overrides `DisposeAsyncCore` or `Dispose(bool)` without a base call, and does not re-implement a disposal interface, gives no report. `docs/github-pages/site/analyzers/BLAZMVVM0022.md` says that the rule does not check overrides of `Dispose(bool)` or `DisposeAsyncCore`, and lists the known limits of section 4 in short form.

### As built (implementation of 4b)

- **R26:** the 5 `StateHasChanged()` calls are removed; no BLAZMVVM diagnostic depended on them. BLAZMVVM0021 never showed because .NET 11 Razor reports it from a generated file, and `.editorconfig` sections do not reach generated files (section 4). A new `.globalconfig` in the AnalyzerTest sample sets only BLAZMVVM0021 to warning. The README and the `.editorconfig` comment are corrected. Warnings: 31 to 27, all intended.
- **R27:** the WebView2 package adds a reference to its WPF control, which conflicts on WindowsBase. A target in both Avalonia projects removes that reference: 0 MSB3277, and the app renders on both frameworks.
- **R28:** two causes. Nerdbank.GitVersioning set `versionCode` to 0, so `samples/Directory.Build.props` sets `NBGV_SetMauiVersionProperties=false`. And `RunAOTCompilation=true` gives XA1044 on net11 Android, which uses the CoreCLR runtime, so it applies to `net10.0-` only. Both MAUI projects build for Windows and Android on both frameworks. CI also builds iOS (a device build without signing) and Mac Catalyst (`build-apple-samples`), but does not run them; the docs say so.
- **R34:** `RedirectToLogin` is removed: it reloaded the whole page, which dropped the in-memory session. The redirect in `MainLayoutViewModel` stays.
- **R36:** push paths also include `samples/**`. The hybrid job builds the MAUI projects per framework, for Windows and Android.
- **Other changes:** WebApp `Program.cs` called `await app.RunAsync();` twice; one is removed. `LocalAuthStateProvider.LogoutAsync` gets the same BL0013 `SuppressMessage` as `LoginAsync`, because a full rebuild failed on it.
- **Process note:** a design reviewer's scratch copy shared this worktree's git data and committed `db9ed0d scratch` on the branch. It was local only. The branch was reset (mixed) to `a801be5`, with no change to the working files, and the link in the scratch copy was removed.

### Issue #83 (R39)

- `CONTRIBUTING.md` says feature PRs are squash-merged, and a squash merge can drop a `Fixes #83` line from a commit message [design review 13, minor 9]. So the PR description says that #83 closes with the release, and the reply to the maintainer asks to add `Closes #83` to the release PR #84, which merges into `master` with a merge commit. The analyzer commit message also has `Fixes #83`.
- Process: the user chose to fix NU1903 in this branch, not in a separate change on `develop`. `develop` fails restore until this PR merges; #84 must not merge before that.

## 4c. Second maintainer review of PR #85 (R40 to R51)

The maintainer reviewed `48ad9ca` (comment 7649639481 and four inline replies). Items 1 to 4 are required for approval; the nits go in the same push.

- **R40 (Security.Wasm sign-out loop, and login without `returnUrl`).** `LoginViewModel.cs:67` navigates to `ReturnUrl ?? "/"`. The app has no `/` page, and `MainLayoutViewModel` records `signout` as the `returnUrl` when the sign-out changes the auth state. Change: a private helper in `LoginViewModel` returns `ReturnUrl` unless it is empty or its path (before `?` or `#`, without a leading or trailing `/`, case-insensitive) is `login` or `signout` (Blazor routes `/signout/` to the sign-out page [code review 4c]); otherwise `secure`. Check: a browser run on both frameworks: log in, sign out, log in again, end on `/secure` signed in; and log in on `/login` with no `returnUrl`, end on `/secure` [design review 4c, material 2]. Rejected: also stop the layout from recording auth pages (the user's choice; one owner of the fix is enough).
- **R41 (analyzer stub).** The analyzer tests compile against the real ASP.NET Core `OwningComponentBase`, so no stub for it [design review 4c, minor 1]. The `MvvmOwningComponentBase` stub in `TestCode.cs` gets `protected override void Dispose(bool disposing)` and changes `DisposeAsyncCore` to `protected override`, as `MvvmOwningComponentBase.cs:242,281` do. All 425 existing analyzer tests keep their results with this change [T: design review]. Existing owning-View tests keep their expected results; a test whose result changes is reported with the reason. New test: an owning View's `public new async ValueTask DisposeAsync() { Dispose(true); ... }` gives no report.
- **R42 (non-blocking test).** `AsyncCommandTestViewModel` gets a `TaskCompletionSource` gate that only this test uses: `LoadDataCommand` awaits the gate when it is set (other tests keep the `Task.Delay(100)`). The test sets the gate, clicks, checks `ExecutionTask.IsCompleted == false` and `IsRunning == true`, releases the gate, awaits the task and checks `Result`. Proof, as built: a click that waits for the command never returns, because the gate opens only after the click; the test run stops at its timeout (exit code 3), so the test cannot pass with a blocking click.
- **R43 (docs).** Add to `parameter-resolution.md` "Threads and exceptions": the View reads the property value when the dispatched work runs, so changes raised quickly on other threads can merge, and the parent can get only the last value. Same line in the PR description.
- **R44 (analyzer docs, the user's choice).** `BLAZMVVM0022.md` Known limits: (a) a `dynamic` call counts by its name: `((dynamic)this).Dispose()` in the View's own `Dispose` counts, but at run time it calls the View's method again; a `dynamic` call that passes `false` also counts. (b) Replace the owning-base line: only `((IDisposable)this).Dispose()` from the View's own `DisposeAsync` gets a report; `Dispose(true)` and `base.DisposeAsync()` count; the MVVM cleanup does run, because `OwningComponentBase.Dispose()` calls `Dispose(true)`.
- **R45.** New test `IntermediateInReferencedProjectSkippingBase_ReportsDiagnostic`: the same code as `IntermediateInReferencedProject_NoDiagnostic`, but the View's `IDisposable.Dispose()` does not call `Dispose(true)`. As built: the referenced intermediate already has an empty body, and by the known limit a method without source counts by its name, so the one change is in the View.
- **R46.** New test in `ViewModelReleaseTests.cs`: an owning View whose release throws (`OnDeactivated`) and whose `DisposeAsyncCore` override throws: `DisposeAsync` throws an `AggregateException` with the two original objects (`ShouldBeSameAs`).
- **R47.** `MvvmOwningComponentBase.DisposeAsyncCore` remarks: do cleanup that needs a scoped service before `await base.DisposeAsyncCore()`, because the base disposes the scope.
- **R48 (claim order).** `OnInitialized` reads `ViewModel` once into a local and uses it for the subscription, `ViewModelViews.Add` and the field [code review 4c]. Known limit: an `add` accessor that attaches the handler and then throws leaves the handler attached after the release, because the release has no field to unsubscribe from; a rollback is not added for this custom accessor shape. In `OnInitialized` of the three bases (`MvvmComponentBase.cs:324-326`, `MvvmLayoutComponentBase.cs:309-311`, `MvvmOwningComponentBase.cs:159-161`): subscribe, then `ViewModelViews.Add(viewModel)`, then set `_subscribedViewModel`. If the subscription throws, the field stays `null` and the release removes nothing. Test: two Views share one `RecipientViewModelBase` instance that re-implements `INotifyPropertyChanged.PropertyChanged` explicitly, with a switch that makes `add` throw. The first View subscribes normally; then the switch is on and the second View's initialization throws; after the second View is disposed, the shared ViewModel is still active. With the old order the test fails (the shared ViewModel is deactivated) [T: design review 4c, material 1]. A wrapper instance cannot test this, because `Remove` on another instance never touches the shared count.
- **R49 (deactivation under the lock): open decision for the design review.** The maintainer asks to set `IsActive = false` after the lock. Risk of that change: View A takes the count to 0 and releases the lock; View B in another circuit calls `Add` and its ViewModel activates itself in `OnInitialized`; then A sets `IsActive = false`, and B shows an inactive ViewModel. Today the lock makes B's `Add` wait until A has deactivated. Options: (a) the maintainer's change, with the race; (b) keep the lock and say in the remarks that `OnDeactivated` and its messenger calls run under a lock for that ViewModel, so a handler must not wait for another View of the same ViewModel; (c) deactivate outside the lock and repeat the check: after `IsActive = false`, if the count is above 0 again, set `IsActive = true`. Decision: (b) [design review 4c]. Two race tests that call `ViewModelViews` directly, with a handler that waits to force the window: a second View that arrives before `IsActive` is written ends inactive with (a); a second View that arrives after the write but before `OnDeactivated` ends active but unregistered from the messenger with (a) and (c), because the first View's `OnDeactivated` unregisters what the second View's `OnActivated` registered. (b) passes both: the second View's `Add` waits at `ViewModelViews.cs:31` until `IsActive = false` (`:54`) is done, and only then activates (`RecipientViewModelBase.cs:51`). No race test is in the suite: each needs a handler that waits to force the window, which makes a slow and timing-dependent test; the remarks and this section keep the rule. Known limit of (b): `OnDeactivated` and its messenger calls run under a lock for that ViewModel, so a handler that blocks on another View of the same ViewModel can deadlock; the remarks say so. Both failures need a singleton ViewModel shared across Blazor Server circuits.
- **R50.** `ViewModelViews` remarks: the last View also deactivates a ViewModel that application code activated itself, for example a singleton activated at startup.
- **R51 (one dispatch).** The `internal` constructor of `TwoWayBindingHelper` takes `Func<Func<Task>, Task> invokeAsync` and `Func<Exception, Task> dispatchException` instead of the composed delegate, and the helper does the `try`/`catch` once. The three bases pass `InvokeAsync` and `DispatchExceptionAsync` (only `InvokeAsync(Func<Task>)` fits, so there is no ambiguity [T: design review]) and lose their `DispatchToRendererAsync`. The public constructor keeps its behavior: it runs the work on the calling thread and ignores its exceptions. New tests cover both, for the public constructor [code review 4c]. The R33 tests stay green without change.

## 4d. Third maintainer review of PR #85 (R52 to R57)

The maintainer reviewed `320716c` (comment 7658161526) and confirmed every earlier item, including the lock decision (R49). Items 1 and 2 are required or should be fixed; 3 to 6 are nits for the same push.

- **R52 (open redirect).** `LoginViewModel.cs:90-100` passes an absolute `ReturnUrl` to `NavigateTo`. The login used `ReturnUrl` on `develop` too (`NavigateTo(ReturnUrl ?? "/")`), but the nesting of R53 hid it for links from outside the app; R53 removes that cover. Change: inside one `try` (a malformed value falls back to `secure`; `ToAbsoluteUri` throws `UriFormatException` for values such as `http://[` or `///example.org`, and `ToBaseRelativePath` throws `ArgumentException` for a case mismatch in a base path), `GetReturnPage` resolves the value with `navigation.ToAbsoluteUri(ReturnUrl)`, accepts it only when its `AbsoluteUri` starts with `navigation.BaseUri` (case-insensitive), takes `navigation.ToBaseRelativePath(...)` only for the R40 check, and returns the absolute URI for `NavigateTo`. Returning the base-relative path is not safe: `/a/..///example.org` resolves to `https://host///example.org`, whose base-relative path `//example.org` the browser reads as protocol-relative [T: design review 4d, material 1]. Rejected: a list of bad prefixes (`http`, `//`, `/\`), because it misses other forms.
- **R53 (nested return URL).** During the auth check, `AuthorizeRouteView` renders `<Authorizing>` inside `DefaultLayout` (`MainLayout`), and `MainLayoutViewModel.RedirectIfUnauthenticatedAsync` (`MainLayoutViewModel.cs:86-92`) then redirects from the login page itself. Change: the method returns without a redirect when the base-relative path (before `?` or `#`, without `/` at either end, case-insensitive) is `login` or `signout`. The user chose this over own `<Authorizing>` content. Known limit: the check compares the escaped path, so a percent-encoded login route such as `/%6Cogin?returnUrl=admin`, which the router treats as `/login`, still nests the return URL, and the login then ends on `/secure`. No link or browser writes such a URL, and the result stays in the app [code review 4d]. As a result, the sign-out page no longer jumps to the login page at once: it shows its 5-second countdown, then goes to `/`, which has no page, so the layout redirects to `/login?returnUrl=` (an empty value, which R40 maps to `secure`). There is no loop, and a second login stays on `/secure` [T: design review 4d].
- **R54 (stale countdown).** `SignOutViewModel.OnInitializedAsync` starts the timer after `await authProvider.LogoutAsync()`. On a direct load of `/signout`, the auth change lets the View go before that `await` returns, so `Dispose` runs before the timer exists and nothing stops it. Change: a disposed flag that `Dispose(bool)` sets; `OnInitializedAsync` does not call `StartCountdown()` when the flag is set; the tick handler also stops when the flag is set. `ViewModelBase.IsDisposed` is a private field (`ViewModelBase.cs:26`), so the sample keeps its own flag. Proof: with R53 on, the View is not disposed before the `await` returns in any flow, so show the guard once with the R53 change turned off and record it [design review 4d, minor 1].
- **R55.** `[Fact(Timeout = 10_000)]` on the test (xunit v3 supports a timeout for async tests). As built: xunit requires a test with a timeout to use `TestContext.Current.CancellationToken` (xUnit1069), so the test awaits `executionTask.WaitAsync(TestContext.Current.CancellationToken)`. The blocking variant now fails after 10 seconds with "failed (canceled)" [T].
- **R56.** Remove one blank line.
- **R57.** `HybridSample.Wpf/Services/FilesService.cs:19` and `HybridSample.Avalonia/Services/FilesService.cs:18`: `InstallationPath => AppContext.BaseDirectory`, as `HybridSample.MAUI/.../FilesService.cs:50`. The project files copy `Assets/docs` to the output folder (check this).
- **Cold package cache (maintainer's note, not for this PR).** Three test runs with an empty `%TEMP%\test-packages` cache passed 856 of 856 [T]. No issue is opened now.
## 5. Docs (R18, R19)

- `docs/github-pages/index.md:5-7`: badges .NET 10 and .NET 11.
- `docs/github-pages/site/samples/sample-projects.md:81`: ".NET 10 and .NET 11".
- `docs/github-pages/site/samples/running-different-net-versions.md`: replace the version lists, commands and package-version policy for .NET 10 and .NET 11. MAUI uses `net10.0-*` and `net11.0-*`.
- `docs/github-pages/site/configuration/view-models.md:91` and the `.NET 8` warning near line 127: the .NET 8 case no longer applies. Remove the warning and the words "on .NET 9 and later".
- `.github/ISSUE_TEMPLATE/bug_report.yml:75`: placeholder `e.g. .NET 11`.
- `Baksteen.Avalonia.Blazor.csproj:16`: description text "Avalonia 11" to "Avalonia 12".
- `samples/Directory.Packages.props`: update the comment, which names the framework groups.
- `docs/archive` does not change.

## 6. Test plan

| ID | Requirement | Test or check | Type |
| --- | --- | --- | --- |
| T1 | R14.1 | New analyzer test: the repro above gives no BLAZMVVM0022. Fails before the fix. | Unit |
| T2 | R14.2 | New analyzer test: the repro with the two `A` bodies swapped reports BLAZMVVM0022 on `V`. Fails before the fix. | Unit |
| T3 | R14, R15 | New analyzer tests (guards; they pass before the fix too): an intermediate `protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);` directly on the MVVM base gives no report, as the positional form does. A View that calls `Dispose(disposing: true)` on an intermediate that hides `Dispose(bool)` without calling the base reports BLAZMVVM0022. | Unit |
| T3a | R14 (lookup climbs) | New analyzer tests, two cases. Case 1: `A : MvvmComponentBase` declares only `protected new void Dispose(bool ignored) { }`, and `B : A` calls `base.Dispose(disposing: disposing)`. C# binds to the base `Dispose(bool disposing)` [T: review]. Case 2: `A : MvvmComponentBase` declares `protected void Dispose(bool ignored, int unused = 0) { }` (no base call, not hiding by signature); `B : A` calls `base.Dispose(disposing: disposing)`. C# binds to `MvvmComponentBase.Dispose(bool disposing)`, so no report. In both cases the analyzer today follows `A` and reports (false positive). The implementer compiles the cases first and records the semantic binding. | Unit |
| T3b | R14 (`false` still reports) | New analyzer test: an intermediate calls `base.Dispose(disposing: false)`. BLAZMVVM0022 reports. | Unit |
| T3c | R14 (finding 12) | New analyzer test. In T3b, T3c and T3d the caller is a second intermediate class, not the View, because a call in the View goes through the compiler-bound path. Intermediate `public void Dispose(bool disposing = true, int unused = 0) => base.Dispose(disposing);` and a caller `base.Dispose(unused: 1)`: no report. | Unit |
| T3d | R14 (finding 12) | New analyzer test: intermediate `public void Dispose(bool disposing = false, bool force = false) => base.Dispose(disposing);` and a caller `base.Dispose(force: true)`: BLAZMVVM0022 reports. Fails before the fix. | Unit |
| T3e | R14 (cycle) | New analyzer test: two intermediate overloads that call each other through a named and a positional call. The analyzer ends, and a cycle that never reaches the base does not count as reaching it. | Unit |
| T3f | R14 (`ref`) | New analyzer test: a nearer `Dispose(ref bool disposing)` and an applicable `Dispose(bool disposing, int unused = 0)`. `base.Dispose(disposing: disposing)` follows the second, as C# does. | Unit |
| T3g | R14 (unmapped required, `false` to another parameter) | New analyzer test: a nearer `Dispose(bool disposing, bool force = false)` without a base call, a further `Dispose(bool disposing = true, bool force = false)` that calls the base, and a caller `base.Dispose(force: false)`: no report. | Unit |
| T3h | R14.1 (overload ranking) | New analyzer theory: `Dispose(ref bool)`, `Dispose(in bool, int = 0)` that skips the base, and `Dispose(bool, int = 0)` that calls it. Named and positional by-value calls follow the by-value overload: no report. Inside each group (exact count, then optional parameters) an exact ref-kind match wins. C# also prefers an exact-count `in` overload to a by-value overload with an optional parameter [T: scratch program]. | Unit |
| T3i | R14.3 (literal type) | New analyzer theory, both declaration orders: `Dispose(bool disposing = true, int force = 0)` calls the base, `Dispose(bool disposing = true, bool force = false)` does not, and a second intermediate calls `base.Dispose(force: false)`. BLAZMVVM0022 reports. Fails before the fix for the `int`-first order. | Unit |
| T3j | R14.3 (literal type) | Same as T3i with the two bodies swapped, both orders: no report. Fails before the fix for the `int`-first order. | Unit |
| T3k | R14.3 (parameter type) | Same overloads as T3i, and the caller passes its own `bool` parameter: `base.Dispose(force: disposing)`. Both orders: BLAZMVVM0022 reports. | Unit |
| T3l | R14.3 (unknown type) | Same overloads as T3i, and the caller passes a field: `base.Dispose(force: _flag)`. Both orders: no report, because the type is unknown and one tied overload reaches the base. | Unit |
| T3m | R14.3 (unknown type, all skip) | Two tied overloads with different `force` types, both with an empty body, and a caller with a field argument. Both orders: BLAZMVVM0022 reports. | Unit |
| T3n | R14.3 (non-`bool` parameter) | Same overloads as T3i, and the caller is `Dispose(bool disposing, int code = 0) => base.Dispose(force: code)`. C# binds the `int` overload. Both orders: no report (the `int` overload calls the base). | Unit |
| T3o | R14.3 (type-based climb) | The nearer class has only `Dispose(bool disposing = true, int force = 0)` without a base call. A further class has `Dispose(bool disposing = true, bool force = false)` that calls the base. The caller is `base.Dispose(force: false)`. C# binds the further overload: no report. Fails before the fix. | Unit |
| T3p | R14.3 (local function) | Same overloads as T3i. The caller has a `bool disposing` parameter and calls `base.Dispose(force: disposing)` inside a local function that declares `int disposing`, once as a parameter and once as a local. Both orders: the type is unknown, so the rule of T3l applies (no report). | Unit |
| T3n2 | R14.3 (non-`bool` parameter, inverse) | T3n with the two bodies swapped: only the `bool` overload reaches the base. The caller passes `int code`, so C# binds the `int` overload. Both orders: BLAZMVVM0022 reports [code review finding 4]. | Unit |
| T3r | R14.3 (no identity among tied) | The argument is `bool`. `Dispose(bool disposing = true, object force = null)` and `Dispose(bool disposing = true, IComparable force = null)` tie, and only one reaches the base. Both orders: no report, by the "at least one tied candidate" rule [code review finding 5]. | Unit |
| T3s | R14.3 (`params`) | `Dispose(bool disposing = true, params bool[] force)` calls the base, and the caller is `base.Dispose(force: true)`: no report [code review finding 1]. | Unit |
| T3s2 | R14.3 (`params` identity) | `Dispose(bool disposing = true, params bool[] force)` and `Dispose(bool disposing = true, object force = null)` tie, and the caller is `base.Dispose(force: true)`. C# binds the `params` overload. Both orders: a report when only the `object` overload calls the base, and no report in the inverse case. | Unit |
| T3s3 | R14.3 (normal form wins) | `Dispose(bool disposing = true, bool force = false)` and `Dispose(bool disposing = true, params bool[] force)` tie, and the caller is `base.Dispose(force: true)`. C# binds the `bool force` overload. Both orders: a report when only the `params` overload calls the base, and no report in the inverse case. No reviewer checked this last fix. | Unit |
| T3t | R14.3 (generic caller) | `A` has `Dispose(bool disposing = true, bool force = false)` without a base call and `Dispose(bool disposing = true, object force = null)` with one. `B<T> : A` calls `base.Dispose(force: code)` with a `T code` parameter. A View derives from `B<bool>`. C# binds the `object` overload: no report [code review finding 2]. | Unit |
| T3u | R14.3 (repeated work) | A chain of 16 intermediate levels where both tied overloads at each level call the same two overloads below, and none reaches the base. BLAZMVVM0022 reports [code review finding 3]. The test has no time assertion, because test startup alone takes about 1.4 s and varies. Measured extra cost of the chain: about 1.0 s before the fix, under 0.1 s after (3 runs each). | Unit |
| T3q | R14.3 (identity wins) | `Dispose(bool disposing = true, object force = null)` calls the base, `Dispose(bool disposing = true, bool force = false)` does not, and the caller is `base.Dispose(force: false)`. Both orders: BLAZMVVM0022 reports. | Unit |
| T7a | R14.3, R14.5 (generic target) | An intermediate has a generic `Dispose<T>(bool disposing = true, T force = default)` that calls the base. The caller calls `base.Dispose(force: false)` (inferred `T`), and in a second case `base.Dispose<bool>(force: false)`: no report. A third case: an explicit type argument excludes a non-generic overload that calls the base, and the generic one skips it: report. | Unit |
| T7b | R14.3, R14.5 (`params` span) | `Dispose(bool disposing = true, params ReadOnlySpan<bool> force)` calls the base, and the caller is `base.Dispose(force: true)`: no report. | Unit |
| T7c | R14.3 (omitted `params` tail) | `Dispose(bool disposing = true, bool force = false)` skips the base, `Dispose(bool disposing = true, bool force = false, params int[] rest)` calls it, and the caller is `base.Dispose(force: true)`. C# binds the first. Both orders: report. | Unit |
| T7d | R14.3 (`params` normal form) | The caller passes a `bool[]` parameter to `params bool[] force` (normal form), and that overload calls the base: no report. | Unit |
| T7e | R14.5 (nested private) | A nested class that derives from its containing class calls a private `Dispose` overload of the containing class that calls the base: no report. | Unit |
| T7f | R14.5 (override next to optional) | `override Dispose(bool)` skips the base, and `Dispose(bool, int = 0)` next to it calls the base. C# binds a one-argument call to the optional overload: no report. | Unit |
| T7g | R14.5 (non-`bool` overload) | `base.Dispose(1)` binds to `Dispose(int)`, whose body calls `base.Dispose(true)`: no report. | Unit |
| T7h | R14.4, R14.5 (`false` not forwarded) | An intermediate `Dispose(bool disposing)` ignores its parameter and calls `base.Dispose(true)`. Callers pass a literal `false`, an omitted default `false`, and `false` through an expanded `params` call: no report in each case. | Unit |
| T7i | R14.4 (`false` forwarded) | An intermediate forwards its parameter (`base.Dispose(disposing)`), and the caller passes `false`, written and by default: report. Existing test T3b also covers the written form. | Unit |
| T7j | R14.5 (`in` and boxing) | An explicit `in` argument binds past a nearer boxing candidate to an `in bool` overload that calls the base: no report. A by-value argument with `object` boxing and `in bool` identity binds the `in bool` overload that calls the base: no report. | Unit |
| T7k | R14.5 (unknown type, exact count) | An `int` field binds to the optional `int` overload that calls the base, next to an exact-count `bool` overload that skips it: no report. | Unit |
| T7l | R14.5 (`params` tail in the View) | The View calls `base.Dispose(true)` directly, bound to an overload with an omitted `params` tail that calls the base: no report. | Unit |
| T7o | R14.3 (second syntax tree) | The intermediate class is in a second source file of the test compilation: the analyzer follows it as in one file, one case that calls the base (no report) and one that skips it (report) [design review finding 3]. | Unit |
| T7p | R14.3 (referenced project) | The intermediate class is in a referenced project (a compilation reference with source). The analyzer does not crash (no AD0001), and treats the method as one without source: no report for a call with `true` [design review finding 1]. | Unit |
| T7q | R14.3 (partial method) | The intermediate declares a partial `Dispose` overload whose implementing part calls the base (no report), and a second case whose implementing part skips it (report) [design review finding 2]. | Unit |
| T7q2 | R14.4 (partial method forwards) | A partial `Dispose` overload whose implementing part forwards `disposing` (with a parameter name that differs from the defining part), and the caller passes `false`: report [design review 4, minor 2]. | Unit |
| T7r | R14.4 (key of method and value) | One search reaches the same intermediate method with `false` and then with `true`: a first intermediate method calls `Dispose(false); Dispose(true);`, both bound to a second intermediate method that forwards its parameter. The calls are in an intermediate method, not in the View, so that one search sees both: no report [design review finding 3]. | Unit |
| T7s | R14.4 (no source, `false`) | A View calls `Dispose(false)` on an intermediate without source in this compilation that overrides `Dispose(bool)`: report, as at `a801be5` [design review finding 4]. | Unit |
| T7t | R14.4 (reassigned parameter) | An intermediate assigns `disposing = true;` and then calls `base.Dispose(disposing)`, and the caller passes `false`: no report [design review finding 5]. | Unit |
| T7u | R14.4 (self call with another value) | An intermediate `Dispose(bool disposing)` calls `Dispose(true)` when `disposing` is `false`, else `base.Dispose(disposing)`. The caller passes `false`: no report [design review finding 6]. | Unit |
| T7v | R14.3 (other arguments and `DisposeAsync`) | A two-argument call `Dispose(true, 1)` and a `DisposeAsync(bool, int)` overload: each with a body that calls the base (no report) and one that skips it (report) [design review finding 8]. | Unit |
| T7x | R14.4 (possible writes) | An intermediate receives `false` and writes `true` to `disposing` before it forwards it, by: compound assignment (`disposing |= true`), a `ref` argument, an `out` argument, a deconstruction, a `ref` local alias, a `ref` assignment, a `ref` conditional, a write inside a lambda that runs, and a write inside a local function. Each case: no report [code review 2, findings 1 and 9; design review 3, finding 2]. A read-only use (`nameof`, `is var`, an `in` argument) keeps the known value: report. | Unit |
| T7z2 | R14.3 (virtual dispatch, more cases) | (a) The virtual call is inside an intermediate method and the View override skips the base: report. (b) The override is in a nearer intermediate, not in the View, and skips the base: report. (c) The View hides the method with `new`, and the hidden virtual method calls the base: no report, because the runtime does not call the `new` method. (d) A generic intermediate with a virtual `Dispose(bool)` that the View overrides and skips: report [design review 3, finding 1]. | Unit |
| T7ad | Limit (control flow) | An intermediate has `if (disposing) base.Dispose(true);`, and the caller passes `false`: no report. This pins the known limit and the intended change against `a801be5` [design review 3, finding 2 recommendation]. | Unit |
| T7y | R14.4 (identity cast) | An intermediate forwards `(bool)disposing`, and the caller passes `false`: report [code review 2, finding 5]. | Unit |
| T7z | R14.3 (virtual dispatch) | The View overrides `Dispose(bool)`, and its `IDisposable.Dispose()` calls `Dispose(true)`, bound to a virtual intermediate method. One case: the View override calls the base (no report). Other case: the View override skips the base (report) [code review 2, finding 3]. | Unit |
| T7z3 | R14.3 (dispatch reaches cleanup) | The virtual call is inside an intermediate method, and only the View's override reaches the base: no report. The call binds to the intermediate method, so the test fails without the dispatch lookup [code review 3, finding 6]. | Unit |
| T7z4 | R14.3 (abstract View) | An abstract View whose most derived override of `Dispose(bool)` is abstract: no report for `Dispose(true)`, and a report for `Dispose(false)` [code review 3, finding 1; design review 5, minor 4]. | Unit |
| T7z5 | R14.3 (casts of this) | `((V)this).Dispose(true)` bound to a method that calls the base: no report. `((IDisposable)this).Dispose()` in an intermediate method, where the View's explicit implementation reaches the base: no report, and a second case where it skips: report. A default interface method that reaches the base: no report. An intermediate implements the interface with a virtual method that skips the base, and the View overrides it and reaches the base: no report, and the inverse: report [design review 5, finding 1]. `(this as IDisposable)?.Dispose()` that reaches the base: no report. A user-defined conversion of `this` to another class with a `Dispose` method: the call does not count, report [design review 5, minor 1]. | Unit |
| T7z7 | R14.3 (closed generic interface) | An intermediate `B<T>` calls `((IRelease<T>)this).Dispose(...)`, and the View derives from `B<int>` and implements `IRelease<int>` with a method that skips the base: report. The same with a generic default interface method that skips the base: report. And the inverse, where the implementation reaches the base: no report [code review 4, finding 1]. More cases: `IRelease<List<T>>` with an implementation that skips the base (report); an interface call inside a generic method that uses its own type parameter, with an implementation that skips the base (report); a View that implements two constructions of the interface (no report) [design review 7, minor 4]. | Unit |
| T7z8 | R14.3 (variant interface) | A covariant `IRelease<out T>`: the View implements `IRelease<string>` with a method that skips the base, and an intermediate calls through `IRelease<object>`: report. The contravariant inverse: report. With two variant matches: no report [code review 4, finding 2]. | Unit |
| T7z9 | R14.3 (downcast) | An abstract View, and a sealed class derived from it. An intermediate calls `((Sealed)this).Dispose(true)` and `(this as Sealed)?.Dispose(true)`: report when the sealed override skips the base, no report when it reaches the base (also with `false` passed where the concrete method ignores it) [code review 4, finding 3]. Cache cases [design review 7, finding 2; design review 8]: (1) an intermediate calls `(this as Sub)?.Dispose(true); Dispose(true);`, `Sub`'s override skips the base and the View's own override reaches it: no report. (2) The other order: `Dispose(true); (this as Sub)?.Dispose(true);`, the View's override skips the base and `Sub`'s override reaches it: no report. A cache without the start type reports in one of the two. A cast to an unrelated class: the call counts [design review 7, minor 2]. | Unit |
| T7z9b | R14.3 (nested dispatch after a downcast) | Every step is a `Dispose` overload, because only calls with the disposal method's name are followed [design review 9, finding 1]. `A : MvvmComponentBase<VM>` has `public new void Dispose() { (this as S)?.Dispose(true); }`. The View `V : A, IDisposable` has `void IDisposable.Dispose() => base.Dispose();` and `protected virtual void Dispose(bool disposing, int stage) => base.Dispose(disposing);`. The sealed `S : V` overrides `Dispose(bool disposing) => Dispose(disposing, 0);` and overrides `Dispose(bool, int)` with an empty body: report. The inverse (`S`'s `Dispose(bool, int)` reaches the base, `V`'s is empty): no report. Key cases: `S` does not override `Dispose(bool)`, and `V.Dispose(bool)` calls `Dispose(disposing, 0)`; `A.Dispose()` calls `Dispose(true); (this as S)?.Dispose(true);` with `V`'s two-argument method empty and `S`'s reaching the base, and the other order with the bodies swapped: no report in each. A key without the start type reports in each [implementation round 5]. | Unit |
| T7z9d | R14.3 (closed start type) | (a) An intermediate method in `Branch<T>` casts `((Branch<T>)this)` and calls the interface method of `IRelease<T>` on the result. Two layouts, each with the deciding method in the View [design review 10, finding 1]: (a1) the View derives from `Branch<int>` and implements `IRelease<int>` with a method that skips the base, and `Branch<T>` does not implement the interface: report; (a2) `Branch<T>` implements `IRelease<T>` with a virtual method that reaches the base, and the View overrides it and skips: report. As built, (a1) and (a2) are guards: their start type is `MyView`, which is never the same class as `Branch<T>`, so they pass also without the fix. The tests that show the fix use a downcast to `Branch<int>` first, then the identity cast: (a3) the call runs `Branch<int>`'s re-implementation of `IRelease<int>`, which skips the base: report; (a4) after the identity cast, a cast to another construction is unrelated: no report. A cache guard checks the start type in the cast-cache key [implementation round 6]. (a5) Inside `MySealedView<T>`, `(this as MySealedView<int>)?.Dispose(true)` (a `NoConversion` `as`) targets a method that skips the base: report [implementation round 6]. (b) An intermediate calls `(this as Sealed<int>)?.Dispose(true)`, so the start type becomes `Sealed<int>`. Inside the method that call reaches, `(this as Sealed<string>)?.Dispose(true)` targets a method that skips the base: the cast is unrelated, and the call counts: no report. A comparison by `OriginalDefinition` only would follow the target and report [design review 10, minors 2 and 3]. | Unit |
| T7z9f | R14.3 (pointer type arguments) | A cast of `this` to `Branch<T*[]>` and to `Branch<delegate*<T, void>[]>` in an unsafe generic body, where the View's implementation skips the base: report, as at `a801be5` [code review 6, finding 1]. | Unit |
| T7z9g | R14.3 (`this as T`) | An intermediate method with `where T : Derived` calls `(this as T)?.Dispose(true)`: report when `Derived`'s override skips the base and the View's override reaches it, and no report in the inverse. A `T` constrained to another type parameter with a class constraint gives the same results. A `T` without a class constraint keeps the start type [code review 6, finding 2]. | Unit |
| T7z12 | R14.3 (helpers) | (a) An intermediate `Dispose()` calls the virtual `Dispose(true)`; the View override calls `Release(disposing)`, which calls `base.Dispose(disposing)`: no report. (b) An intermediate `Dispose() => Dispose(true)` bound to the MVVM base; the View override calls `Cleanup()`, which calls `base.Dispose(true)`: no report. (c) The View's `IDisposable.Dispose()` calls a helper `Cleanup()` that calls `base.Dispose()`: no report. (d) A helper that calls only framework methods (`StateHasChanged()`, `InvokeAsync(...)`): report. (e) A helper that receives `false` and forwards it to `base.Dispose(d)`: report [code review 7, M1]. (f) An abstract View's `Dispose()` calls `protected abstract void Cleanup();`: report. (g) An interface call with another name whose lookup finds no single method (two constructions): report. (h) Two helpers that call each other and never reach the base: the analyzer ends and reports. (i) `Log(false)` whose body calls `base.Dispose(true)`: no report [design review 11]. | Unit |
| T7z14 | R14.3 (round 8) | (a) A linear chain of 1,500 helpers without a base call: no crash; the call at the limit counts, so no report (the depth limit) [N1]. A chain of 200 helpers without a base call: report. A cyclic graph of 300 helpers (`(2i+1)%n`, `(2i+2)%n`) without a base call: report, so that the limit is above realistic graphs. (b) A View's disposal method creates `new Bag { 1 }` where `Bag` derives from an MVVM base and `Add` reaches its own cleanup: report [N2]. (c) `((dynamic)this).Cleanup()`: report [N3]. (d) A helper with another name reached through interface dispatch (explicit implementation and default interface method), one that reaches the base (no report) and one that skips (report) [n2]. | Unit |
| T7z15 | R14.3 (round 9) | (a) 999 helpers in a chain, the last one with an expression of 5,000 additions, and no base call: no crash (no AD0001, the process does not stop); the result is a report or, when a stack limit is reached, no report. A one-helper control with the same expression: report [finding 1]. (b) One cast of `this` to a type parameter whose constraints form diamonds of 20 levels: correct result; time measured before and after, no time assertion [finding 2]. | Unit |
| T7z16 | R14.3 (round 10) | (a) As built with 512 constraints, not 1,024: at 1,024 the C# compiler itself (constraint resolution) overflows the test host before the analyzer runs, also with one helper; 512 still overflowed the old analyzer at 999 helpers. 999 helpers in a chain, and the last one casts `this` to a type parameter with a chain of constraints: the analysis completes with no AD0001, and the result follows the effective class [finding 1]. (b) `(Proxy)(dynamic)this` where `Proxy` is a struct with an explicit conversion operator from the View and its own `Dispose()`, and the View's cleanup does not run: report. `(IReleasable)(dynamic)this` and `(MyViewBase)(dynamic)this` that reach the base: no report [finding 2]. | Unit |
| T7z17 | R14.3 (final round) | (a) As built with 1,536 levels, not 4,096: at 3,000 or more the C# compiler itself overflows in the test host; 1,536 still overflowed the old recursive search, and a separate harness confirmed 4,096 with the iterative search (report, 102 ms). An `InsufficientExecutionStackException` in the operation block under analysis now counts, where it was an AD0001 before. 999 helpers in a chain, and the last one casts `this` with a type argument of many nested array levels (`T[][]...`): the analysis completes with no AD0001; a one-helper control reports [A1]. (b) `((T)(dynamic)this).Close()` with a class constraint and with an interface constraint, where the View's `Close()` reaches the base: no report [A2]. (c) A discarded iterator result wrapped in a conversion from `dynamic` to a type with a conversion operator that enumerates it, where the iterator reaches the base: no report [A3]. All existing tests keep their results after the iterative search (behavior unchanged). | Unit |
| T7z12d | Cost | 100 Views that share an intermediate with 500 helpers: time measured before and after the model cache, no time assertion [n1]. | Unit |
| T7z12c | Cost | A View whose disposal method reaches a graph of many helpers (for example 300 helpers, each calling two others) with no base call: report, time measured before and after, no time assertion [design review 11, minor 4]. | Unit |
| T7z13 | R14.3 (conditional chain, conversions, constraints, partial iterator) | `this?.Dispose(true)?.ToString()` in the View and in an intermediate, bound to a `Dispose` overload that returns a value (for example `string Dispose(bool, int = 0)`) and reaches the base: no report [M2; design review 11, minor 5]. `((T)(object)this).Dispose(true)` with `T` without a class constraint, reaching the base: no report [M4]. `where T : U, W` with `U : MyView` and `W : MySubView`, in both constraint orders, and `where T : MyView, W`: the result follows `MySubView` in each [M3]. A discarded call to a partial iterator method: report [m1]. | Unit |
| T7z9e | Cost | 1,800 identical downcasts at depth 240: the result is correct, and the measured time is reported before and after the comparison cache. No time assertion [code review 5, finding 2]. | Unit |
| T7z9c | Note | As built, key case 1 of T7z9b reaches the base in `S` through a non-virtual helper `Dispose(bool, string)` on an intermediate class, because `base.Dispose(disposing)` in `S` would run `V`'s override and recurse without end at run time (CLR probe). Two more tests cover the `base` call that keeps the start type, and a cast compared with the narrower start type. | Note |
| T7z10 | R14.3 (wrapped discard) | An iterator call wrapped in `?.` as a statement, in `_ = this?.Dispose(...)`, and in a reference conversion to a discard: report in each case [code review 4, finding 4]. | Unit |
| T7z11 | R14.3 (missing interface) | An intermediate casts `this` to an interface that no class in the View's hierarchy implements, and calls its disposal method: no report (the null-lookup rule) [code review 4, finding 5]. | Unit |
| T7z5n | Note | As built, T7z5 uses a test interface `IReleasable`, not `IDisposable`. A cast to `IDisposable` inside the View's own `IDisposable.Dispose` dispatches back into the method under analysis, which is a cycle. `UnsafeAddressTaken` has no test that fails on its own, because the compiler also lists `&disposing` in `WrittenInside`. The dispatch cache has no test, because it only saves work. | Note |
| T7z6 | R14.3 (iterator) | An intermediate `Dispose(bool)` calls an iterator method and an async iterator method that contain `base.Dispose(true)`, and discards the result (as a statement, and with `_ =`): report. A second case consumes the result with `foreach` and `await foreach`: no report [code review 3, finding 4; design review 5, finding 2]. The iterator methods have the name of the disposal method, because the name check runs first: a `Dispose` overload for the `foreach` case, and a `DisposeAsync` overload for the `await foreach` case in the `DisposeAsync` path [design review 6]. | Unit |
| T7x2 | R14.4 (data flow fallbacks) | A body where `AnalyzeDataFlow` gives `Succeeded == false` (the `ref` return expression of probe 146), and a body that takes the address of the parameter in unsafe code (probe 147): no report in each case [code review 3, finding 7]. | Unit |
| T7aa2 | R14.3 (dynamic receivers) | `this?.Dispose(force: code)` and `((dynamic)this).Dispose(true)`: no report [code review 3, finding 2]. | Unit |
| T7aa | R14.3 (dynamic call) | An intermediate calls `this.Dispose(force: code)` with a `dynamic` argument: no report [code review 2, finding 4]. | Unit |
| T7ab | R14.3 (`this?.`) | The View calls `this?.Dispose(true)`, bound to an overload that calls the base: no report [code review 2, finding 8]. | Unit |
| T7ac | Cost | 600 forwarding calls in one intermediate method: the test result is correct, and the measured analyzer time is reported before and after the write-cache change. No time assertion [code review 2, finding 6]. | Unit |
| T7w | Razor | Build the `Blazing.Mvvm.AnalyzerTest` sample. Its BLAZMVVM0022 diagnostics are the same as before the change, and no AD0001 occurs [design review finding 9]. | Check |
| T8a | Cut to the core | The rows above that test a dropped rule (casts and downcasts with start types, generic and variant interface fallback, `this as T` constraint classes, pointer type arguments, conversions from `dynamic`, iterator and discard rules, `?.` chains, the depth and stack cases above 64, the cost cases for dropped caches) are no longer tests of behavior. Delete their tests, except one pin for each known limit in section 4 where a simple test exists (for example: a discarded iterator call counts; a downcast keeps the View as the start type; a call inside a lambda does not count; a chain deeper than 64 counts; a helper with another name without source gives a report). Every test for a kept rule keeps its expected result unchanged. The implementer lists each deleted test with the dropped rule that it tested [design review 12, minor 4]. | Unit |
| T8b | Cut to the core | Common View patterns, each with a test (existing or new): override `Dispose(bool)` that calls the base (no report) or skips it (report); `IDisposable.Dispose() => base.Dispose()` (no report); an intermediate `Dispose(bool)` that forwards `disposing` (no report) and one that receives `false` (report); a helper `Cleanup()` that reaches the base (no report); `_cts?.Dispose();` as the only call (report); `this?.Dispose()` bound to a method that reaches the base (no report); `((IDisposable)this).Dispose()` in an intermediate where the View implementation reaches the base (no report); a dynamic call named `Dispose` (no report) and one with another name (report); an intermediate in a referenced project (no crash); a partial method (followed); an intermediate `Dispose()` that calls the virtual `Dispose(true)` where the View's override skips the base (report), and the same where the View hides the method with `new` (not followed); a disposal method that creates `new Bag { 1 }`, whose `Add` reaches the base of `Bag` (report) [design review 12]. | Unit |
| T8d | Code review 13 | (a) A View with `IAsyncDisposable` whose `DisposeAsync` awaits `base.DisposeAsyncCore()` and in `finally` calls a helper that calls `((IDisposable)this).Dispose()`, where the View's `IDisposable.Dispose()` calls `base.Dispose()`: no report. A control where the sync method skips the base: report. (b) A View with `public new partial void Dispose();` and an implementing part with an empty body: report; with `base.Dispose()`: no report. | Unit |
| T9a | R23 | `dotnet restore src/Blazing.Mvvm.slnx --force` and of each sample solution: no NU190x. Nuspec dependency groups: net10.0 at 10.0.16, net11.0 at 11.0.1. | Check |
| T9b | R29 | Unit tests on `MvvmOwningComponentBase`: `DisposeAsyncCore` throws and `Dispose(bool)` throws: an `AggregateException` with both; one throws: that exception as it is. | Unit |
| T9l | R29 | A direct `Dispose()` on an owning View: the release and the scope disposal both throw: an `AggregateException` with the two original exceptions, in that order, and the scope is disposed; one throws: that exception as it is. | Unit |
| T8e | R14.3 (Copilot review, second round) | A View's own `DisposeAsync` that calls `((IDisposable)this).Dispose()`, on `MvvmComponentBase` and `MvvmLayoutComponentBase`: no report; the same View without that call: report. On `MvvmOwningComponentBase` the call runs `OwningComponentBase` code, so the rule reports (known limit; `base.DisposeAsync()` counts). | Unit |
| T9c | R30 | Unit tests: a View disposed before its first `SetParametersAsync` resolves no ViewModel; a ViewModel whose `Dispose` raises `PropertyChanged` does not reach the View's handler or the two-way binding callback; a View that swapped its ViewModel unsubscribes the instance it subscribed to. | Unit |
| T9d | R31 | Unit tests on all three bases: a scoped `ObservableRecipient` used by a layout and a page stays active after one is disposed and goes inactive after both; after that, a new View makes it active again; an owned transient ViewModel goes inactive with its View. For `MvvmOwningComponentBase`: one of two Views that share a ViewModel is disposed through `DisposeAsync`, and the ViewModel stays active (the release runs twice on that path) [design review 14]. | Unit |
| T9e | R32 | Unit test: `OnDeactivated` throws, and the binding helper is still disposed (the parent's callback is no longer invoked). | Unit |
| T9f | R33 | bUnit test: the ViewModel raises `PropertyChanged` on a thread-pool thread; the test asserts that the parent's callback ran with dispatcher access (`Dispatcher.CheckAccess()` inside the callback, or the parent re-rendered with the new value), not only "no exception", because the helper swallows exceptions today [design review 13, minor 4]. A callback that throws reaches the renderer's error handling. | Unit |
| T9g | R24, R25, R34 | Run WPF, WebApp and Security.Wasm on both frameworks: WPF renders; WebApp is interactive, and a View owns its ViewModel across prerender and interactive rendering (the ViewModel is disposed with the View after navigation); Security.Wasm redirects once and returns to `/admin` after login. | Runtime |
| T9h | R26, R27, R28 | Build the AnalyzerTest, Avalonia and MAUI samples: warning counts before and after; Android build result or the docs change. | Build |
| T9i | R35 | Run the fixed test 20 times: 20 passes. | Unit |
| T9j | R36 | actionlint; the new jobs pass on the PR run on GitHub. | Lint, CI |
| T9k | R37, R38 | Each new no-report test has a report case that differs by one change (for example the body skips the base), so the no-report case does not pass with the analyzer turned off unnoticed [design review 13, minor 8]. Also add the maintainer's A6 shape `((MvvmComponentBase<VM>)this).Dispose()` (no report) with its pair. | Unit |
| T8c | Cut to the core | The analyzer project builds with 0 warnings and one RS1030 suppression. The AnalyzerTest sample gives the same BLAZMVVM0022 result as at `a801be5`. | Build |
| T7m | Regression | All earlier rows T1 to T3u keep their expected results, except T3l: C# binds `base.Dispose(force: _flag)` with a `bool` field to the `bool` overload, which skips the base, so T3l changes to "report" in both orders [design review]. T3p and T3r keep their result; their reason is now the C# binding (T3p: the `int` overload; T3r: `IComparable` is better than `object`). Update the test names and comments of these three rows. | Unit |
| T7n | RS1030 | The analyzer project builds with 0 warnings. The only RS1030 suppression is at the `GetSemanticModel` call, with a justification. | Build |
| T4 | R15 | All existing `ViewDisposalBypassAnalyzerTests` pass. | Unit |
| T5 | R16, D1, D2 | `dotnet test` for `Blazing.Mvvm.Tests` and `Blazing.Mvvm.Analyzers.Tests` on net10.0 and net11.0. This includes the #83 regression tests in `TransientViewModelDisposalTests`, the static-rendering tests that the removed guards wrapped, and the two `FetchDataTests` that fail today under xunit v3. | Unit |
| T5a | net11 validation | New test, net11.0 only: `EditContext.ValidateAsync()` reaches the `EditContextObservableValidatorHandler` handler and gives the same messages as `Validate()` on net10.0. | Unit |
| T6 | R13, D2 | Run the two CI `dotnet test` commands from `ci-cd.yml` exactly, in MTP mode with `--report-xunit-trx`. Four `.trx` files exist (2 projects x 2 frameworks), and none overwrote another. Also run a failing test once and check that the exit code is not 0. | Check |
| T6a | `ci-cd-test-run.ps1` | Run the new pass and fail patterns against the captured MTP output of T6 (a passing and a failing run). | Check |
| T7 | AC1, R9 | `dotnet build src/Blazing.Mvvm.slnx -c Release`: no warnings, no NU190x. This includes the analyzer test project, which turns off `TreatWarningsAsErrors` (xUnit1051). | Build |
| T8 | R5, R7, R17 | `dotnet pack` the two libraries. Inspect the `lib` folders (net10.0 and net11.0 only). Read the nuspec dependency groups: net10.0 at 10.0.16, net11.0 at 11.0.1 (R23). Compare the public types and members of the net10.0 assembly before and after with a reflection dump. | Check |
| T9 | R8 | The analyzer DLL references `Microsoft.CodeAnalysis` 5.0.0.0 (inspect the assembly references). | Check |
| T10 | R1 to R3, R6, AC4 | Build each sample solution in AC4. MAUI: build the Windows and Android frameworks (R28); CI builds iOS and Mac Catalyst for net11.0 (R36). | Build |
| T11 | Avalonia 12 | Start the Avalonia sample on net11.0-windows and see the Blazor view render, if the machine allows. | Runtime |
| T12 | R10, R11, R13, AC5 | actionlint on both workflows (Docker image `rhysd/actionlint`). | Lint |
| T12a | R12 | Local `docfx metadata docs/github-pages/docfx.json` and `docfx build` with DocFX 2.82.0 (tool path in the scratchpad, not a global install). Both succeed. | Check |
| T13 | AC7, R18, R19 | `git grep -nE "net8|net9|NET8|NET9|8\.0\.x|9\.0\.x|\.NET 8|\.NET 9|Net80|Net90"` outside `docs/archive` and `docs/specs` gives no stale hits. Each remaining hit has a reason. | Check |

| T14 | R20, R22 | Run both standalone samples with `dotnet run -f net11.0`. The DevServer deprecation line is not in the output. HTTP check: GET `/` and `/counter` return 200 with HTML. Browser check: `/` renders, navigation works, and a direct load of `/counter` (Sample.Wasm) and `/admin` after login (Security.Wasm) renders the page. | Runtime |
| T15 | R20 | Run both standalone samples with `dotnet run -f net10.0`. HTTP check: GET `/` and `/counter` return 200 with HTML. Browser check: `/` renders (DevServer). | Runtime |
| T16 | R21 | `git grep -n DevServer -- '*.csproj' '*.props'`: each hit is net10.0 only. `dotnet list package` for the two samples: DevServer only on net10.0, Gateway only on net11.0. `HybridSample.Blazor.Core` has no DevServer. Builds of all sample solutions in AC4 still pass. | Check |
| T17 | R40 | Browser run of Security.Wasm on net10.0 and net11.0: log in, sign out (through `/signout` and through `/signout/`), log in again: ends on `/secure`, signed in; log in on `/login` with no `returnUrl`: ends on `/secure`; an anonymous `/admin` still redirects once and returns to `/admin` after login. | Runtime |
| T18 | R41 | Analyzer test: an owning View's `public new async ValueTask DisposeAsync()` that calls `Dispose(true)`: no report; the same without the call: report. All existing analyzer tests keep their results with the corrected stub. | Unit |
| T19 | R42 | The gated non-blocking test passes; a variant where the click waits for the command does not pass (it blocks until the run timeout; shown once, not committed). | Unit |
| T20 | R44, R45 | `IntermediateInReferencedProjectSkippingBase_ReportsDiagnostic` reports; `BLAZMVVM0022.md` Known limits name the `dynamic` forms and the exact owning form. | Unit, Check |
| T21 | R46 | `DisposeAsync` on an owning View: the release and `DisposeAsyncCore` both throw: an `AggregateException` with the two original objects. | Unit |
| T22 | R48 | The shared-instance test of design 4c R48, on all three bases: fails with the old order, passes with the new one. | Unit |
| T23 | R51 | The R33 tests (T9f) pass without change after the dispatch moves into `TwoWayBindingHelper`. Public constructor: a change raised on another thread runs the callback inline on that thread, and a callback that throws does not throw to the raiser or stop later callbacks. | Unit |
| T24 | R43, R47, R49, R50 | Read check: the docs and remarks say what 4c says. | Check |
| T25 | R52, R53, R54 | Browser run of Security.Wasm on net10.0 and net11.0, clean sessions: `/login?returnUrl=https%3A%2F%2Fexample.org%2F`, `%2F%2Fexample.org`, `%2Fa%2F..%2F%2F%2Fexample.org`, `%2F.%2F%2F%2Fexample.org` and `%2F%5Cexample.org` (in-app navigation and full load), then log in: the first two end on `/secure`; the other three stay in the app, on a page with no route (their absolute URI is inside `BaseUri`). Full load of `/login?returnUrl=admin`: the URL keeps `returnUrl=admin`, and a login ends on `/admin`. Full load of `/login`: no `returnUrl` is added. Direct load of `/signout`, then click "Sign In Again" and log in within 5 seconds: stays on `/secure` for 10 seconds. The T17 steps still pass. | Runtime |
| T26 | R55 | The test has `Timeout = 10_000`; the blocking variant fails with a timeout (shown once, not committed). | Unit |
| T27 | R57 | Start the WPF and Avalonia samples on net10.0 and net11.0 from another working folder: the Introduction page shows its text. | Runtime |
| T28 | R56 | `git diff --check` and a read of the file. | Check |

The CI workflow and DocFX run on GitHub. Their run on GitHub is not possible from this machine. T12 and T12a are the local checks. Visual Studio Test Explorer with MTP is a manual check for the user.

## 7. Deviations found during implementation

| Item | Design said | Implemented | Reason |
| --- | --- | --- | --- |
| `.gitignore` | Add `TestResults/` | No change | The existing rule `[Tt]est[Rr]esult*/` already ignores `TestResults/` (`git check-ignore`). |
| net11.0 nuspec groups | net11.0 at 11.0.0 | net11.0 groups are shorter | .NET 11 moved `Microsoft.Extensions.*.Abstractions` into `Microsoft.NETCore.App`, so the SDK leaves them out. The remaining net11.0 dependencies are at 11.0.0. |
| Analyzer test references | `AnalyzerTestReferenceAssemblies` to Net100 | Also `CompilationEndAnalyzerVerifier.cs` and `MvvmNavLinkTypeSafetyAnalyzerTests` | They also used the net8.0 reference pack. `Net80` is renamed `Net100`, with EF Core 10.0.10. |
| EditContext tests | `#if` in each test | One private `ValidateAsync(EditContext)` helper holds the `#if` | An `async` test with the `#if` inside has no `await` on net10.0 (CS1998). |
| `FetchDataTests` | Find the cause | Cause in the test (proven) | `Services.AddScoped(_ => CreateInstance<FetchDataViewModel>(true))` returns the same cached instance to every scope. The two tests resolved the ViewModel before `Render`, so both the root scope and the component's scope tracked the same instance for disposal. xunit v3 calls only `DisposeAsync` on the test class, and that path disposes the root scope, which disposes the instance a second time (`FetchDataViewModel.Dispose(bool)` has no guard). Fix: read the ViewModel after `Render`. The markup and data assertions stay the same. The library does not change. |
| New ASP.NET Core 11 and SDK analyzers in samples | Not in the design | See next rows | The sample builds failed with `TreatWarningsAsErrors`. |
| BL0016 (JS interop not in try/catch) | — | `SuppressMessage` with a justification on `IJSObjectReferenceExtensions` in `Blazor.Common` and `Blazor.Lists` | Thin wrappers. The caller handles the exception. |
| BL0013 (subscribe to `AuthenticationStateChanged`) | — | `SuppressMessage` with a justification at four `Security.Wasm` sites | The sample reads the state once. |
| ASPDEPR011 (`UseWebAssemblyDebugging` obsolete) | — | `#if !NET11_0_OR_GREATER` in the WebApp `Program.cs` | net10.0 still needs the call. |
| WFO3002 (WinForms designer) | — | Designer fields moved to the end of `MainForm.Designer.cs` | No behavior change. |
| MVVMTK0045 (MAUI on net10.0-windows) | — | `[ObservableProperty]` on a `partial` property in `MainPageViewModel.cs` | The analyzer requires partial properties for WinRT. |
| Avalonia | Remove Tmds pin | Also removed `NoWarn NU1903`. Baksteen description "BlazorWebView for Avalonia 12." | The advisory that the `NoWarn` hid is gone. |
| AC4 AnalyzerTest | Builds | `NoWarn` for BLAZMVVM0003 and BLAZMVVM0011 in `Blazing.Mvvm.AnalyzerTest.csproj` | The sample README ("Buildability note") says the project suppresses these two diagnostics, because generated Razor `.g.cs` files emit them. The csproj did not, so the sample did not build at HEAD either [code review finding 3]. |
| BLAZMVVM0022 cycles | Not in the design | The recursion tracks the methods on the active path. A method already on the path does not count as reaching the base | With named arguments, two overloads that call each other made the lookup recurse without end [code review finding 1]. |
| BLAZMVVM0022 `ref` | Not in the design | The parameter that the argument maps to must accept a by-value argument | `Dispose(ref bool disposing)` does not apply to `base.Dispose(disposing: x)` in C# [code review finding 2]. |
| `FindCallTarget` signature | Count and name | The `ArgumentSyntax?` of the single argument, and a helper `AcceptsArgument` | One input carries the name and the `ref`/`in`/`out` keyword. Positional and no-argument behavior is the same. |
| R10 CodeQL | Build and test | Build only | `codeql.yml` was build-only before. CodeQL analyzes the build. R10 is reworded. |

## 8. Trade-offs and risks

- Removing `net8.0` and `net9.0` is a breaking change for consumers on those runtimes. They keep the 3.x packages. The version changes to 4.0 to show the break (spec A2).
- Roslyn 5.0.0 for the analyzer means the analyzer does not load in VS 2022 or SDK 9. This matches the new target frameworks.
- CodeQL documents C# up to 14 and .NET up to 10 [S]. The code uses no C# 15 feature, so the traced build stays the same. A future C# 15 feature can affect CodeQL extraction.
- The Avalonia 12 and MAUI 11 runtime behavior is checked only as T10 and T11 say.
- The library minimum is 10.0.16 for net10.0 and 11.0.1 for net11.0 (R23, a security fix), and the tests run on those versions. A consumer on an older 10.0.x or 11.0.0 must update ASP.NET Core to use the 4.0 package.
- `global.json` switches `dotnet test` to MTP for the whole repository, including the samples folders. A developer on an SDK older than 10 cannot run `dotnet test`. The target frameworks need SDK 10 or later in any case.
- `EditContext.Validate()` is obsolete in .NET 11. The library does not call it, but its consumers can get CS0618 when they move to net11.0.
- `TwoWayBindingHelper` discards the task that dispatches a change to the renderer. If `DispatchExceptionAsync` itself throws, for example after the renderer is disposed, that exception is not observed. This is rare and stops nothing, so it is a known limit (self-review of PR #85, Opus nit 5).
- T9 inspects the analyzer's Roslyn reference. CI builds with SDK 11 only. The self-review of PR #85 loaded the analyzer in the Roslyn 5.0.0 compiler twice: the Opus reviewer used the `Microsoft.Net.Compilers.Toolset` 5.0.0 package (the compiler of SDK 10.0.100) under the netcore and the net472 hosts, and the Fable reviewer built a net10.0 consumer with a temporary SDK 10.0.100 install: no CS9057 and no AD0001, and BLAZMVVM0022 reported as expected [T].
