using Blazing.Mvvm.Analyzers.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Xunit;
using VerifyCS = Blazing.Mvvm.Analyzers.Tests.CSharpAnalyzerVerifier<
    Blazing.Mvvm.Analyzers.Analyzers.ViewDisposalBypassAnalyzer>;

namespace Blazing.Mvvm.Analyzers.Tests.AnalyzerTests;

/// <summary>
/// Unit tests for <see cref="ViewDisposalBypassAnalyzer"/>
/// </summary>
public class ViewDisposalBypassAnalyzerTests
{
    [Fact]
    public async Task EmptyCode_NoDiagnostic()
    {
        const string test = "";
        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewImplementingIAsyncDisposable_ReportsDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IAsyncDisposable
    {
        public ValueTask {|#0:DisposeAsync|}() => default;
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IAsyncDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewImplementingIAsyncDisposableExplicitly_ReportsDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IAsyncDisposable
    {
        ValueTask IAsyncDisposable.{|#0:DisposeAsync|}() => default;
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IAsyncDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewReimplementingIDisposable_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        public new void {|#0:Dispose|}()
        {
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void Dispose() { base.Dispose(); }")]
    [InlineData("public new void Dispose() { Dispose(true); }")]
    [InlineData("void IDisposable.Dispose() { Dispose(); }")]
    [InlineData("void IDisposable.Dispose() => base.Dispose(true);")]
    [InlineData("void IDisposable.Dispose() => base.Dispose();")]
    public async Task ViewReimplementingIDisposableAndCallingBase_NoDiagnostic(string implementation)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        " + implementation + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task OwningViewReimplementingIDisposableAndCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IDisposable
    {
        public void Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task OwningViewReimplementingIDisposableWithoutCallingBase_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IDisposable
    {
        public void {|#0:Dispose|}()
        {
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmOwningComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewReimplementingIDisposableAndDisposingOnlyAField_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        private readonly IDisposable _timer = null!;

        public new void {|#0:Dispose|}() => _timer.Dispose();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void {|#0:Dispose|}() { Dispose(false); }")]
    [InlineData("public new void {|#0:Dispose|}() { Dispose(1); } private void Dispose(int value) { }")]
    [InlineData("public new void {|#0:Dispose|}() { Dispose(true, 1); } private void Dispose(bool first, int second) { }")]
    public async Task ViewReimplementingIDisposableWithoutManagedCleanup_ReportsDiagnostic(string implementation)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        " + implementation + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("IDisposable", "public new void {|#0:Dispose|}() { }")]
    [InlineData("IAsyncDisposable", "public System.Threading.Tasks.ValueTask {|#0:DisposeAsync|}() => default;")]
    public async Task GeneratedView_ReportsDiagnostic(string interfaceName, string implementation)
    {
        var test = @"// <auto-generated/>
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, " + interfaceName + @"
    {
        " + implementation + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", interfaceName, "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewInheritingIDisposableReimplementation_ReportsOnlyOnDeclaringType()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public abstract class MyViewBase : MvvmComponentBase<TestViewModel>, IDisposable
    {
        public new void {|#0:Dispose|}()
        {
        }
    }

    public class MyView : MyViewBase
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyViewBase", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewOverridingDisposeAsyncCore_NoDiagnostic()
    {
        const string test = @"
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>
    {
        protected override ValueTask DisposeAsyncCore() => base.DisposeAsyncCore();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task LayoutImplementingIAsyncDisposable_ReportsDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyLayout : MvvmLayoutComponentBase<TestViewModel>, IAsyncDisposable
    {
        public ValueTask {|#0:DisposeAsync|}() => default;
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyLayout", "IAsyncDisposable", "MvvmLayoutComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task OwningViewImplementingIAsyncDisposable_ReportsDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public ValueTask {|#0:DisposeAsync|}() => default;
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IAsyncDisposable", "MvvmOwningComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewInheritingBypassFromIntermediateBase_ReportsOnlyOnDeclaringType()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public abstract class MyViewBase : MvvmComponentBase<TestViewModel>, IAsyncDisposable
    {
        public ValueTask {|#0:DisposeAsync|}() => default;
    }

    public class MyView : MyViewBase
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyViewBase", "IAsyncDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewOverridingDisposeBool_NoDiagnostic()
    {
        const string test = @"
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>
    {
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewListingIDisposableWithoutOwnImplementation_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task NonMvvmComponentImplementingIAsyncDisposable_NoDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;

namespace TestNamespace
{
    public class MyComponent : ComponentBase, IAsyncDisposable
    {
        public ValueTask DisposeAsync() => default;
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task OwningViewReimplementingIAsyncDisposableAndCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public new async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewDerivingFromViewThatRelistsInterface_ReportsOnlyOnRelistingView()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public new void Dispose()
        {
        }
    }

    public class {|#0:MyView|} : MyViewBase, IDisposable
    {
    }

    public class MyDerivedView : MyView
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("IDisposable", "public new void Dispose() { }", "public new void {|#0:Dispose|}() { base.Dispose(); }")]
    [InlineData("IAsyncDisposable", "public ValueTask DisposeAsync() => default;", "public new async ValueTask {|#0:DisposeAsync|}() { await base.DisposeAsync(); }")]
    public async Task ViewCallingBaseThatResolvesToHidingMethod_ReportsDiagnostic(string interfaceName, string hidingMethod, string viewMethod)
    {
        var test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class MyView : MyViewBase, " + interfaceName + @"
    {
        " + viewMethod + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", interfaceName, "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewRelistingInterfaceMappedToIntermediateWithUnresolvedBaseCall_ReportsDiagnostic()
    {
        // While code is being typed the base call may not bind; the analyzer must still run and report the bypass
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public async ValueTask DisposeAsync() => await base.{|#1:DisposeAsync|}();
    }

    public class {|#0:MyView|} : MyViewBase, IAsyncDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new[]
        {
            new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
                .WithLocation(0)
                .WithArguments("MyView", "IAsyncDisposable", "MvvmComponentBase"),
            DiagnosticResult.CompilerError("CS0117").WithLocation(1).WithArguments("Blazing.Mvvm.Components.MvvmComponentBase<TestNamespace.TestViewModel>", "DisposeAsync")
        };

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void Dispose() => base.Dispose();", "public new void Dispose() => base.Dispose();")]
    [InlineData("public new void Dispose() { }", "public new void Dispose() => base.Dispose();")]
    public async Task ViewCallingBaseThatResolvesToIntermediateInAnotherAssembly_NoDiagnostic(string intermediateMethod, string viewMethod)
    {
        // The intermediate class is compiled into a separate assembly, so the analyzer sees it as metadata with no source.
        // Its body cannot be inspected, so a base call landing on it counts even when it hides the base method.
        var references = await AnalyzerTestReferenceAssemblies.Net100.ResolveAsync(LanguageNames.CSharp, TestContext.Current.CancellationToken);
        var library = CSharpCompilation.Create(
            "IntermediateViews",
            [
                CSharpSyntaxTree.ParseText(TestCode.BlazingMvvmStubs, cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(@"
namespace Library
{
    public class TestViewModel : Blazing.Mvvm.ComponentModel.ViewModelBase
    {
    }

    public class MyViewBase : Blazing.Mvvm.Components.MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }
}", cancellationToken: TestContext.Current.CancellationToken)
            ],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emitResult = library.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitResult.Success, string.Join(Environment.NewLine, emitResult.Diagnostics));

        var test = new CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

namespace TestNamespace
{
    public class MyView : Library.MyViewBase, IDisposable
    {
        " + viewMethod + @"
    }
}"
        };
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromImage(image.ToArray()));

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ViewCallingBaseThatResolvesToIntermediateCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public new void Dispose() => base.Dispose();
    }

    public class MyView : MyViewBase, IDisposable
    {
        public new void Dispose() => base.Dispose();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewDeclaringAbstractDisposeAsync_ReportsDiagnostic()
    {
        const string test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public abstract class MyViewBase : MvvmComponentBase<TestViewModel>, IAsyncDisposable
    {
        public abstract ValueTask {|#0:DisposeAsync|}();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyViewBase", "IAsyncDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task CompilationWithoutBlazingMvvm_NoDiagnostic()
    {
        var test = new Microsoft.CodeAnalysis.CSharp.Testing.CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

public class Plain : IDisposable
{
    public void Dispose()
    {
    }
}"
        };

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task LayoutOverridingDisposeAsyncCore_NoDiagnostic()
    {
        const string test = @"
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyLayout : MvvmLayoutComponentBase<TestViewModel>
    {
        protected override async ValueTask DisposeAsyncCore()
        {
            await base.DisposeAsyncCore();
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewReimplementingIDisposableWithBaseCallOnlyInLambda_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        public new void {|#0:Dispose|}()
        {
            Action never = () => base.Dispose();
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewReimplementingIDisposableWithBaseCallInLocalFunction_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        public new void Dispose()
        {
            Release();

            void Release() => base.Dispose();
        }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("IDisposable", "public new void Dispose() { }")]
    [InlineData("IAsyncDisposable", "public ValueTask DisposeAsync() => default;")]
    public async Task ViewRelistingInterfaceMappedToHidingMethodOnIntermediate_ReportsDiagnostic(string interfaceName, string hidingMethod)
    {
        var test = @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class {|#0:MyView|} : MyViewBase, " + interfaceName + @"
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", interfaceName, "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void Dispose() { base.Dispose(); }")]
    [InlineData("public new void Dispose() { Dispose(true); }")]
    public async Task ViewRelistingIDisposableMappedToIntermediateCallingBase_NoDiagnostic(string hidingMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("public new void Dispose() { Dispose(false); }")]
    [InlineData("public new void Dispose() { Action never = () => base.Dispose(); }")]
    [InlineData("private IDisposable _timer; public new void Dispose() { _timer.Dispose(); }")]
    [InlineData("private IDisposable _timer; public new void Dispose() { _timer?.Dispose(); }")]
    [InlineData("public new void Dispose() { Dispose(true, true); } private void Dispose(bool first, bool second) { }")]
    public async Task ViewRelistingIDisposableMappedToIntermediateSkippingCleanup_ReportsDiagnostic(string hidingMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class {|#0:MyView|} : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("void IDisposable.{|#0:Dispose|}() => Dispose(true);")]
    [InlineData("public new void {|#0:Dispose|}() { Dispose(true); }")]
    public async Task ViewCallingDisposeBoolThatResolvesToHidingMethod_ReportsDiagnostic(string viewMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) { }
    }

    public class MyView : MyViewBase, IDisposable
    {
        " + viewMethod + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewCallingOwnDisposeBoolOverrideSkippingBase_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);

        protected override void Dispose(bool disposing) { }
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewCallingOwnDisposeBoolOverrideCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);

        protected override void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewCallingDisposeBoolThatResolvesToHidingMethodCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("public new void Dispose() { Dispose(true); }")]
    [InlineData("public new void Dispose() { base.Dispose(true); }")]
    public async Task ViewRelistingIDisposableMappedToIntermediateCallingHidingDisposeBool_ReportsDiagnostic(string intermediateMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) { }
    }

    public class MyViewBase : MyHidingBase
    {
        " + intermediateMethod + @"
    }

    public class {|#0:MyView|} : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewRelistingIDisposableMappedToBaseCallBindingToOptionalParameterOverload_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int unused = 0) { }
    }

    public class MyViewBase : MyHidingBase
    {
        public new void Dispose() => base.Dispose();
    }

    public class {|#0:MyView|} : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public void Dispose(int unused = 0) => base.Dispose();", "void IDisposable.Dispose() => base.Dispose();")]
    [InlineData("protected void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);", "void IDisposable.Dispose() => Dispose(true);")]
    public async Task ViewCallBindingToOptionalParameterOverloadCallingBase_NoDiagnostic(string intermediateMethod, string viewMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        " + viewMethod + @"
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("public new void Dispose(bool disposing = false) => base.Dispose(disposing);")]
    [InlineData("public void Dispose(bool disposing = false, int unused = 0) => base.Dispose(disposing);")]
    public async Task ViewCallBindingToOverloadDefaultingDisposingToFalse_ReportsDiagnostic(string intermediateMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => base.Dispose();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void Dispose(bool disposing = false) => base.Dispose(disposing);")]
    [InlineData("public void Dispose(bool disposing = false, int unused = 0) => base.Dispose(disposing);")]
    public async Task ViewRelistingIDisposableMappedToBaseCallDefaultingDisposingToFalse_ReportsDiagnostic(string hidingMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class MyViewBase : MyHidingBase
    {
        public new void Dispose() => base.Dispose();
    }

    public class {|#0:MyView|} : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("public new void Dispose(bool disposing = true) => base.Dispose(disposing);")]
    [InlineData("public void Dispose(bool disposing = true, int unused = 0) => base.Dispose(disposing);")]
    public async Task BaseCallDefaultingDisposingToTrue_NoDiagnostic(string hidingMethod)
    {
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class MyViewBase : MyHidingBase
    {
        public new void Dispose() => base.Dispose();
    }

    public class MyRelistingView : MyViewBase, IDisposable
    {
    }

    public class MyView : MyHidingBase, IDisposable
    {
        void IDisposable.Dispose() => base.Dispose();
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewRelistingIDisposableMappedToBaseCallBindingToOptionalParameterOverloadCallingBase_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int unused = 0) => base.Dispose();
    }

    public class MyViewBase : MyHidingBase
    {
        public new void Dispose() => base.Dispose();
    }

    public class MyView : MyViewBase, IDisposable
    {
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateNamedArgumentBindingToOverloadCallingBase_NoDiagnostic()
    {
        // base.Dispose(disposing: disposing) binds to Dispose(bool, int), because Dispose(bool) has no parameter named disposing
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected new void Dispose(bool ignored) { }

        protected void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateNamedArgumentBindingToOverloadSkippingBase_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected new void Dispose(bool ignored) => base.Dispose(ignored);

        protected void Dispose(bool disposing, int unused = 0) { }
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateCallingBaseWithNamedArgument_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewCallingHidingDisposeBoolWithNamedArgument_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) { }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(disposing: true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("protected new void Dispose(bool ignored) { }")]
    [InlineData("protected void Dispose(bool ignored, int unused = 0) { }")]
    public async Task IntermediateNamedArgumentNotMatchingNearerOverload_NoDiagnostic(string hidingMethod)
    {
        // The nearer overload has no parameter named disposing, so C# binds base.Dispose(disposing: disposing) to the MVVM base
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        " + hidingMethod + @"
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallingBaseWithNamedFalseArgument_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected override void Dispose(bool disposing) => base.Dispose(disposing: false);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateNamingOtherParameterOfOverloadDefaultingDisposingToTrue_NoDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, int unused = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(unused: 1);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateNamingOtherParameterWithLiteralFalseSkippingOverloadWithRequiredDisposing_NoDiagnostic()
    {
        // base.Dispose(force: false) skips the nearer overload, whose disposing parameter is required, and binds to the outer
        // overload, where disposing defaults to true; the literal false goes to force, not to disposing
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyOuterBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, bool force = false) => base.Dispose(disposing);
    }

    public class MyHidingBase : MyOuterBase
    {
        public new void Dispose(bool disposing, bool force = false) { }
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateNamingOtherParameterOfOverloadDefaultingDisposingToFalse_ReportsDiagnostic()
    {
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = false, bool force = false) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateOverloadsCallingEachOtherWithoutBase_ReportsDiagnostic()
    {
        // Dispose(disposing: x) binds to Dispose(bool, int), which calls Dispose(bool) back; neither calls the base disposal
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected new void Dispose(bool x)
        {
            if (x)
            {
                Dispose(disposing: x);
            }
        }

        protected void Dispose(bool disposing, int unused = 0)
        {
            if (!disposing)
            {
                Dispose(disposing);
            }
        }
    }

    public class MyView : MyHidingBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateNamedArgumentSkippingRefOverload_NoDiagnostic()
    {
        // A by-value argument cannot bind to a ref parameter, so base.Dispose(disposing: disposing) binds to Dispose(bool, int)
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected void Dispose(ref bool disposing) { }

        protected void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing: disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("base.Dispose(disposing: disposing)")]
    [InlineData("base.Dispose(disposing)")]
    public async Task IntermediateByValueArgumentPreferringByValueOverInOverload_NoDiagnostic(string baseCall)
    {
        // For a by-value argument C# prefers a by-value parameter over an in parameter, so the call binds to Dispose(bool, int)
        var test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected void Dispose(ref bool disposing) => base.Dispose(disposing);

        protected void Dispose(in bool disposing, int unused = 0) { }

        protected void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => " + baseCall + @";
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithLiteralArgumentBindingToOverloadSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // C# binds base.Dispose(force: false) to the bool overload, because false does not convert to int
        var test = CreateTiedOverloadsSource(IntOverloadCallingBase, BoolOverloadSkippingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithLiteralArgumentBindingToOverloadCallingBase_NoDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(IntOverloadSkippingBase, BoolOverloadCallingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithParameterArgumentBindingToOverloadSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(IntOverloadCallingBase, BoolOverloadSkippingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: disposing);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithBoolFieldArgumentBindingToOverloadSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // C# binds the bool field to the bool overload, which skips the base
        var test = CreateTiedOverloadsSource(IntOverloadCallingBase, BoolOverloadSkippingBase, isReversed, @"private bool _flag = true;

        protected new virtual void Dispose(bool disposing) => base.Dispose(force: _flag);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithFieldArgumentWhenNoOverloadCallsBase_ReportsDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(IntOverloadSkippingBase, BoolOverloadSkippingBase, isReversed, @"private bool _flag = true;

        protected new virtual void Dispose(bool disposing) => base.Dispose(force: _flag);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithIntParameterArgumentBindingToOverloadCallingBase_NoDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(IntOverloadCallingBase, BoolOverloadSkippingBase, isReversed,
            "protected new void Dispose(bool disposing, int code = 0) => base.Dispose(force: code);");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task NearerOverloadNotAcceptingArgumentTypeAndFurtherOverloadCallingBase_NoDiagnostic()
    {
        // false does not convert to int, so C# skips the nearer overload and binds base.Dispose(force: false) to the further one
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyOuterBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, bool force = false) => base.Dispose(disposing);
    }

    public class MyHidingBase : MyOuterBase
    {
        public void Dispose(bool disposing = true, int force = 0) { }
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("void Release(int disposing) => base.Dispose(force: disposing);", false)]
    [InlineData("void Release(int disposing) => base.Dispose(force: disposing);", true)]
    [InlineData("void Release(int unused) { var disposing = unused; base.Dispose(force: disposing); }", false)]
    [InlineData("void Release(int unused) { var disposing = unused; base.Dispose(force: disposing); }", true)]
    public async Task TiedOverloadsWithIntArgumentInLocalFunctionBindingToOverloadCallingBase_NoDiagnostic(string localFunction, bool isReversed)
    {
        // In the local function disposing is an int, so C# binds the call to the int overload, which calls the base
        var test = CreateTiedOverloadsSource(IntOverloadCallingBase, BoolOverloadSkippingBase, isReversed, @"protected new virtual void Dispose(bool disposing)
        {
            Release(0);

            " + localFunction + @"
        }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithLiteralArgumentPreferringIdenticalParameterTypeSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // false converts to object and to bool, and C# prefers the identity conversion to bool
        var test = CreateTiedOverloadsSource(ObjectOverloadCallingBase, BoolOverloadSkippingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithIntParameterArgumentBindingToOverloadSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // An int does not convert to bool, so C# binds base.Dispose(force: code) to the int overload, which skips the base
        var test = CreateTiedOverloadsSource(IntOverloadSkippingBase, BoolOverloadCallingBase, isReversed,
            "protected new void Dispose(bool disposing, int code = 0) => base.Dispose(force: code);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObjectAndComparableOverloadsBindingToComparableCallingBase_NoDiagnostic(bool isReversed)
    {
        // false converts to object and to IComparable, and C# binds the call to IComparable, the better conversion
        var test = CreateTiedOverloadsSource(ObjectOverloadSkippingBase, ComparableOverloadCallingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateNamedArgumentToParamsParameterCallingBase_NoDiagnostic()
    {
        // C# binds base.Dispose(force: true) to the params overload in its expanded form
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, params bool[] force) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task GenericIntermediatePassingTypeParameterArgument_NoDiagnostic()
    {
        // In MyViewBase<T> the argument has the type T, which converts to object but not to bool, also when a View uses bool for T
        const string test = @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, bool force = false) { }

        public void Dispose(bool disposing = true, object force = null) => base.Dispose(disposing);
    }

    public class MyViewBase<T> : MyHidingBase
    {
        protected void Dispose(bool disposing, T code = default) => base.Dispose(force: code);
    }

    public class MyView : MyViewBase<bool>, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task DeepChainOfTiedOverloadsWithoutBaseCall_ReportsDiagnostic()
    {
        // Each tied overload at each level calls the same two overloads below, so the search must visit each method once
        var test = CreateTiedOverloadChainSource(levelCount: 16);

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithArgumentForParamsElementTypeSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // C# compares true with the element type of the expanded params array: bool to bool is an identity conversion
        var test = CreateTiedOverloadsSource(ParamsOverloadSkippingBase, ObjectOverloadCallingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithArgumentForParamsElementTypeCallingBase_NoDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(ParamsOverloadCallingBase, ObjectOverloadSkippingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithIdentityInNormalAndExpandedFormSkippingBaseInNormalForm_ReportsDiagnostic(bool isReversed)
    {
        // true binds to bool by identity in both overloads, and C# prefers the one that applies without expanding params
        var test = CreateTiedOverloadsSource(BoolOverloadSkippingBase, ParamsOverloadCallingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TiedOverloadsWithIdentityInNormalAndExpandedFormCallingBaseInNormalForm_NoDiagnostic(bool isReversed)
    {
        var test = CreateTiedOverloadsSource(BoolOverloadCallingBase, ParamsOverloadSkippingBase, isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }
    [Theory]
    [InlineData("base.Dispose(force: false)")]
    [InlineData("base.Dispose<bool>(force: false)")]
    public async Task IntermediateCallBindingToGenericOverloadCallingBase_NoDiagnostic(string baseCall)
    {
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose<T>(bool disposing = true, T force = default) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => " + baseCall + @";
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallWithTypeArgumentBindingToGenericOverloadSkippingBase_ReportsDiagnostic()
    {
        // The type argument excludes the non-generic overload, which calls the base
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, bool force = false) => base.Dispose(disposing);

        public void Dispose<T>(bool disposing = true, T force = default) { }
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose<bool>(force: false);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task IntermediateCallBindingToParamsSpanOverloadCallingBase_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, params ReadOnlySpan<bool> force) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IntermediateCallPreferringOverloadWithoutOmittedParamsTailSkippingBase_ReportsDiagnostic(bool isReversed)
    {
        // C# prefers the overload that applies without an empty params array
        var test = CreateTiedOverloadsSource(BoolOverloadSkippingBase,
            "public void Dispose(bool disposing = true, bool force = false, params int[] rest) => base.Dispose(disposing);", isReversed,
            "protected new virtual void Dispose(bool disposing) => base.Dispose(force: true);");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task IntermediatePassingArrayToParamsOverloadCallingBase_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, params bool[] force) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new void Dispose(bool disposing, bool[] flags = null) => base.Dispose(force: flags);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task NestedIntermediateCallingPrivateOverloadOfContainingClassCallingBase_NoDiagnostic()
    {
        // A nested class can call a private method of the class that contains it
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        private void Dispose(bool disposing = true, int code = 0) => base.Dispose(disposing);

        public class MyNestedBase : MyViewBase
        {
            protected new virtual void Dispose(bool disposing) => base.Dispose(code: 1);
        }
    }

    public class MyView : MyViewBase.MyNestedBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallBindingToOptionalOverloadNextToOverrideSkippingBase_NoDiagnostic()
    {
        // C# does not bind a call to an override, so base.Dispose(disposing) binds to Dispose(bool, int)
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        protected override void Dispose(bool disposing) { }

        public void Dispose(bool disposing, int unused = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewCallingNonBoolOverloadCallingBase_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => base.Dispose(true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("protected new virtual void Dispose(bool disposing) => base.Dispose(true);", "Dispose(false)")]
    [InlineData("public void Dispose(bool disposing = false, int unused = 0) => base.Dispose(true);", "Dispose(unused: 1)")]
    [InlineData("public void Dispose(bool disposing, params int[] rest) => base.Dispose(true);", "Dispose(false, 1, 2)")]
    public async Task FalsePassedToIntermediateIgnoringItAndCallingBaseWithTrue_NoDiagnostic(string intermediateMethod, string viewCall)
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => " + viewCall + @";
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);", "Dispose(false)")]
    [InlineData("public void Dispose(bool disposing = false, int unused = 0) => base.Dispose(disposing);", "Dispose(unused: 1)")]
    public async Task FalsePassedToIntermediateForwardingItToBase_ReportsDiagnostic(string intermediateMethod, string viewCall)
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => " + viewCall + @";
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData(@"
    public class MyOuterBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, in bool force = false) => base.Dispose(disposing);
    }

    public class MyHidingBase : MyOuterBase
    {
        public void Dispose(bool disposing = true, object force = null) { }
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: in disposing);
    }")]
    [InlineData(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, object force = null) { }

        public void Dispose(bool disposing = true, in bool force = false) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: false);
    }")]
    public async Task IntermediateCallBindingToInOverloadOverBoxingOverload_NoDiagnostic(string intermediates)
    {
        var test = CreateSource(intermediates + @"

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateIntFieldArgumentBindingToOptionalOverloadOverExactCountOverload_NoDiagnostic()
    {
        // An int does not convert to bool, so C# binds the call to the optional int overload, which calls the base
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public new void Dispose(bool force) { }

        public void Dispose(bool disposing = true, int force = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        private int _code = 1;

        protected new virtual void Dispose(bool disposing) => base.Dispose(force: _code);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewCallingBaseOverloadWithOmittedParamsTailCallingBase_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing, params int[] rest) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => base.Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);", false)]
    [InlineData("protected new virtual void Dispose(bool disposing) { }", true)]
    public async Task IntermediateInSecondSourceFile_FollowsItsBaseCall(string intermediateMethod, bool isReported)
    {
        var test = VerifyCS.CreateTest();
        test.TestCode = CreateSource(@"
    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }");
        test.TestState.Sources.Add(("MyViewBase.cs", @"
using Blazing.Mvvm.Components;

namespace TestNamespace
{
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + intermediateMethod + @"
    }
}"));
        if (isReported)
        {
            test.ExpectedDiagnostics.Add(ExpectedOnMyView());
        }

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task IntermediateInReferencedProject_NoDiagnostic()
    {
        // The intermediate's syntax tree is in another compilation, so its body cannot be inspected and the call counts
        var test = new CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

namespace TestNamespace
{
    public class MyView : Library.MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }
}"
        };
        var library = test.TestState.AdditionalProjects["Library"];
        library.Sources.Add(TestCode.BlazingMvvmStubs);
        library.Sources.Add(@"
namespace Library
{
    public class TestViewModel : Blazing.Mvvm.ComponentModel.ViewModelBase
    {
    }

    public class MyViewBase : Blazing.Mvvm.Components.MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) { }
    }
}");
        test.TestState.AdditionalProjectReferences.Add("Library");

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task IntermediateInReferencedProjectSkippingBase_ReportsDiagnostic()
    {
        // The same code as IntermediateInReferencedProject_NoDiagnostic, but the View does not call Dispose(true)
        var test = new CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

namespace TestNamespace
{
    public class MyView : Library.MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() { }
    }
}"
        };
        var library = test.TestState.AdditionalProjects["Library"];
        library.Sources.Add(TestCode.BlazingMvvmStubs);
        library.Sources.Add(@"
namespace Library
{
    public class TestViewModel : Blazing.Mvvm.ComponentModel.ViewModelBase
    {
    }

    public class MyViewBase : Blazing.Mvvm.Components.MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) { }
    }
}");
        test.TestState.AdditionalProjectReferences.Add("Library");
        test.ExpectedDiagnostics.Add(ExpectedOnMyView());

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("=> base.Dispose(disposing);", false)]
    [InlineData("{ }", true)]
    public async Task IntermediatePartialOverload_FollowsImplementingPart(string implementationBody, bool isReported)
    {
        var test = CreateSource(@"
    public partial class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public partial void Dispose(bool disposing, int unused = 0);
    }

    public partial class MyViewBase
    {
        public partial void Dispose(bool disposing, int unused) " + implementationBody + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }");

        var expected = isReported ? new[] { ExpectedOnMyView() } : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateCallingForwardingOverloadWithFalseThenTrue_NoDiagnostic()
    {
        // One search reaches the forwarding overload with false and then with true; only the call with true reaches the base
        var test = CreateSource(@"
    public class MyInnerBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyViewBase : MyInnerBase
    {
        public void Dispose(int code)
        {
            Dispose(false);
            Dispose(true);
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewPassingFalseToIntermediateInAnotherAssembly_ReportsDiagnostic()
    {
        // The body of a method in another assembly cannot be inspected, so false follows the Dispose(bool) convention
        var references = await AnalyzerTestReferenceAssemblies.Net100.ResolveAsync(LanguageNames.CSharp, TestContext.Current.CancellationToken);
        var library = CSharpCompilation.Create(
            "IntermediateViews",
            [
                CSharpSyntaxTree.ParseText(TestCode.BlazingMvvmStubs, cancellationToken: TestContext.Current.CancellationToken),
                CSharpSyntaxTree.ParseText(@"
namespace Library
{
    public class TestViewModel : Blazing.Mvvm.ComponentModel.ViewModelBase
    {
    }

    public class MyViewBase : Blazing.Mvvm.Components.MvvmComponentBase<TestViewModel>
    {
        protected override void Dispose(bool disposing) => base.Dispose(disposing);
    }
}", cancellationToken: TestContext.Current.CancellationToken)
            ],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var image = new MemoryStream();
        var emitResult = library.Emit(image, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(emitResult.Success, string.Join(Environment.NewLine, emitResult.Diagnostics));

        var test = new CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

namespace TestNamespace
{
    public class MyView : Library.MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(false);
    }
}"
        };
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromImage(image.ToArray()));
        test.ExpectedDiagnostics.Add(ExpectedOnMyView());

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task IntermediateReassigningDisposingBeforeForwardingIt_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing)
        {
            disposing = true;
            base.Dispose(disposing);
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallingItselfWithTrueWhenItReceivesFalse_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing)
        {
            if (!disposing)
            {
                Dispose(true);
                return;
            }

            base.Dispose(disposing);
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("MvvmComponentBase", "IDisposable", "public void Dispose(bool disposing, int code) => base.Dispose(disposing);", "void IDisposable.{|#0:Dispose|}() => Dispose(true, 1);", false)]
    [InlineData("MvvmComponentBase", "IDisposable", "public void Dispose(bool disposing, int code) { }", "void IDisposable.{|#0:Dispose|}() => Dispose(true, 1);", true)]
    [InlineData("MvvmOwningComponentBase", "IAsyncDisposable", "public ValueTask DisposeAsync(bool disposing, int code) => base.DisposeAsync();", "public new ValueTask {|#0:DisposeAsync|}() => DisposeAsync(true, 1);", false)]
    [InlineData("MvvmOwningComponentBase", "IAsyncDisposable", "public ValueTask DisposeAsync(bool disposing, int code) => default;", "public new ValueTask {|#0:DisposeAsync|}() => DisposeAsync(true, 1);", true)]
    public async Task ViewCallingTwoArgumentOverload_FollowsItsBaseCall(string mvvmBase, string interfaceName, string intermediateMethod, string viewMethod, bool isReported)
    {
        var test = CreateSource(@"
    public class MyViewBase : " + mvvmBase + @"<TestViewModel>
    {
        " + intermediateMethod + @"
    }

    public class MyView : MyViewBase, " + interfaceName + @"
    {
        " + viewMethod + @"
    }");

        var expected = isReported
            ? new[] { new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", interfaceName, mvvmBase) }
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("disposing |= true;")]
    [InlineData("Set(ref disposing);")]
    [InlineData("Get(out disposing);")]
    [InlineData("(disposing, _) = (true, 0);")]
    [InlineData("ref bool alias = ref disposing; alias = true;")]
    [InlineData("var other = false; ref var alias = ref other; alias = ref disposing; alias = true;")]
    [InlineData("(_flag ? ref disposing : ref disposing) = true;")]
    [InlineData("Action set = () => disposing = true; set();")]
    [InlineData("SetLocal(); void SetLocal() => disposing = true;")]
    public async Task IntermediateWritingDisposingBeforeForwardingIt_NoDiagnostic(string write)
    {
        // A write can change the false that the intermediate receives, so the forwarded value is unknown
        var test = CreateSource(CreateWritingIntermediate(write) + @"

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("_ = nameof(disposing);")]
    [InlineData("if (disposing is var copy) { }")]
    [InlineData("Read(in disposing);")]
    public async Task IntermediateReadingDisposingBeforeForwardingIt_ReportsDiagnostic(string read)
    {
        var test = CreateSource(CreateWritingIntermediate(read) + @"

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task IntermediateForwardingDisposingThroughIdentityCast_ReportsDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose((bool)disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData("protected override void Dispose(bool disposing) => base.Dispose(disposing);", false)]
    [InlineData("protected override void Dispose(bool disposing) { }", true)]
    public async Task ViewCallingVirtualIntermediateOverload_FollowsViewOverride(string viewOverride, bool isReported)
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);

        " + viewOverride + @"
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => Dispose(true);

        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);

        protected override void Dispose(bool disposing) { }
    }")]
    [InlineData(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => Dispose(true);

        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyNearerBase : MyViewBase
    {
        protected override void Dispose(bool disposing) { }
    }

    public class MyView : MyNearerBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);
    }")]
    [InlineData(@"
    public class MyViewBase<T> : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => Dispose(true);

        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase<int>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);

        protected override void Dispose(bool disposing) { }
    }")]
    public async Task VirtualCallInIntermediateRunningOverrideSkippingBase_ReportsDiagnostic(string types)
    {
        // The instance is the View, so the virtual call runs the most derived override of the same slot
        await VerifyCS.VerifyAnalyzerAsync(CreateSource(types), ExpectedOnMyView());
    }

    [Fact]
    public async Task VirtualCallInIntermediateWhenViewHidesMethodWithNew_NoDiagnostic()
    {
        // A new method is another slot, so the virtual call still runs the intermediate method, which calls the base
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => Dispose(true);

        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);

        protected new void Dispose(bool disposing) { }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateDynamicCallWithDisposalMethodName_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, int force = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing)
        {
            dynamic code = 1;
            this.Dispose(force: code);
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ViewCallingThroughConditionalAccessOnThis_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => this?.Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallingBaseOnlyWhenDisposingIsTrue_NoDiagnostic()
    {
        // Known limit: the analyzer does not follow control flow, so the base call counts also when the caller passes false
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                base.Dispose(true);
            }
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediatePartialOverloadForwardingRenamedParameter_ReportsDiagnostic()
    {
        // The implementing part names the parameter flag, and the analyzer follows the parameter that the body uses
        var test = CreateSource(@"
    public partial class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public partial void Dispose(bool disposing, int unused = 0);
    }

    public partial class MyViewBase
    {
        public partial void Dispose(bool flag, int unused) => base.Dispose(flag);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task VirtualCallInIntermediateRunningOverrideCallingBase_NoDiagnostic()
    {
        // The call binds to the intermediate method, which skips the base, but the View's override runs and reaches the base
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => Dispose(true);

        protected void Dispose(bool disposing, int code) => base.Dispose(disposing);

        protected new virtual void Dispose(bool disposing) { }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);

        protected override void Dispose(bool disposing) => Dispose(disposing, 0);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("Dispose(true)", false)]
    [InlineData("Dispose(false)", true)]
    public async Task AbstractViewWithAbstractOverride_TreatsOverrideAsMethodWithoutSource(string viewCall, bool isReported)
    {
        // A derived class has the body of the abstract override, so the analyzer cannot check it and follows the Dispose(bool) convention
        var test = CreateSource(@"
    public abstract class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => " + viewCall + @";

        protected abstract override void Dispose(bool disposing);
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ViewCallingThroughCastOfThis_NoDiagnostic()
    {
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => ((MyView)this).Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("((IReleasable)this).Dispose(true)", "void IReleasable.Dispose(bool disposing) => base.Dispose(disposing);", false)]
    [InlineData("((IReleasable)this).Dispose(true)", "void IReleasable.Dispose(bool disposing) { }", true)]
    [InlineData("(this as IReleasable)?.Dispose(true)", "void IReleasable.Dispose(bool disposing) => base.Dispose(disposing);", false)]
    public async Task IntermediateCallingInterfaceMethodOnThis_FollowsViewImplementation(string interfaceCall, string viewImplementation, bool isReported)
    {
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing);
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => " + interfaceCall + @";
    }

    public class MyView : MyViewBase, IDisposable, IReleasable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);

        " + viewImplementation + @"
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateCallingDefaultInterfaceMethodCallingBase_NoDiagnostic()
    {
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing) => ((MvvmComponentBase<TestViewModel>)this).Dispose();
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => ((IReleasable)this).Dispose(true);
    }

    public class MyView : MyViewBase, IDisposable, IReleasable
    {
        void IDisposable.Dispose() => Dispose(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("public new virtual void Dispose(bool disposing) { }", "public override void Dispose(bool disposing) => base.Dispose();", false)]
    [InlineData("public new virtual void Dispose(bool disposing) => base.Dispose();", "public override void Dispose(bool disposing) { }", true)]
    public async Task InterfaceCallToVirtualImplementation_FollowsViewOverride(string intermediateImplementation, string viewOverride, bool isReported)
    {
        // A class can override the virtual method that implements the interface, so the call runs the most derived override
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing);
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>, IReleasable
    {
        public void Dispose(int code) => ((IReleasable)this).Dispose(true);

        " + intermediateImplementation + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);

        " + viewOverride + @"
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task IntermediateCallingThroughUserDefinedConversionOfThis_ReportsDiagnostic()
    {
        // A user-defined conversion gives another object, so its disposal is not the disposal of the View
        var test = CreateSource(@"
    public class MyOther : MvvmComponentBase<TestViewModel>
    {
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public static explicit operator MyOther(MyViewBase view) => new MyOther();

        public void Dispose(int code) => ((MyOther)this).Dispose();
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task IntermediateWithRefReturnArrowBody_TreatsDisposingAsUnknown()
    {
        // The data flow analysis of a ref expression does not succeed, so disposing counts as written
        var test = CreateSource(@"
    public class MyInnerBase : MvvmComponentBase<TestViewModel>
    {
        protected ref bool Dispose(bool disposing, ref bool state)
        {
            base.Dispose(disposing);
            return ref state;
        }
    }

    public class MyViewBase : MyInnerBase
    {
        private bool _state;

        public ref bool Dispose(bool disposing, int code = 0) => ref Dispose(disposing, ref _state);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateTakingAddressOfDisposing_TreatsDisposingAsUnknown()
    {
        var test = VerifyCS.CreateTest();
        test.TestCode = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual unsafe void Dispose(bool disposing)
        {
            bool* pointer = &disposing;
            base.Dispose(disposing);
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(false);
    }");
        test.SolutionTransforms.Add((solution, projectId) =>
        {
            var options = (CSharpCompilationOptions)solution.GetProject(projectId)!.CompilationOptions!;
            return solution.WithProjectCompilationOptions(projectId, options.WithAllowUnsafe(true));
        });

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("this?.Dispose(force: code);")]
    [InlineData("((dynamic)this).Dispose(true);")]
    public async Task IntermediateDynamicCallOnThisObject_NoDiagnostic(string dynamicCall)
    {
        var test = CreateSource(@"
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(bool disposing = true, int force = 0) => base.Dispose(disposing);
    }

    public class MyViewBase : MyHidingBase
    {
        protected new virtual void Dispose(bool disposing)
        {
            dynamic code = 1;
            " + dynamicCall + @"
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task IntermediateCallingInterfaceThatNoClassImplements_NoDiagnostic()
    {
        // The cast fails at run time, so the analyzer cannot know the method and the call counts
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing);
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => ((IReleasable)this).Dispose(true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);

        public new void Dispose() => Dispose(true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose();

        protected override void Dispose(bool disposing) => Release(disposing);

        private void Release(bool disposing) => base.Dispose(disposing);
    }")]
    [InlineData(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public new void Dispose() => Dispose(true);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose();

        protected override void Dispose(bool disposing) => Cleanup();

        private void Cleanup() => base.Dispose(true);
    }")]
    [InlineData(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.Dispose() => Cleanup();

        private void Cleanup() => base.Dispose();
    }")]
    [InlineData(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.Dispose() => Log(false);

        private void Log(bool verbose) => base.Dispose(true);
    }")]
    public async Task HelperWithOtherNameReachingBase_NoDiagnostic(string types)
    {
        // A call on this object is followed whatever its name, when the method that runs has a body in this compilation
        await VerifyCS.VerifyAnalyzerAsync(CreateSource(types));
    }

    [Theory]
    [InlineData(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Cleanup();

        private void Cleanup()
        {
            StateHasChanged();
            _ = InvokeAsync(() => { });
        }
    }")]
    [InlineData(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Release(false);

        private void Release(bool disposing) => base.Dispose(disposing);
    }")]
    [InlineData(@"
    public abstract class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Cleanup();

        protected abstract void Cleanup();
    }")]
    [InlineData(@"
    public interface IRelease<T>
    {
        void Cleanup();
    }

    public class MyViewBase<T> : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => ((IRelease<T>)this).Cleanup();
    }

    public class MyView : MyViewBase<int>, IDisposable, IRelease<int>, IRelease<string>
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(1);

        void IRelease<int>.Cleanup() { }

        void IRelease<string>.Cleanup() { }
    }")]
    [InlineData(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => First();

        private void First() => Second();

        private void Second() => First();
    }")]
    public async Task HelperWithOtherNameNotReachingBase_ReportsDiagnostic(string types)
    {
        // A call with another name counts only through a body that the analyzer can see
        await VerifyCS.VerifyAnalyzerAsync(CreateSource(types), ExpectedOnMyView());
    }

    [Fact]
    public async Task CastOfThisThroughObjectToUnconstrainedTypeParameter_IsThisObject()
    {
        // The conversion from object to T is not user-defined, so it gives the same object or throws
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing);
    }

    public class MyViewBase : MvvmComponentBase<TestViewModel>, IReleasable
    {
        public void Dispose<T>(int code) where T : IReleasable => ((T)(object)this).Dispose(true);

        public new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose<IReleasable>(1);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData("public void Add(int item) => base.Dispose(true);")]
    [InlineData("public void Add(int item) => Release(); private void Release() => base.Dispose(true);")]
    public async Task CollectionInitializerAddOnOtherMvvmObject_ReportsDiagnostic(string addMembers)
    {
        // The Add calls of a collection initializer run on the new object, not on this object
        var test = CreateSource(@"
    public class MyBag : MvvmComponentBase<TestViewModel>, System.Collections.IEnumerable
    {
        " + addMembers + @"

        public System.Collections.IEnumerator GetEnumerator() => throw new NotSupportedException();
    }

    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}()
        {
            _ = new MyBag { 1 };
        }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task DynamicCallWithOtherName_ReportsDiagnostic()
    {
        // A dynamic call has no bound method, so it counts only with the name of the disposal method
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => ((dynamic)this).Cleanup();

        public void Cleanup() => base.Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData("void Cleanup();", "void IReleasable.Cleanup() => base.Dispose(true);", false)]
    [InlineData("void Cleanup();", "void IReleasable.Cleanup() { }", true)]
    [InlineData("void Release(); void Cleanup() => Release();", "public void Release() => base.Dispose(true);", false)]
    [InlineData("void Release(); void Cleanup() => Release();", "public void Release() { }", true)]
    public async Task HelperWithOtherNameThroughInterface_FollowsViewImplementation(string interfaceMembers, string viewMembers, bool isReported)
    {
        // The interface call runs the View's explicit implementation or the default interface method, which calls the View
        var test = CreateSource(@"
    public interface IReleasable
    {
        " + interfaceMembers + @"
    }

    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable, IReleasable
    {
        void IDisposable.{|#0:Dispose|}() => ((IReleasable)this).Cleanup();

        " + viewMembers + @"
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task ConditionalAccessOnField_IsNotThisObject()
    {
        // The receiver of _cts?.Dispose() is the field, so the only call does not reach the base
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        private readonly System.Threading.CancellationTokenSource _cts = new();

        void IDisposable.{|#0:Dispose|}()
        {
            _cts?.Dispose();
        }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Theory]
    [InlineData("Dispose(disposing, 0);")]
    [InlineData("_ = Dispose(disposing, 0);")]
    public async Task DiscardedCallToIterator_CountsLikeOtherCalls(string iteratorCall)
    {
        // Known limit: the analyzer does not know that a discarded iterator call never runs its body
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        protected System.Collections.Generic.IEnumerable<int> Dispose(bool disposing, int code)
        {
            base.Dispose(disposing);
            yield return 1;
        }

        protected new virtual void Dispose(bool disposing)
        {
            " + iteratorCall + @"
        }
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task GenericInterfaceWithoutExactImplementation_FollowsUnknownBodyRule()
    {
        // Known limit: the exact lookup finds no method for IRelease<T>, so the call counts with its disposal name
        var test = CreateSource(@"
    public interface IRelease<T>
    {
        void Dispose(bool disposing);
    }

    public class MyViewBase<T> : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => ((IRelease<T>)this).Dispose(true);
    }

    public class MyView : MyViewBase<int>, IDisposable, IRelease<int>
    {
        void IDisposable.Dispose() => Dispose(1);

        void IRelease<int>.Dispose(bool disposing) { }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task DowncastOfThis_KeepsViewAsStartType()
    {
        // Known limit: the virtual call after the cast still starts from MyView, whose inherited method reaches the base
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        public void Dispose(int code) => ((MySealedView)this).Dispose(true);

        protected new virtual void Dispose(bool disposing) => base.Dispose(disposing);
    }

    public abstract class MyView : MyViewBase, IDisposable
    {
        void IDisposable.Dispose() => Dispose(1);
    }

    public sealed class MySealedView : MyView
    {
        protected override void Dispose(bool disposing) { }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task ConversionFromDynamicWithUserDefinedOperator_IsNotDetected()
    {
        // Known limit: at run time the conversion runs the operator of MyProxy, but the analyzer takes the receiver as this object
        var test = CreateSource(@"
    public interface IReleasable
    {
        void Dispose(bool disposing);
    }

    public struct MyProxy : IReleasable
    {
        public static explicit operator MyProxy(MyView view) => default;

        public void Dispose(bool disposing) { }
    }

    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable, IReleasable
    {
        void IDisposable.Dispose() => ((IReleasable)(MyProxy)(dynamic)this).Dispose(true);

        void IReleasable.Dispose(bool disposing) => base.Dispose(disposing);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(30, true)]
    public async Task ChainOfHelpersWithoutBase_CountsAtDepthLimit(int helperCount, bool isReported)
    {
        // Known limit: the search stops at a depth of 64 methods, and the call at that depth counts
        var helpers = string.Concat(Enumerable.Range(1, helperCount)
            .Select(index => $"private void Step{index}() => Step{index + 1}(); "));
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Step1();

        " + helpers + @"

        private void Step" + (helperCount + 1) + @"() { }
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task CallThroughLocalThatHoldsThis_IsNotFollowed()
    {
        // Known limit: the receiver of self.Cleanup() is a local, so the call is not followed and the View is reported
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}()
        {
            var self = this;
            self.Cleanup();
        }

        private void Cleanup() => base.Dispose(true);
    }");

        await VerifyCS.VerifyAnalyzerAsync(test, ExpectedOnMyView());
    }

    [Fact]
    public async Task VirtualCallInsideMvvmBase_IsNotFollowed()
    {
        // Known limit: the MVVM base Dispose() calls the virtual Dispose(true), but the analyzer does not follow that call
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.Dispose() => base.Dispose();

        protected override void Dispose(bool disposing) { }
    }");

        await VerifyCS.VerifyAnalyzerAsync(test);
    }

    [Fact]
    public async Task HelperWithOtherNameInReferencedProject_ReportsDiagnostic()
    {
        // Known limit: ReleaseResources() has no body in this compilation and another name, so it does not count
        var test = new CSharpAnalyzerTest<ViewDisposalBypassAnalyzer, DefaultVerifier>
        {
            ReferenceAssemblies = AnalyzerTestReferenceAssemblies.Net100,
            TestCode = @"
using System;

namespace TestNamespace
{
    public class MyView : Library.MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => ReleaseResources();
    }
}"
        };
        var library = test.TestState.AdditionalProjects["Library"];
        library.Sources.Add(TestCode.BlazingMvvmStubs);
        library.Sources.Add(@"
namespace Library
{
    public class TestViewModel : Blazing.Mvvm.ComponentModel.ViewModelBase
    {
    }

    public class MyViewBase : Blazing.Mvvm.Components.MvvmComponentBase<TestViewModel>
    {
        protected void ReleaseResources() => base.Dispose(true);
    }
}");
        test.TestState.AdditionalProjectReferences.Add("Library");
        test.ExpectedDiagnostics.Add(ExpectedOnMyView());

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("void IDisposable.Dispose() => base.Dispose();", false)]
    [InlineData("void IDisposable.{|#1:Dispose|}() { }", true)]
    public async Task DisposeAsyncReachingBaseDisposeThroughSyncImplementation_CountsBaseDispose(string syncImplementation, bool isReported)
    {
        // Any disposal method of the MVVM base runs its cleanup, also when the View's entry method is DisposeAsync
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable, IAsyncDisposable
    {
        async ValueTask IAsyncDisposable.{|#0:DisposeAsync|}()
        {
            try
            {
                await base.DisposeAsyncCore();
            }
            finally
            {
                Release();
            }
        }

        private void Release() => ((IDisposable)this).Dispose();

        " + syncImplementation + @"
    }");

        DiagnosticResult[] expected = isReported
            ?
            [
                new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", "IAsyncDisposable", "MvvmComponentBase"),
                new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(1).WithArguments("MyView", "IDisposable", "MvvmComponentBase")
            ]
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("{ }", true)]
    [InlineData("{ base.Dispose(); }", false)]
    public async Task PartialDisposeMethodOnView_ChecksImplementingPart(string body, bool isReported)
    {
        var test = CreateSource(@"
    public partial class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        public new partial void Dispose();

        public new partial void {|#0:Dispose|}() " + body + @"
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("private const bool Disposing = false;", "base.Dispose(Disposing)", true)]
    [InlineData("private const bool Disposing = true;", "base.Dispose(Disposing)", false)]
    [InlineData("", "base.Dispose(!true)", true)]
    [InlineData("", "base.Dispose(!false)", false)]
    [InlineData("", "base.Dispose(default)", true)]
    [InlineData("", "base.Dispose(default(bool))", true)]
    [InlineData("", "base.Dispose(!default(bool))", false)]
    public async Task IntermediatePassingConstantToBaseDisposeBool_ChecksItsValue(string members, string baseCall, bool isReported)
    {
        // A constant false, also when it is not the literal, skips the managed cleanup of the MVVM base
        var test = CreateSource(@"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        " + members + @"

        protected new virtual void Dispose(bool disposing) => " + baseCall + @";
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("=> base.Dispose(disposing);", false)]
    [InlineData("{ }", true)]
    public async Task GenericIntermediate_FollowsItsBaseCall(string body, bool isReported)
    {
        var test = CreateSource(@"
    public class MyViewBase<TViewModel> : MvvmComponentBase<TViewModel>
        where TViewModel : ViewModelBase
    {
        protected new virtual void Dispose(bool disposing) " + body + @"
    }

    public class MyView : MyViewBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("private void Release() => base.Dispose();", false)]
    [InlineData("private void Release() { }", true)]
    public async Task ViewSplitAcrossFiles_FollowsHelperInOtherFile(string helper, bool isReported)
    {
        // The base list and the helper are in one file, and the disposal method is in the other
        var test = VerifyCS.CreateTest();
        test.TestCode = CreateSource(@"
    public partial class MyView
    {
        void IDisposable.{|#0:Dispose|}() => Release();
    }");
        test.TestState.Sources.Add(("MyView.Helpers.cs", @"
using System;
using Blazing.Mvvm.Components;

namespace TestNamespace
{
    public partial class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        " + helper + @"
    }
}"));
        if (isReported)
        {
            test.ExpectedDiagnostics.Add(ExpectedOnMyView());
        }

        await test.RunAsync(TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(@"
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public new ValueTask {|#0:DisposeAsync|}()
        {
            return base.DisposeAsync();
        }
    }", false)]
    [InlineData(@"
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public new ValueTask {|#0:DisposeAsync|}()
        {
            return ValueTask.CompletedTask;
        }
    }", true)]
    [InlineData(@"
    public class MyViewBase : MvvmOwningComponentBase<TestViewModel>
    {
        protected ValueTask ReleaseAsync()
        {
            return base.DisposeAsync();
        }
    }

    public class MyView : MyViewBase, IAsyncDisposable
    {
        public new ValueTask {|#0:DisposeAsync|}() => ReleaseAsync();
    }", false)]
    [InlineData(@"
    public class MyViewBase : MvvmOwningComponentBase<TestViewModel>
    {
        protected ValueTask ReleaseAsync()
        {
            return ValueTask.CompletedTask;
        }
    }

    public class MyView : MyViewBase, IAsyncDisposable
    {
        public new ValueTask {|#0:DisposeAsync|}() => ReleaseAsync();
    }", true)]
    public async Task ReturningBaseDisposeAsync_CountsBaseCall(string types, bool isReported)
    {
        var test = CreateSource(types);

        DiagnosticResult[] expected = isReported
            ? [new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", "IAsyncDisposable", "MvvmOwningComponentBase")]
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("MvvmComponentBase<TestViewModel>", "protected override void Dispose(bool disposing) { }", false)]
    [InlineData("MvvmComponentBase<TestViewModel>, IDisposable", "protected override void Dispose(bool disposing) { }\n\n        void IDisposable.{|#0:Dispose|}() => Dispose(true);", true)]
    [InlineData("MvvmComponentBase<TestViewModel>", "protected override ValueTask DisposeAsyncCore() => default;", false)]
    [InlineData("MvvmComponentBase<TestViewModel>, IAsyncDisposable", "protected override ValueTask DisposeAsyncCore() => default;\n\n        ValueTask IAsyncDisposable.{|#0:DisposeAsync|}() => DisposeAsyncCore();", true)]
    public async Task OverrideSkippingBase_IsReportedOnlyWhenViewReimplementsDisposal(string baseList, string members, bool isReported)
    {
        // The rule checks re-implemented disposal interfaces only. An override of Dispose(bool) or DisposeAsyncCore
        // that skips the base is out of scope, until a re-implemented disposal method runs it
        var test = CreateSource(@"
    public class MyView : " + baseList + @"
    {
        " + members + @"
    }");

        var interfaceName = baseList.EndsWith("IAsyncDisposable", StringComparison.Ordinal) ? "IAsyncDisposable" : "IDisposable";
        DiagnosticResult[] expected = isReported
            ? [new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", interfaceName, "MvvmComponentBase")]
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("((MvvmComponentBase<TestViewModel>)this).Dispose()", false)]
    [InlineData("((IDisposable)this).Dispose()", true)]
    public async Task ViewCallingBaseDisposeThroughCastOfThis_FollowsCall(string call, bool isReported)
    {
        // The cast to the MVVM base binds to its Dispose(), which runs the cleanup.
        // The cast to IDisposable runs this method again, so the cleanup never runs
        var test = CreateSource(@"
    public class MyView : MvvmComponentBase<TestViewModel>, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => " + call + @";
    }");

        DiagnosticResult[] expected = isReported ? [ExpectedOnMyView()] : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("MvvmComponentBase", "public async ValueTask {|#0:DisposeAsync|}()", "((IDisposable)this).Dispose();", false)]
    [InlineData("MvvmComponentBase", "public async ValueTask {|#0:DisposeAsync|}()", "", true)]
    [InlineData("MvvmLayoutComponentBase", "public async ValueTask {|#0:DisposeAsync|}()", "((IDisposable)this).Dispose();", false)]
    [InlineData("MvvmLayoutComponentBase", "public async ValueTask {|#0:DisposeAsync|}()", "", true)]
    public async Task ViewDisposeAsyncCallingInheritedDisposeThroughInterfaceCast_CountsBaseDispose(string mvvmBase, string declaration, string call, bool isReported)
    {
        // The View does not implement IDisposable itself, so the cast call runs the Dispose method of the MVVM base
        var test = CreateSource(@"
    public class MyView : " + mvvmBase + @"<TestViewModel>, IAsyncDisposable
    {
        " + declaration + @"
        {
            await Task.Yield();
            " + call + @"
        }
    }");

        DiagnosticResult[] expected = isReported
            ? [new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", "IAsyncDisposable", mvvmBase)]
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Theory]
    [InlineData("Dispose(true);", false)]
    [InlineData("", true)]
    public async Task OwningViewDisposeAsyncCallingDisposeBool_CountsBaseDispose(string call, bool isReported)
    {
        // Dispose(true) runs the Dispose(bool) override of MvvmOwningComponentBase, which releases the View
        var test = CreateSource(@"
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public new async ValueTask {|#0:DisposeAsync|}()
        {
            " + call + @"
            await Task.Yield();
        }
    }");

        DiagnosticResult[] expected = isReported
            ? [new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed).WithLocation(0).WithArguments("MyView", "IAsyncDisposable", "MvvmOwningComponentBase")]
            : [];
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    [Fact]
    public async Task OwningViewDisposeAsyncCallingInheritedDisposeThroughInterfaceCast_ReportsDiagnostic()
    {
        // Known limit: the cast call runs IDisposable.Dispose of OwningComponentBase, which is not an MVVM base and has no
        // source here. So the call does not count, although that method calls the Dispose(bool) of MvvmOwningComponentBase
        var test = CreateSource(@"
    public class MyView : MvvmOwningComponentBase<TestViewModel>, IAsyncDisposable
    {
        public new async ValueTask {|#0:DisposeAsync|}()
        {
            await Task.Yield();
            ((IDisposable)this).Dispose();
        }
    }");

        var expected = new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IAsyncDisposable", "MvvmOwningComponentBase");
        await VerifyCS.VerifyAnalyzerAsync(test, expected);
    }

    private const string IntOverloadCallingBase = "public void Dispose(bool disposing = true, int force = 0) => base.Dispose(disposing);";
    private const string IntOverloadSkippingBase = "public void Dispose(bool disposing = true, int force = 0) { }";
    private const string BoolOverloadCallingBase = "public void Dispose(bool disposing = true, bool force = false) => base.Dispose(disposing);";
    private const string BoolOverloadSkippingBase = "public void Dispose(bool disposing = true, bool force = false) { }";
    private const string ObjectOverloadCallingBase = "public void Dispose(bool disposing = true, object force = null) => base.Dispose(disposing);";

    private const string ObjectOverloadSkippingBase = "public void Dispose(bool disposing = true, object force = null) { }";
    private const string ComparableOverloadCallingBase = "public void Dispose(bool disposing = true, IComparable force = null) => base.Dispose(disposing);";

    private const string ParamsOverloadCallingBase = "public void Dispose(bool disposing = true, params bool[] force) => base.Dispose(disposing);";
    private const string ParamsOverloadSkippingBase = "public void Dispose(bool disposing = true, params bool[] force) { }";

    private static string CreateTiedOverloadChainSource(int levelCount)
    {
        var derivedLevels = string.Concat(Enumerable.Range(1, levelCount - 1).Select(level => @"

    public class MyLevel" + level + " : MyLevel" + (level - 1) + @"
    {
        public new void Dispose(bool disposing = true, int force = 0) => base.Dispose(force: _flag);

        public new void Dispose(bool disposing = true, bool force = false) => base.Dispose(force: _flag);
    }"));

        return @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyLevel0 : MvvmComponentBase<TestViewModel>
    {
        protected bool _flag = true;

        " + IntOverloadSkippingBase + @"

        " + BoolOverloadSkippingBase + @"
    }" + derivedLevels + @"

    public class MyViewBase : MyLevel" + (levelCount - 1) + @"
    {
        protected new virtual void Dispose(bool disposing) => base.Dispose(force: _flag);
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";
    }

    private static string CreateSource(string types)
        => @"
using System;
using System.Threading.Tasks;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{" + types + @"

    public class TestViewModel : ViewModelBase
    {
    }
}";

    private static string CreateWritingIntermediate(string statement)
        => @"
    public class MyViewBase : MvvmComponentBase<TestViewModel>
    {
        private bool _flag = true;

        protected new virtual void Dispose(bool disposing)
        {
            " + statement + @"
            base.Dispose(disposing);
        }

        private static void Set(ref bool value) => value = true;

        private static void Get(out bool value) => value = true;

        private static void Read(in bool value)
        {
        }
    }";

    private static DiagnosticResult ExpectedOnMyView()
        => new DiagnosticResult(DiagnosticDescriptors.ViewDisposalBypassed)
            .WithLocation(0)
            .WithArguments("MyView", "IDisposable", "MvvmComponentBase");

    private static string CreateTiedOverloadsSource(string firstOverload, string secondOverload, bool isReversed, string callerMembers)
        => @"
using System;
using Blazing.Mvvm.Components;
using Blazing.Mvvm.ComponentModel;

namespace TestNamespace
{
    public class MyHidingBase : MvvmComponentBase<TestViewModel>
    {
        " + (isReversed ? secondOverload : firstOverload) + @"

        " + (isReversed ? firstOverload : secondOverload) + @"
    }

    public class MyViewBase : MyHidingBase
    {
        " + callerMembers + @"
    }

    public class MyView : MyViewBase, IDisposable
    {
        void IDisposable.{|#0:Dispose|}() => Dispose(true);
    }

    public class TestViewModel : ViewModelBase
    {
    }
}";
}
