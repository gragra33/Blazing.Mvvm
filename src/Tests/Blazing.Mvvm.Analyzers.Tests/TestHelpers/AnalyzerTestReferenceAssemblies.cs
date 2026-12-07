using Microsoft.CodeAnalysis.Testing;

namespace Blazing.Mvvm.Analyzers.Tests;

internal static class AnalyzerTestReferenceAssemblies
{
    internal static ReferenceAssemblies Net100 { get; } = ReferenceAssemblies.Net.Net100
        .AddPackages(
        [
            // Keep framework packages at the minimum supported .NET 10 API surface.
            new PackageIdentity("Microsoft.AspNetCore.Components", "10.0.10"),
            new PackageIdentity("Microsoft.AspNetCore.Components.Web", "10.0.10"),
            new PackageIdentity("Microsoft.Extensions.DependencyInjection.Abstractions", "10.0.10"),
            new PackageIdentity("Microsoft.EntityFrameworkCore", "10.0.10"),

            // Match the CommunityToolkit.Mvvm version consumed by Blazing.Mvvm.
            new PackageIdentity("CommunityToolkit.Mvvm", "8.4.2"),
        ]);
}
