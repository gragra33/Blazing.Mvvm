# Spec: .NET 11 upgrade, package and CI updates

## Background

.NET 11 (STS) was released on 10 November 2026. .NET 8 and .NET 9 reached end of support on the same day. .NET 10 (LTS) and .NET 11 both have support until 14 November 2028 ([.NET support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)).

The user asked for these changes:

- Upgrade the project to .NET 11.
- Update the NuGet packages to the latest versions, including new major versions, after a check for compatibility problems.
- Update the CI/CD workflows to the latest versions.
- Fix issue [#83](https://github.com/gragra33/Blazing.Mvvm/issues/83) if it is not fixed.

Issue #83 has three parts:

1. The main report: a released ViewModel received `OnAfterRender` and `OnAfterRenderAsync`. Commit 029c56a fixed it. `MvvmComponentBase.cs:305-323`, `MvvmLayoutComponentBase.cs:296-310` and `MvvmOwningComponentBase.cs:96-114` have the `IsReleased` guard.
2. The first follow-up comment (four nit picks). Commits 029c56a, ff162c4 and a1744a0 fixed them.
3. The second follow-up comment: BLAZMVVM0022 ignores named arguments when it follows a call into an intermediate class. This part is open.

## Decisions from the user

- Target frameworks: `net10.0` and `net11.0`. Remove `net8.0` and `net9.0`.
- Packages: the latest stable version, including new major versions. Keep an older version only where a compatibility problem exists, and record the reason.
- Fix the open #83 follow-up in this change.
- No ADR folder. The decisions stay in `design.md`.

## Requirements

### Target frameworks

- **R1.** Each project that targets `net8.0;net9.0;net10.0` targets `net10.0;net11.0`. Each project that targets `net8.0-windows;net9.0-windows;net10.0-windows` targets `net10.0-windows;net11.0-windows`.
- **R2.** The MAUI samples target the `net10.0-*` and `net11.0-*` platform frameworks in place of `net9.0-*` and `net10.0-*`.
- **R3.** The single-target sample `Blazing.Mvvm.AnalyzerTest` targets `net11.0`.
- **R4.** The analyzer project stays on `netstandard2.0`. Roslyn loads analyzers only from `netstandard2.0` assemblies.
- **R5.** The NuGet packages `Blazing.Mvvm` and `Blazing.Mvvm.Base` contain `lib/net10.0` and `lib/net11.0`, and no other `lib` folder.

### Packages

- **R6.** Each package in `src/Directory.Packages.props` and `samples/Directory.Packages.props` uses the latest stable version that is compatible with the project that uses it. `design.md` lists each package that stays on an older version, with the reason.
- **R7.** The libraries keep their minimum dependency versions for each target framework, so that the package does not force consumers onto a newer ASP.NET Core patch. For `net11.0` the minimum is `11.0.0`.
- **R8.** The analyzer loads in every .NET 10 SDK band (10.0.1xx and later) and in the .NET 11 SDK.
- **R9.** `dotnet restore` reports no NuGet audit warning (NU1901 to NU1904) for any project in `src/Blazing.Mvvm.slnx`.

### CI/CD

- **R10.** The workflows `ci-cd.yml` and `codeql.yml` install the .NET 10 and .NET 11 SDKs and build both target frameworks. `ci-cd.yml` also tests both target frameworks. `codeql.yml` stays build-only, as before, because CodeQL analyzes the build.
- **R11.** Each GitHub Action uses its latest major version.
- **R12.** The docs job uses the latest DocFX version that supports .NET 11.
- **R13.** The test step writes one `.trx` file for each test project and target framework, so the "Upload test results" step still finds `*.trx` files.
- **R13.1.** `dotnet test` runs on Microsoft.Testing.Platform (the user's choice), through a `global.json` at the repository root.

### Issue #83 follow-up (BLAZMVVM0022)

- **R14.** When a call in an intermediate class uses named arguments, BLAZMVVM0022 follows the overload that C# binds the call to.
  - **R14.1.** No report when the bound overload calls the base disposal. Example: `base.Dispose(disposing: disposing)` binds to `Dispose(bool disposing, int unused = 0)`, which calls the base.
  - **R14.2.** A report when the bound overload skips the base disposal.
- **R14.3.** For a call in a method of an intermediate class, BLAZMVVM0022 follows the overload that C# binds the call to, for every C# overload rule (argument names, types, `ref` kinds, `params`, generics, accessibility, overrides). Source: Copilot review and full code review on PR #85. The user chose exact binding (design section 4).
- **R14.4.** A `false` that reaches the `disposing` parameter of the MVVM base `Dispose(bool)` skips the managed cleanup, also when an intermediate method forwards it. An intermediate method that does not forward its `disposing` parameter, and calls the base with `true`, reaches the cleanup whatever value it receives.
- **R14.5.** BLAZMVVM0022 gives no false report for code that a View or its base classes would realistically contain (design section 4, test rows T8a and T8b). Shapes that Views do not contain are known limits (design section 4). The user chose this bar after a check for over-engineering.
- **R15.** The existing BLAZMVVM0022 tests stay green.

### Standalone WebAssembly host (added on the user's request)

- **R20.** On `net11.0`, the standalone WebAssembly samples (`Blazing.Mvvm.Sample.Wasm`, `Blazing.Mvvm.Security.Wasm`) run on `Microsoft.AspNetCore.Components.Gateway` in place of the deprecated `Microsoft.AspNetCore.Components.WebAssembly.DevServer`. On `net10.0` they keep DevServer, because Gateway supports .NET 11 or later only.
- **R21.** No project references DevServer for `net11.0`. `HybridSample.Blazor.Core` is a class library and references neither DevServer nor Gateway.
- **R22.** On `net11.0`, a direct request to a client route (for example `/counter` or `/admin`) still loads the app, as it does with DevServer.

### Maintainer review of PR #85 (2026-12-11, fixed in this branch on the user's request)

The user decided: fix every item of the review in this branch, so that the fixes reach `develop` before #84 releases `develop` to `master`.

- **R23.** `dotnet restore` reports no NU1901 to NU1904, also for GHSA-rqwp-67g9-2w53 (`Microsoft.Extensions.Validation` before 10.0.16). The library minimum for `net10.0` becomes 10.0.16, and for `net11.0` 11.0.1. This replaces the minimum versions in R7 (the user's choice: consumers get the security fix).
- **R24.** The WPF hybrid sample starts and shows the Blazor content on both frameworks.
- **R25.** The WebApp sample becomes interactive (`/_framework/blazor.web.js` returns 200, a counter click works).
- **R26.** The AnalyzerTest sample has no BL0012 warning, and the README lists only diagnostics that the sample emits.
- **R27.** The Avalonia samples build without MSB3277 warnings, or the design records why the warnings stay.
- **R28.** The MAUI samples build for Android, or the docs say that Android, iOS and Mac Catalyst are not checked.
- **R29.** `MvvmOwningComponentBase.DisposeAsync` keeps every exception: one is rethrown as it is, several in an `AggregateException`, as in the other two bases. A direct `Dispose()` also keeps both exceptions when the release of the subscriptions and the scope disposal both throw (Copilot review, second round).
- **R30.** `MvvmOwningComponentBase` releases the ViewModel it subscribed to (not the `ViewModel` getter), and releases the View's subscriptions before it disposes the scope and the ViewModel.
- **R31.** A ViewModel that is an `ObservableRecipient` and is shared by more than one View stays active until the last of those Views is disposed.
- **R32.** An exception in `OnDeactivated` does not stop the release of the two-way binding helper.
- **R33.** A two-way binding callback runs on the renderer's dispatcher, also when the ViewModel raises `PropertyChanged` on another thread, and an exception in the callback reaches the renderer instead of being ignored.
- **R34.** The Security.Wasm sample redirects once to the login page, returns to the requested page after login, and shows no debug text.
- **R35.** `AsyncRelayCommandComponentTests.WhenCommandExecutes_ThenUIUpdatesAreNonBlocking` has no race.
- **R36.** CI builds the web samples on Linux, and the WPF, WinForms, Avalonia and MAUI (Windows) samples on `windows-latest`, for both frameworks. CI also builds the MAUI samples for Android on both frameworks, and for iOS and Mac Catalyst on .NET 11.0 only (the user's choice, 2026-12-12).
- **R37.** BLAZMVVM0022 has tests for: a non-literal `false` (`const`, `!true`, `default`) in an intermediate, a generic intermediate, a View split across files, `return base.DisposeAsync()`, and the scope decision below.
- **R38.** BLAZMVVM0022 does not report an override of `Dispose(bool)` or `DisposeAsyncCore` that skips the base (the user's choice: out of scope). A test and the analyzer docs say so.
- **R39.** Issue #83 closes when the change reaches `master`: a commit message has `Fixes #83`.

Second maintainer review of PR #85 (2026-12-12, at `48ad9ca`):

- **R40.** Security.Wasm: `LoginViewModel` ignores a `returnUrl` that points to `login` or `signout`, also with a trailing `/`. Without a usable `returnUrl`, a login goes to `/secure`. After a sign-out, a new login ends on `/secure`, signed in (the user's choice: no change in `MainLayoutViewModel`).
- **R41.** The analyzer test stub for `MvvmOwningComponentBase` matches the shipped API: it overrides `Dispose(bool)` and `DisposeAsyncCore` of the real ASP.NET Core `OwningComponentBase`, which the analyzer tests compile against. An owning View's own `DisposeAsync` that calls `Dispose(true)` gets no report.
- **R42.** `WhenCommandExecutes_ThenUIUpdatesAreNonBlocking` fails when the click blocks until the command completes: the command waits on a gate, and the test checks that the command still runs after the click, then releases the gate and checks the result.
- **R43.** `parameter-resolution.md` and the PR description say that changes raised quickly on other threads can merge, so a parent can get only the last value.
- **R44.** `BLAZMVVM0022.md` Known limits: a `dynamic` call counts by its name, also `((dynamic)this).Dispose()` in the View's own `Dispose` and a call that passes `false`. The owning-base limit names only `((IDisposable)this).Dispose()`, says that `Dispose(true)` and `base.DisposeAsync()` count, and says that the MVVM cleanup runs (the user's choice: docs only, no analyzer change).
- **R45.** `IntermediateInReferencedProject_NoDiagnostic` has a report pair that differs only by the removed base call.
- **R46.** A test covers `MvvmOwningComponentBase.DisposeAsync` when the release and `DisposeAsyncCore` both throw: an `AggregateException` with the two original exceptions.
- **R47.** The remarks of `MvvmOwningComponentBase.DisposeAsyncCore` tell a derived View to do cleanup that needs the scope before it calls `base.DisposeAsyncCore()`.
- **R48.** In the three bases, `OnInitialized` sets the subscribed-ViewModel field only after the subscription and `ViewModelViews.Add` succeed. When the subscription throws, the disposal of that View does not deactivate a ViewModel that another View still shows.
- **R49.** `ViewModelViews.Remove` keeps `IsActive = false` under its lock, because a deactivation after the lock lets a new View of the same ViewModel end inactive or unregistered from the messenger (design 4c). Its remarks say that `OnDeactivated` and its messenger calls run under a lock for that ViewModel, so a handler must not wait for another View of the same ViewModel.
- **R50.** The `ViewModelViews` remarks say that the last View also deactivates a ViewModel that application code activated itself.
- **R51.** The dispatch to the renderer for two-way binding (`DispatchToRendererAsync`) is in one place, not in each base. Its behavior does not change.

Third maintainer review of PR #85 (2026-12-12, at `320716c`):

- **R52.** Security.Wasm: a login goes only to a page inside the app. `LoginViewModel` resolves `ReturnUrl` with `NavigationManager.ToAbsoluteUri` and uses it only when the result starts with `NavigationManager.BaseUri`; otherwise it uses `secure`. The `login` and `signout` check of R40 runs on the base-relative path. The login navigates to the resolved absolute URL. An absolute URL (`https://example.org/`), a protocol-relative URL (`//example.org`) end on `/secure`; every other value, such as a path that resolves to `///example.org`, stays in the app.
- **R53.** Security.Wasm: `MainLayoutViewModel` does not redirect while the current page is `login` or `signout`, so a full load of `/login?returnUrl=admin` keeps `admin`, and a login then ends on `/admin` (the user's choice).
- **R54.** Security.Wasm: after a direct load of `/signout` and a login within the countdown, the countdown does not move the user. `SignOutViewModel` does not start the countdown when it is disposed, and stops it on disposal.
- **R55.** `WhenCommandExecutes_ThenUIUpdatesAreNonBlocking` has a timeout of 10 seconds, so a blocking click fails the test instead of stopping the run.
- **R56.** `TwoWayBindingHelper.cs` has no double blank line.
- **R57.** The WPF and Avalonia hybrid samples find their `Assets/docs` files when they start from another folder: `FilesService.InstallationPath` is `AppContext.BaseDirectory`, as in the MAUI sample.

### Behavior that must not change

- **R16.** All existing tests pass on `net10.0` and `net11.0`, including the #83 regression tests in `TransientViewModelDisposalTests`.
- **R17.** The public API of `Blazing.Mvvm` and `Blazing.Mvvm.Base` does not change.

### Docs

- **R18.** The docs that list the supported .NET versions name .NET 10 and .NET 11 only. This includes the badges in `docs/github-pages/index.md`, `sample-projects.md` and `running-different-net-versions.md`.
- **R19.** The docs that describe behavior that applies only to .NET 8 are updated, because the library no longer targets .NET 8.

## Derived requirements

- **D1.** The C# code that `#if NET9_0_OR_GREATER` or `#if NET10_0_OR_GREATER` guards always compiles now. Remove these guards and the dead `#else` branches. Change the `#if NET10_0` test guards so that they also apply to `net11.0`.
- **D2.** The test projects run under the test framework version that supports `net11.0` with `dotnet test` on SDK 11.

## Acceptance criteria

- **AC1.** `dotnet build src/Blazing.Mvvm.slnx -c Release` succeeds with no warnings (the repository sets `TreatWarningsAsErrors`).
- **AC2.** `dotnet test` passes for both test projects on `net10.0` and `net11.0` in Microsoft.Testing.Platform mode, and writes four `.trx` files with the CI arguments.
- **AC3.** `dotnet pack` gives packages with `lib/net10.0` and `lib/net11.0` only (R5).
- **AC4.** Each sample solution that this machine can build compiles: Server, Wasm, WebApp, Security.Wasm, SubpathHosting, AnalyzerTest, and the WPF, WinForms and Avalonia hybrid samples. The MAUI samples compile at least for the Windows platform framework.
- **AC4a.** On `net11.0` the two standalone WebAssembly samples run on Gateway with no DevServer deprecation line, and serve `/` and a client route with status 200. On `net10.0` they run on DevServer. No project references DevServer for `net11.0` (R20 to R22, design T14 to T16).
- **AC5.** actionlint reports no errors for `ci-cd.yml` and `codeql.yml`.
- **AC6.** The new BLAZMVVM0022 tests for R14.1 and R14.2 fail before the analyzer fix and pass after it.
- **AC7.** No `net8.0` or `net9.0` reference stays in the projects, props files, workflows or current docs. `docs/archive` is out of scope.

## Process obligations

- Do not commit, push or open a pull request unless the user asks.
- Use the models and efforts in the orchestrator roster for each role.

## Assumptions

- **A1.** `setup-dotnet` with `11.0.x` resolves to the .NET 11 GA SDK.
- **A2.** Removing `net8.0` and `net9.0` is a breaking change for consumers on those versions. The user chose version 4.0, so `src/version.json` changes from 3.3 to 4.0.
- **A3.** The MAUI iOS and Mac Catalyst builds are not checked on this machine. CI builds them for .NET 11.0 only (R36), and does not run them. The .NET 10.0 iOS and Mac Catalyst builds are not checked.
- **A4.** The runtime behavior of the Avalonia sample with Avalonia 12 is checked only by a build and, if possible, a manual start.
