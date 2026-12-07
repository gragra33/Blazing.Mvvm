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
- **R15.** The existing BLAZMVVM0022 tests stay green.

### Standalone WebAssembly host (added on the user's request)

- **R20.** On `net11.0`, the standalone WebAssembly samples (`Blazing.Mvvm.Sample.Wasm`, `Blazing.Mvvm.Security.Wasm`) run on `Microsoft.AspNetCore.Components.Gateway` in place of the deprecated `Microsoft.AspNetCore.Components.WebAssembly.DevServer`. On `net10.0` they keep DevServer, because Gateway supports .NET 11 or later only.
- **R21.** No project references DevServer for `net11.0`. `HybridSample.Blazor.Core` is a class library and references neither DevServer nor Gateway.
- **R22.** On `net11.0`, a direct request to a client route (for example `/counter` or `/admin`) still loads the app, as it does with DevServer.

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
- **A3.** The MAUI Android, iOS and Mac Catalyst builds are not checked on this machine. The CI workflow does not build the samples.
- **A4.** The runtime behavior of the Avalonia sample with Avalonia 12 is checked only by a build and, if possible, a manual start.
