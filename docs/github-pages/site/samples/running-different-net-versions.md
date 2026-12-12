# Running Sample Projects with Different .NET Target Frameworks

This document explains how to run the sample projects targeting different versions of .NET (10.0 and 11.0).

## Table of Contents

1. [Available Target Frameworks](#available-target-frameworks)
2. [How to Select Framework Versions](#how-to-select-framework-versions)
   - [Method 1: Using Visual Studio](#method-1-using-visual-studio)
   - [Method 2: Using .NET CLI (Alternative Method)](#method-2-using-net-cli-alternative-method)
3. [Running Different Project Types](#running-different-project-types)
   - [Blazor Web Applications](#blazor-web-applications)
   - [Desktop Hybrid Applications](#desktop-hybrid-applications)
   - [MAUI Cross-Platform Applications](#maui-cross-platform-applications)
4. [Understanding Multi-Targeted Projects](#understanding-multi-targeted-projects)
5. [Visual Studio UI Guide](#visual-studio-ui-guide)
6. [Prerequisites](#prerequisites)
7. [Common Issues and Solutions](#common-issues-and-solutions)
8. [Package Versioning](#package-versioning)
9. [Testing and Validation](#testing-and-validation)

## Available Target Frameworks

The sample projects in this solution support multi-targeting across the following frameworks:

### Core Library Projects
- **Blazing.Mvvm**: `net10.0`, `net11.0`
- **Blazing.Mvvm.Base**: `net10.0`, `net11.0`

### Blazor Web Sample Projects
- **Blazing.Mvvm.Sample.Wasm** (WebAssembly): `net10.0`, `net11.0`
- **Blazing.Mvvm.Sample.Server** (Server-side): `net10.0`, `net11.0`
- **Blazing.Mvvm.Sample.WebApp** (Blazor Web App): `net10.0`, `net11.0`
- **Blazing.SubpathHosting.Server** (Subpath Hosting): `net10.0`, `net11.0`

### Desktop Hybrid Sample Projects
- **HybridSample.Wpf** (WPF + Blazor): `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`
- **HybridSample.Avalonia** (Avalonia + Blazor): `net10.0-windows`, `net11.0-windows`
- **HybridSample.WinForms** (WinForms + Blazor): `net10.0-windows`, `net11.0-windows`

#### Supporting Libraries for Desktop Hybrid
- **HybridSample.Core**: `net10.0`, `net11.0`
- **HybridSample.Blazor.Core**: `net10.0`, `net11.0`
- **Blazing.Common**: `net10.0`, `net11.0`
- **Blazing.Lists**: `net10.0`, `net11.0`
- **Blazing.Tabs**: `net10.0`, `net11.0`
- **Baksteen.Avalonia.Blazor**: `net10.0-windows`, `net11.0-windows`

### MAUI Cross-Platform Sample Projects
- **Blazing.Mvvm.Sample.HybridMaui**: Multiple targets including:
  - **.NET 10.0**: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, `net10.0-windows10.0.19041.0`
  - **.NET 11.0**: `net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`, `net11.0-windows10.0.19041.0`
- **HybridSample.MAUI**: Multi-platform hybrid sample including:
  - **.NET 10.0**: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, `net10.0-windows10.0.19041.0`
  - **.NET 11.0**: `net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`, `net11.0-windows10.0.19041.0`

## How to Select Framework Versions

### Method 1: Using Visual Studio

#### **Start With Debugging Dropdown Button**

**ALL projects in this solution are multi-targeted** and build for multiple frameworks simultaneously. To **select which specific framework to run**:

1. **Right-click on the project** you want to run in Solution Explorer
2. **Select "Set as Startup Project"**
3. **Look for the Start With Debugging Dropdown Run Button** (green solid) in the **Visual Studio toolbar**:
   - **Location**: Next to the Start Without Debugging Run (green hollow) button
4. **Select your desired target framework/platform from the dropdown**
5. **Press F5 or click the Run button**

#### **Editing Target Framework Lists**

To **modify which frameworks a project builds for**:

1. **Right-click on the project** -> **Properties** -> **Application** tab
2. **Look for "Target frameworks" field** (plural) - you can edit the semicolon-separated list here
3. **Or manually edit the .csproj file** and modify the `<TargetFrameworks>` property
4. **Reload the project** after making changes

### Method 2: Using .NET CLI (Alternative Method)

You can specify the exact target framework when building or running projects using the `-f` or `--framework` parameter:

```bash
# Build for specific framework
dotnet build -f <target-framework>

# Run for specific framework
dotnet run -f <target-framework>
```

**Common Framework Identifiers:**
- **Standard .NET**: `net10.0`, `net11.0`
- **Windows-specific**: `net10.0-windows`, `net11.0-windows`
- **Android**: `net10.0-android`, `net11.0-android`
- **iOS**: `net10.0-ios`, `net11.0-ios`
- **macOS**: `net10.0-maccatalyst`, `net11.0-maccatalyst`
- **Windows (MAUI)**: `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`

## Running Different Project Types

### Blazor Web Applications

Blazor web applications are the easiest to run and test across different .NET versions.

#### **WebAssembly (Client-side Blazor)**

**Project**: `Blazing.Mvvm.Sample.Wasm`
**Target Frameworks**: `net10.0`, `net11.0`

##### Visual Studio:
1. Set `Blazing.Mvvm.Sample.Wasm` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0` or `net11.0`
3. Press F5 to run

##### CLI:
```bash
cd samples/Blazing.Mvvm.Sample.Wasm

# Run .NET 10.0
dotnet run -f net10.0

# Run .NET 11.0
dotnet run -f net11.0
```

#### **Server-side Blazor**

**Project**: `Blazing.Mvvm.Sample.Server`
**Target Frameworks**: `net10.0`, `net11.0`

##### Visual Studio:
1. Set `Blazing.Mvvm.Sample.Server` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0` or `net11.0`
3. Press F5 to run

##### CLI:
```bash
cd samples/Blazing.Mvvm.Sample.Server

# Run .NET 10.0
dotnet run -f net10.0

# Run .NET 11.0
dotnet run -f net11.0
```

#### **Blazor Web App**

**Project**: `Blazing.Mvvm.Sample.WebApp`
**Target Frameworks**: `net10.0`, `net11.0`

##### Visual Studio:
1. Set `Blazing.Mvvm.Sample.WebApp` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0` or `net11.0`
3. Press F5 to run

##### CLI:
```bash
cd samples/Blazing.Mvvm.Sample.WebApp/Blazing.Mvvm.Sample.WebApp

# Run .NET 10.0
dotnet run -f net10.0

# Run .NET 11.0
dotnet run -f net11.0
```

#### **Subpath Hosting Server**

**Project**: `Blazing.SubpathHosting.Server`
**Target Frameworks**: `net10.0`, `net11.0`

##### Visual Studio:
1. Set `Blazing.SubpathHosting.Server` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0` or `net11.0`
3. Press F5 to run

##### CLI:
```bash
cd samples/Blazing.SubpathHosting.Server

# Run .NET 10.0
dotnet run -f net10.0

# Run .NET 11.0
dotnet run -f net11.0
```

### Desktop Hybrid Applications

Desktop hybrid applications combine native desktop UI frameworks (WPF/Avalonia/WinForms) with Blazor components using WebView.

#### **WPF + Blazor Hybrid**

**Project**: `HybridSample.Wpf`
**Target Frameworks**: `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`

The WPF WebView2 control needs the Windows SDK projection, so the WPF sample targets Windows 10.0.19041.0.

##### Visual Studio:
1. Set `HybridSample.Wpf` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0-windows10.0.19041.0` or `net11.0-windows10.0.19041.0`
3. Press F5 to run

##### CLI:
```bash
cd samples/HybridSamples/HybridSample.Wpf

# Run .NET 10.0 on Windows
dotnet run -f net10.0-windows10.0.19041.0

# Run .NET 11.0 on Windows
dotnet run -f net11.0-windows10.0.19041.0
```

#### **Avalonia + Blazor Hybrid**

**Project**: `HybridSample.Avalonia`
**Target Frameworks**: `net10.0-windows`, `net11.0-windows`

##### Visual Studio:
1. Set `HybridSample.Avalonia` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0-windows` or `net11.0-windows`
3. Press F5 to run

##### CLI:
```bash
cd samples/HybridSamples/HybridSample.Avalonia

# Run .NET 10.0 on Windows
dotnet run -f net10.0-windows

# Run .NET 11.0 on Windows
dotnet run -f net11.0-windows
```

#### **WinForms + Blazor Hybrid**

**Project**: `HybridSample.WinForms`
**Target Frameworks**: `net10.0-windows`, `net11.0-windows`

##### Visual Studio:
1. Set `HybridSample.WinForms` as startup project
2. Select framework from Run with Debugging toolbar dropdown button: `net10.0-windows` or `net11.0-windows`
3. Press F5 to run

##### CLI:
```bash
cd samples/HybridSamples/HybridSample.WinForms

# Run .NET 10.0 on Windows
dotnet run -f net10.0-windows

# Run .NET 11.0 on Windows
dotnet run -f net11.0-windows
```

### MAUI Cross-Platform Applications

MAUI applications are the most complex as they target multiple platforms simultaneously.

> [!NOTE]
> CI builds the MAUI samples for Windows and Android on both frameworks, on Windows. On macOS, CI builds them for iOS (a device build without signing) and Mac Catalyst on .NET 11.0 only. CI does not run the apps.
>
> Each iOS and Mac Catalyst workload pack needs one Xcode version. With the MAUI workload of the .NET 11 SDK, .NET 10.0 needs Xcode 26.0 and .NET 11.0 needs Xcode 27.2. With the newest MAUI workload of the .NET 10 SDK, a .NET 10.0 app needs Xcode 27.2. Select the version with `sudo xcode-select --switch`. A wrong version stops the build with error E0191, which names the version that the pack needs.

#### **MAUI Blazor Hybrid (Original Sample)**

**Project**: `Blazing.Mvvm.Sample.HybridMaui`
**Target Frameworks**:
- **.NET 10.0**: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, `net10.0-windows10.0.19041.0`
- **.NET 11.0**: `net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`, `net11.0-windows10.0.19041.0`

##### Visual Studio:
1. Set `Blazing.Mvvm.Sample.HybridMaui` as startup project
2. Select platform and framework from toolbar dropdown:
   - **Android**: `net10.0-android`, `net11.0-android`
   - **iOS**: `net10.0-ios`, `net11.0-ios` (macOS only)
   - **macOS**: `net10.0-maccatalyst`, `net11.0-maccatalyst` (macOS only)
   - **Windows**: `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`
3. Press F5 to run (will deploy to selected platform)

##### CLI:

**Android:**
```bash
cd samples/Blazing.Mvvm.Sample.HybridMaui

# Build for .NET 10.0 Android
dotnet build -f net10.0-android

# Build for .NET 11.0 Android
dotnet build -f net11.0-android
```

**iOS (macOS only):**
```bash
cd samples/Blazing.Mvvm.Sample.HybridMaui

# Build for .NET 10.0 iOS
dotnet build -f net10.0-ios

# Build for .NET 11.0 iOS
dotnet build -f net11.0-ios
```

**macOS Catalyst (macOS only):**
```bash
cd samples/Blazing.Mvvm.Sample.HybridMaui

# Build for .NET 10.0 macOS
dotnet build -f net10.0-maccatalyst

# Build for .NET 11.0 macOS
dotnet build -f net11.0-maccatalyst
```

**Windows:**
```bash
cd samples/Blazing.Mvvm.Sample.HybridMaui

# Run .NET 10.0 Windows
dotnet run -f net10.0-windows10.0.19041.0

# Run .NET 11.0 Windows
dotnet run -f net11.0-windows10.0.19041.0
```

#### **MAUI Blazor Hybrid (HybridSample)**

**Project**: `HybridSample.MAUI`
**Target Frameworks**:
- **.NET 10.0**: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, `net10.0-windows10.0.19041.0`
- **.NET 11.0**: `net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`, `net11.0-windows10.0.19041.0`

##### Visual Studio:
1. Set `HybridSample.MAUI` as startup project
2. Select platform and framework from toolbar dropdown:
   - **Android**: `net10.0-android`, `net11.0-android`
   - **iOS**: `net10.0-ios`, `net11.0-ios` (macOS only)
   - **macOS**: `net10.0-maccatalyst`, `net11.0-maccatalyst` (macOS only)
   - **Windows**: `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`
3. Press F5 to run (will deploy to selected platform)

##### CLI:

**Android:**
```bash
cd samples/HybridSamples/HybridSample.MAUI

# Build for .NET 10.0 Android
dotnet build -f net10.0-android

# Build for .NET 11.0 Android
dotnet build -f net11.0-android
```

**iOS (macOS only):**
```bash
cd samples/HybridSamples/HybridSample.MAUI

# Build for .NET 10.0 iOS
dotnet build -f net10.0-ios

# Build for .NET 11.0 iOS
dotnet build -f net11.0-ios
```

**macOS Catalyst (macOS only):**
```bash
cd samples/HybridSamples/HybridSample.MAUI

# Build for .NET 10.0 macOS
dotnet build -f net10.0-maccatalyst

# Build for .NET 11.0 macOS
dotnet build -f net11.0-maccatalyst
```

**Windows:**
```bash
cd samples/HybridSamples/HybridSample.MAUI

# Run .NET 10.0 Windows
dotnet run -f net10.0-windows10.0.19041.0

# Run .NET 11.0 Windows
dotnet run -f net11.0-windows10.0.19041.0
```

## Understanding Multi-Targeted Projects

### **All Projects in This Solution are Multi-Targeted**
- **Project File Property**: Uses `<TargetFrameworks>` (plural)
- **Behavior**: Build for ALL target frameworks simultaneously
- **Visual Studio Running**: Use Start With Debugging Dropdown Button in toolbar
- **Visual Studio Editing**: Properties -> Application -> "Target frameworks" (plural) to modify the list
- **Examples**:
  - **Blazor**: `<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`
  - **Avalonia/WinForms**: `<TargetFrameworks>net10.0-windows;net11.0-windows</TargetFrameworks>`
  - **WPF**: `<TargetFrameworks>net10.0-windows10.0.19041.0;net11.0-windows10.0.19041.0</TargetFrameworks>`
  - **MAUI**: `<TargetFrameworks>net10.0-android;net10.0-ios;net11.0-android;net11.0-ios</TargetFrameworks>`
  - **Core Libraries**: `<TargetFrameworks>net10.0;net11.0</TargetFrameworks>`

## Visual Studio UI Guide

### **Start With Debugging Dropdown Button (Toolbar)**
- **Location**: Visual Studio toolbar, next to Start Without Debugging Run button button
- **Purpose**: **Select which framework to RUN** from multi-targeted projects
- **Appears when**: Multi-targeted project is set as startup project
- **Examples**:
  - **Blazor**: `net10.0`, `net11.0`
  - **Avalonia/WinForms**: `net10.0-windows`, `net11.0-windows`
  - **WPF**: `net10.0-windows10.0.19041.0`, `net11.0-windows10.0.19041.0`
  - **MAUI**: `net10.0-android`, `net10.0-windows10.0.19041.0`, `net11.0-android`, `net11.0-windows10.0.19041.0`

### **"Target frameworks" (Properties)**
- **Location**: Project Properties -> Application tab
- **Purpose**: **Edit the semicolon-separated list of target frameworks** the project builds for
- **Shows**: Editable text field with frameworks like `net10.0;net11.0`
- **Note**: Shows "Target frameworks" (plural) for all projects in this solution

### **Quick Start Guide**

#### **To Run a Specific Framework Version:**
1. **Set project as startup project** (right-click -> "Set as Startup Project")
2. **Find the Start Without Debugging Run button** in Visual Studio toolbar
3. **Select your desired framework** (e.g., `net10.0`, `net11.0-android`)
4. **Press F5 or click Run**

#### **To Change Which Frameworks a Project Targets:**
1. **Right-click project** -> **Properties** -> **Application**
2. **Edit "Target frameworks" field** (semicolon-separated list)
3. **Reload project** when prompted

## Prerequisites

### For .NET 10.0 Projects:
- **.NET 10 SDK** installed
- **Visual Studio 2026 (18.0 or later)** or **Visual Studio Code** with C# extension

### For .NET 11.0 Projects:
- **.NET 11 SDK** installed
- **Visual Studio 2026 (18.12 or later)** or **Visual Studio Code** with C# extension

The projects target .NET 10.0 and .NET 11.0. To build all target frameworks, install the .NET 11 SDK.

### For Windows-specific projects (WPF, Avalonia, WinForms):
- **Windows 10 version 1809 or later**
- **Windows SDK** installed

### For MAUI projects:
- **MAUI workload** installed:
  ```bash
  dotnet workload install maui
  ```
- **Platform-specific requirements**:
  - **Android**: Android SDK 24.0+
  - **iOS**: Xcode (macOS only)
  - **macOS**: Xcode (macOS only)
  - **Windows**: Windows 10 version 19041.0+

### Checking Your .NET Installation

To verify which .NET versions you have installed:

```bash
# List all installed .NET versions
dotnet --list-sdks

# Check current .NET version
dotnet --version

# List installed workloads
dotnet workload list
```

## Common Issues and Solutions

### Issue: "Can't see Start With Debugging Dropdown Button in toolbar"
**Solution**:
- **Confirm the project is multi-targeted** (all projects in this solution are)
- **Set the project as startup project** (right-click -> "Set as Startup Project")
- **Look next to the Run without Debugging dropdown Button**

### Issue: "Can't see Target framework dropdown in Properties"
**Solution**: All projects in this solution are multi-targeted, so you'll see "Target frameworks" (plural) as an editable text field instead of a dropdown. You can edit the semicolon-separated list directly.

### Issue: "The specified framework is not available"
**Solution**: Install the required .NET SDK version:
```bash
# Download from: https://dotnet.microsoft.com/download
```

### Issue: Build errors with WebView components (Desktop Hybrid)
**Solution**: Ensure you have the correct Windows SDK and WebView2 runtime installed:
- Install Visual Studio with "Windows application development" workload
- WebView2 runtime is usually installed automatically with Windows 11 or can be downloaded from Microsoft

### Issue: WinForms project won't run
**Solution**: Ensure you have the Windows Forms workload installed:
- Install Visual Studio with ".NET desktop development" workload
- Make sure `UseWindowsForms` is set to `true` in the project file

### Issue: MAUI project won't run
**Solution**: Install MAUI workload and ensure correct platform SDKs:
```bash
dotnet workload install maui
dotnet workload restore
```

### Issue: Android build fails (MAUI)
**Solution**: Ensure Android SDK is properly configured:
```bash
# Check Android SDK path in Visual Studio or set ANDROID_HOME environment variable
# Install Android SDK 24.0 or higher
```

### Issue: iOS/macOS build fails (MAUI - macOS only)
**Solution**: Ensure Xcode is installed and up to date:
```bash
# Install Xcode from Mac App Store
# Accept Xcode license: sudo xcodebuild -license accept
```

## Package Versioning

The project uses Central Package Management with conditional versioning:
- **For .NET 10.0**: Uses v10.x packages
- **For .NET 11.0**: Uses v11.x packages

The versions are set in `src/Directory.Packages.props`. The libraries need at least 10.0.16 for .NET 10.0 and 11.0.1 for .NET 11.0. 10.0.16 is the first .NET 10.0 version without the security advisory GHSA-rqwp-67g9-2w53.

`samples/Directory.Packages.props` imports `src/Directory.Packages.props`. It sets no versions of its own, so the samples use the versions of the libraries.

### MAUI-Specific Packages:
- **Microsoft.Maui.Controls**: Automatically versioned based on target framework
- **Microsoft.AspNetCore.Components.WebView.Maui**: Matches .NET version
- **Microsoft.Extensions.Logging.Debug**: Matches .NET version

### Blazor-Specific Packages:
- **Microsoft.AspNetCore.Components.WebAssembly**: Framework-specific versions
- **Microsoft.AspNetCore.Components.Web**: Framework-specific versions

### Desktop Hybrid-Specific Packages:
- **Microsoft.AspNetCore.Components.WebView.Wpf**: Framework-specific versions for WPF
- **Microsoft.AspNetCore.Components.WebView.WindowsForms**: Framework-specific versions for WinForms
- **Custom Avalonia WebView**: Uses Baksteen.Avalonia.Blazor library for Avalonia integration

## Testing and Validation

### Testing Multi-Target Builds

To ensure all target frameworks build correctly:

```bash
# Build entire solution for all target frameworks
dotnet build

# Build specific project for all its target frameworks
dotnet build samples/HybridSamples/HybridSample.Wpf
dotnet build samples/HybridSamples/HybridSample.WinForms
dotnet build samples/HybridSamples/HybridSample.MAUI

# Build MAUI project for all platforms
dotnet build samples/Blazing.Mvvm.Sample.HybridMaui
dotnet build samples/HybridSamples/HybridSample.MAUI

# Restore packages for all frameworks
dotnet restore
```

### Running MAUI Apps on Different Platforms

#### Android Emulator:
```bash
# Build and deploy to Android (Original Sample)
dotnet build samples/Blazing.Mvvm.Sample.HybridMaui -f net10.0-android

# Build and deploy to Android (HybridSample)
dotnet build samples/HybridSamples/HybridSample.MAUI -f net10.0-android
dotnet build samples/HybridSamples/HybridSample.MAUI -f net11.0-android

# Deploy to emulator or device via Visual Studio
```

#### Windows:
```bash
# Run on Windows (Original Sample)
dotnet run --project samples/Blazing.Mvvm.Sample.HybridMaui -f net10.0-windows10.0.19041.0

# Run on Windows (HybridSample)
dotnet run --project samples/HybridSamples/HybridSample.MAUI -f net10.0-windows10.0.19041.0
dotnet run --project samples/HybridSamples/HybridSample.MAUI -f net11.0-windows10.0.19041.0
```

#### iOS Simulator (macOS only):
```bash
# Build for iOS (Original Sample)
dotnet build samples/Blazing.Mvvm.Sample.HybridMaui -f net10.0-ios

# Build for iOS (HybridSample)
dotnet build samples/HybridSamples/HybridSample.MAUI -f net10.0-ios
dotnet build samples/HybridSamples/HybridSample.MAUI -f net11.0-ios

# Deploy via Visual Studio for Mac or Xcode
```
