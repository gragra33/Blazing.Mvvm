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

Rule for the libraries (R7): a package in the dependency graph of a library in `src/Libraries` keeps the minimum version per target framework in `src/Directory.Packages.props`. For `net10.0` that is the current minimum, 10.0.10. For `net11.0` it is `11.0.0`. `dotnet pack` writes pinned transitive packages into the nuspec, so `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.Logging` and the other `Microsoft.Extensions.*` packages in `src/Directory.Packages.props` also stay at 10.0.10 for net10.0 [review finding 2]. All other packages take the latest compatible version.

Three props files set the versions:

| File | Role |
| --- | --- |
| `src/Directory.Packages.props` | The library minimums (net10.0 10.0.10, net11.0 11.0.0) and every version that is the same for all projects. |
| `src/Tests/Directory.Packages.props` (new) | Imports the parent file. Raises the net10.0 group of `Microsoft.AspNetCore.Components.*` and `Microsoft.Extensions.*` to 10.0.15. bunit 2.15.2 for net10.0 needs 10.0.13 or later, and a lower pin gives NU1109 [T: review]. This is the same pattern as `samples/Directory.Packages.props`. |
| `samples/Directory.Packages.props` | Imports the `src` file. Raises the net10.0 group to 10.0.15 for the samples, as today. |

### Library dependencies (`src/Directory.Packages.props`)

| Package | net10.0 | net11.0 | Note |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.Components.Web | 10.0.10 | 11.0.0 | Minimum kept (R7). |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.10 | 11.0.0 | Now per framework. bunit 2.15.2 for net11 needs 11.0.0 [S: nuspec], and transitive pinning gives NU1109 if the pin is lower. |
| Microsoft.Extensions.Logging.Abstractions | 10.0.10 | 11.0.0 | Same. |
| Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging | 10.0.10 | 11.0.0 | In the library graph through `Components.Web`. |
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
| bunit, bunit.web.query | 2.7.2 | 2.15.2 | Has net10.0 and net11.0 groups [S]. For net10.0 it needs ASP.NET Core 10.0.13 or later, so the tests props file raises net10.0 to 10.0.15. Holding bunit at 2.11.3 (the newest that accepts 10.0.10) fails with `TypeLoadException` against AngleSharp 1.11.0 [T: review]. |
| AngleSharp | 1.5.2 | 1.11.0 | Transitive pin for bunit. bunit 2.15.2 was built against 1.10.1; 1.11.0 passes the tests [T: review]. |
| Moq.AutoMock | 4.0.2 | 4.0.3 | |
| Shouldly | 4.3.0 | 4.3.0 | Already latest stable. |
| System.Security.Cryptography.Pkcs | 9.0.23 | Latest that restores with no audit warning (11.0.0, else 10.0.15) | Keep the pin. Without it, 9.0.6 comes in transitively with NU1902/NU1903 [T]. |

Decision (the user's choice): xunit v3 on Microsoft.Testing.Platform (MTP).

- The test projects get `<OutputType>Exe</OutputType>` and reference `xunit.v3` 4.0.4.
- A new `global.json` at the repository root holds only `{ "test": { "runner": "Microsoft.Testing.Platform" } }`. It does not pin the SDK version. `dotnet test` on SDK 10 and later then runs the tests in MTP mode [S: https://xunit.net/docs/getting-started/v3/microsoft-testing-platform].
- The CI test step changes from `--logger "trx;LogFilePrefix=..."` to the MTP form: `dotnet test --project <csproj> --no-build --configuration Release --report-xunit-trx` [T: research, review]. Use the default file name. Each run writes `TestResults/<user>_<machine>_<timestamp>.trx`, so no file overwrites another (R13). A fixed `--report-xunit-trx-filename` makes both frameworks write the same name, so do not use it. The "Upload test results" glob `**/*.trx` stays the same.
- Add `TestResults/` to `.gitignore`.
- `ci-cd-test-run.ps1:217-218` matches `Passed!.*Failed:\s+0`. MTP prints `Test run summary: Passed!` and `failed: 0` on separate lines, so the pattern never matches [T: review]. Change the pass pattern to `Test run summary: Passed!` and the fail pattern to `Test run summary: Failed!`.
- Fix the xUnit1051 warnings in `Blazing.Mvvm.Analyzers.Tests` (`MvvmNavLinkTypeSafetyAnalyzerTests.cs:59`, `ViewDisposalBypassAnalyzerTests.cs:633,634,650,669,745`): pass `TestContext.Current.CancellationToken`.

Known regression to resolve (resolved, see section 7): `FetchDataTests` "ShouldShowTableWithData" (two tests) fail on both frameworks under xunit v3, also with bunit 2.7.2 [T: review]. The error is `ObjectDisposedException: The CancellationTokenSource has been disposed` at `FetchDataViewModel.cs:50`. The ViewModel is disposed twice: by `MvvmOwningComponentBase.DisposeAsyncCore` (its scope), and then by `BunitServiceProvider.DisposeAsync`. A likely cause is that xunit v3 calls `IAsyncDisposable.DisposeAsync` on the test class, where xunit v2 called only `Dispose`. This is not proven. The implementer finds the cause first. If the cause is in the library (two owners of one ViewModel), the implementer stops and reports, because that changes the scope. If the cause is in the test or the test ViewModel, the implementer fixes it there and records the cause here.

Rejected: `xunit.v3.mtp-off` with VSTest. It keeps the CI arguments, but the user chose MTP. Rejected: stay on xunit 2.9.3. The user asked for the latest major versions.

Analyzer tests compile their test code against `ReferenceAssemblies.Net.Net80` and ASP.NET Core 8.0.0 packages (`AnalyzerTestReferenceAssemblies.cs:7-14`). Move them to `Net.Net100` and ASP.NET Core 10.0.10, the lowest version that the library now supports. `Microsoft.CodeAnalysis.Analyzer.Testing` 1.1.4 has `Net100` [T: research].

### Samples and hybrid hosts

| Package | Old | New | Notes |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.Components.* (samples, `samples/Directory.Packages.props`) | net10 10.0.15 | net10 10.0.15, net11 11.0.0 | Remove the net8 and net9 groups. net11 uses the `src` value 11.0.0, which is the latest. |
| Microsoft.Maui.Controls, Microsoft.AspNetCore.Components.WebView.Maui | 10.0.0 | net10 10.0.130, net11 11.0.10 | 11.0.10 has net11 assets only [S]. |
| Microsoft.AspNetCore.Components.WebView.Wpf, .WindowsForms | 10.0.0 | net10 10.0.130, net11 11.0.10 | Same [S] [T]. |
| Microsoft.AspNetCore.Components.WebView | 10.0.0 | net10 10.0.15, net11 11.0.0 | |
| Microsoft.Extensions.Logging.Debug, Microsoft.Extensions.Hosting, Microsoft.Extensions.Hosting.Abstractions | 10.0.10 | net10 10.0.15, net11 11.0.0 | `src` props: net10 10.0.10, net11 11.0.0. `samples` props: net10 group raised to 10.0.15. `Hosting` 10.0.15 needs `Hosting.Abstractions` 10.0.15 or later, so both move together [review finding 2]. |
| Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Logging | 10.0.10 | net10 10.0.15, net11 11.0.0 | Same split: 10.0.10 in `src` (library graph), 10.0.15 in the `samples` net10 group, as today. |
| Microsoft.AspNetCore.WebUtilities, WebAssembly.*, Components.Authorization | net10 10.0.10 or 10.0.15 | net10 unchanged, net11 11.0.0 | |
| Microsoft.EntityFrameworkCore.InMemory | 9.0.0 | net10 10.0.15, net11 11.0.0 | 11.0.0 has net11 assets only [T]. |
| Avalonia, .Desktop, .Markup.Xaml.Loader, .Themes.Fluent, .Themes.Simple | 11.2.0 | 12.2.1 | See the decision below. |
| Avalonia.Diagnostics | 11.2.0 | **removed** | No 12.x. The sample does not call `AttachDevTools` [C]. |
| Avalonia.ReactiveUI | 11.2.0 | **removed** | No 12.x. The sample uses no ReactiveUI code. It used only `DynamicData` `AddRange`, which comes in transitively [T]. |
| Tmds.DBus.Protocol | 0.21.3 | **removed** | Avalonia 12.2.1 depends on 0.94.1, which has no audit warning [T]. The pin is not necessary. |
| Refit | 7.2.22 | 17.1.0 | Add `Refit.Reflection` 17.1.0 to the four hosts that call `RestService.For<T>` [T]. |
| Markdig | 0.37.0 | 1.6.0 | `Markdown.ToHtml` is unchanged [T]. |
| Nito.AsyncEx.Coordination | 1.0.2 | 5.1.2 | `AsyncLock` has no breaking change [S] [T]. |
| Microsoft.SourceLink.GitHub | 10.0.303 | 11.0.100 | Needs SDK 10 or later [T]. |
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

## 4. BLAZMVVM0022 named arguments (R14, R15)

### Problem

`ViewDisposalBypassAnalyzer.FindCallTarget` (`ViewDisposalBypassAnalyzer.cs:268-299`) selects an overload by argument count. It also takes a single argument to be the `bool` at `Parameters[0]` (line 278). C# binds a named argument by parameter name. Repro from the #83 review:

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

`base.Dispose(disposing: disposing)` binds to `A.Dispose(bool, int)`. The analyzer follows `A.Dispose(bool ignored)` and reports a false positive. When the two bodies in `A` change places, the analyzer misses a true positive.

### Change

`SyntaxCallsBaseDisposal` admits calls with 0 or 1 argument only (lines 242-248). So the change handles one optional argument name.

- `SyntaxCallsBaseDisposal` passes the name of the single argument (`ArgumentSyntax.NameColon?.Name.Identifier.ValueText`, or `null` for a positional argument or no argument) to `FindCallTarget`, together with the count.
- `FindCallTarget` applies one more rule to each candidate: when the argument has a name, the candidate must have a parameter with that name. Otherwise the candidate does not apply, and the lookup continues, as before, to the next candidate and then to the base class.
- The required-parameter check (line 279, `Parameters.Skip(argumentCount)`) becomes: every parameter that no argument maps to is optional or `params`. For a named argument that maps to parameter `k`, that is every parameter except `k`. Example: `Dispose(bool disposing, bool force = false)` does not apply to `base.Dispose(force: x)`, as in C#.
- The candidate keeps the rule that `Parameters[0]` is `bool` for a one-argument call. It does not check the type of the named parameter. Reason: `IsBaseDisposalCall` (lines 184-186) uses the same rule for the role of `Dispose(bool)`. A type check on the named parameter makes a case worse than today: `Dispose(bool disposing = true, int unused = 0)` called as `base.Dispose(unused: 1)` binds with `disposing` true, and a check on `unused` drops the candidate and gives a false report [review finding 12].
- The `false` check moves to the argument that maps to parameter 0 of the found target:
  - The argument is positional, or its name is the name of parameter 0: the existing literal-`false` check applies to it.
  - The argument maps to another parameter: parameter 0 takes its default value, so `DefaultsDisposingToFalse(target)` applies, as for a call without arguments.
  This also closes a miss that exists today: `base.Dispose(force: x)` on `Dispose(bool disposing = false, bool force = false)` skips the managed cleanup.
- The rest stays the same: search from the most derived class, prefer a candidate that takes exactly the written arguments over one that uses optional parameters, and apply the existing private-access rule.
- The operation-based path (`IsBaseDisposalCall`) already uses `invocation.TargetMethod`, which the compiler binds. It does not change.
- Update the XML comments on `SyntaxCallsBaseDisposal` and `FindCallTarget` to describe the name matching and the known limit below.

Known limit (not fixed): C# does not include an `override` in the candidate set, but `FindCallTarget` does. So with `override Dispose(bool)` and `Dispose(bool, int = 0)` in one class, C# binds a one-argument call to the optional overload and the analyzer follows the override. This is the same as today, with or without names [review finding 14]. The lookup copies the C# rules only for the cases above.

Decision: match names in the existing syntactic lookup. Rejected: get a semantic model for the other syntax tree. Analyzers must not call `Compilation.GetSemanticModel` (RS1030), and the analyzer reads that method only through its syntax.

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
| T4 | R15 | All existing `ViewDisposalBypassAnalyzerTests` pass. | Unit |
| T5 | R16, D1, D2 | `dotnet test` for `Blazing.Mvvm.Tests` and `Blazing.Mvvm.Analyzers.Tests` on net10.0 and net11.0. This includes the #83 regression tests in `TransientViewModelDisposalTests`, the static-rendering tests that the removed guards wrapped, and the two `FetchDataTests` that fail today under xunit v3. | Unit |
| T5a | net11 validation | New test, net11.0 only: `EditContext.ValidateAsync()` reaches the `EditContextObservableValidatorHandler` handler and gives the same messages as `Validate()` on net10.0. | Unit |
| T6 | R13, D2 | Run the two CI `dotnet test` commands from `ci-cd.yml` exactly, in MTP mode with `--report-xunit-trx`. Four `.trx` files exist (2 projects x 2 frameworks), and none overwrote another. Also run a failing test once and check that the exit code is not 0. | Check |
| T6a | `ci-cd-test-run.ps1` | Run the new pass and fail patterns against the captured MTP output of T6 (a passing and a failing run). | Check |
| T7 | AC1, R9 | `dotnet build src/Blazing.Mvvm.slnx -c Release`: no warnings, no NU190x. This includes the analyzer test project, which turns off `TreatWarningsAsErrors` (xUnit1051). | Build |
| T8 | R5, R7, R17 | `dotnet pack` the two libraries. Inspect the `lib` folders (net10.0 and net11.0 only). Read the nuspec dependency groups: net10.0 at 10.0.10, net11.0 at 11.0.0. Compare the public types and members of the net10.0 assembly before and after with a reflection dump. | Check |
| T9 | R8 | The analyzer DLL references `Microsoft.CodeAnalysis` 5.0.0.0 (inspect the assembly references). | Check |
| T10 | R1 to R3, R6, AC4 | Build each sample solution in AC4. MAUI: build the Windows framework only. | Build |
| T11 | Avalonia 12 | Start the Avalonia sample on net11.0-windows and see the Blazor view render, if the machine allows. | Runtime |
| T12 | R10, R11, R13, AC5 | actionlint on both workflows (Docker image `rhysd/actionlint`). | Lint |
| T12a | R12 | Local `docfx metadata docs/github-pages/docfx.json` and `docfx build` with DocFX 2.82.0 (tool path in the scratchpad, not a global install). Both succeed. | Check |
| T13 | AC7, R18, R19 | `git grep -nE "net8|net9|NET8|NET9|8\.0\.x|9\.0\.x|\.NET 8|\.NET 9|Net80|Net90"` outside `docs/archive` and `docs/specs` gives no stale hits. Each remaining hit has a reason. | Check |

| T14 | R20, R22 | Run both standalone samples with `dotnet run -f net11.0`. The DevServer deprecation line is not in the output. HTTP check: GET `/` and `/counter` return 200 with HTML. Browser check: `/` renders, navigation works, and a direct load of `/counter` (Sample.Wasm) and `/admin` after login (Security.Wasm) renders the page. | Runtime |
| T15 | R20 | Run both standalone samples with `dotnet run -f net10.0`. HTTP check: GET `/` and `/counter` return 200 with HTML. Browser check: `/` renders (DevServer). | Runtime |
| T16 | R21 | `git grep -n DevServer -- '*.csproj' '*.props'`: each hit is net10.0 only. `dotnet list package` for the two samples: DevServer only on net10.0, Gateway only on net11.0. `HybridSample.Blazor.Core` has no DevServer. Builds of all sample solutions in AC4 still pass. | Check |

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
- The tests run on ASP.NET Core 10.0.15 for net10.0, not on the 10.0.10 minimum that the package declares. bunit 2.15.2 requires it. A consumer on 10.0.10 to 10.0.12 runs code that the tests did not run on that exact patch.
- `global.json` switches `dotnet test` to MTP for the whole repository, including the samples folders. A developer on an SDK older than 10 cannot run `dotnet test`. The target frameworks need SDK 10 or later in any case.
- `EditContext.Validate()` is obsolete in .NET 11. The library does not call it, but its consumers can get CS0618 when they move to net11.0.
- T9 inspects the analyzer's Roslyn reference. No check loads the analyzer in an SDK 10 compiler, because only SDK 11 is installed and CI builds with SDK 11.
