using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using MethodKey = (Microsoft.CodeAnalysis.IMethodSymbol Method, bool? Disposing);

namespace Blazing.Mvvm.Analyzers.Analyzers;

/// <summary>
/// Analyzer that detects a View which bypasses the disposal of its MVVM component base class. A View that implements
/// <c>IAsyncDisposable</c> itself receives the renderer's only disposal call, so the base class cleanup never runs unless the
/// View calls the base <c>DisposeAsync</c>, which only <c>MvvmOwningComponentBase</c> exposes. A View that re-implements
/// <c>IDisposable</c> is reported only when it does not call the base disposal, because the base class then still releases
/// the ViewModel it owns, but never unsubscribes from or deactivates its ViewModel.
/// </summary>
/// <remarks>
/// <para>
/// A base call counts when it is in the method body or in a local function, and not when it is only inside a lambda or
/// anonymous method, which may never run. A View that re-lists a disposal interface is also checked when the method the
/// interface then maps to is declared on an intermediate class, where it hid the base method without implementing anything.
/// </para>
/// <para>
/// The analyzer follows each call on this object to the method that runs, whatever its name, when that method has a body in
/// this compilation. It gets the bound operations of that method from the compiler and checks them in the same way. A call
/// whose body is unknown counts only when it has the name of the disposal method, or is a disposal method of the MVVM base,
/// and does not pass <see langword="false"/> to <c>disposing</c>. The analyzer follows the <c>disposing</c> value through constants and parameter 0 only.
/// </para>
/// <para>
/// Known limits: the analyzer does not follow control flow, calls through locals, properties, delegates or static helpers,
/// or virtual calls inside a method without source. A cast of <c>this</c> does not change the dispatch, and a call to an
/// iterator counts also when its result is not used. A chain of more than 64 methods counts at that depth.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ViewDisposalBypassAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// The maximum number of methods in a row that a search follows. A call at that depth counts.
    /// </summary>
    private const int MaxSearchDepth = 64;

    private static readonly string[] MvvmBaseMetadataNames =
    [
        AnalyzerConstants.TypeNames.MvvmComponentBaseMetadataName,
        AnalyzerConstants.TypeNames.MvvmOwningComponentBaseMetadataName,
        AnalyzerConstants.TypeNames.MvvmLayoutComponentBaseMetadataName
    ];

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticDescriptors.ViewDisposalBypassed);

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        // Razor components are compiled from generated code, which is where @implements and @code members land
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var mvvmBases = MvvmBaseMetadataNames
                .Select(compilationContext.Compilation.GetTypeByMetadataName)
                .Where(type => type is not null)
                .Cast<INamedTypeSymbol>()
                .ToImmutableArray();

            var disposalMethods = new[]
                {
                    GetInterfaceMethod(compilationContext.Compilation, "System.IDisposable", "Dispose"),
                    GetInterfaceMethod(compilationContext.Compilation, "System.IAsyncDisposable", "DisposeAsync")
                }
                .Where(method => method is not null)
                .Cast<IMethodSymbol>()
                .ToImmutableArray();

            if (mvvmBases.IsEmpty || disposalMethods.IsEmpty)
            {
                return;
            }

            compilationContext.RegisterSymbolAction(symbolContext => AnalyzeNamedType(symbolContext, mvvmBases, disposalMethods), SymbolKind.NamedType);
            compilationContext.RegisterOperationBlockAction(blockContext => AnalyzeDisposalBlock(blockContext, mvvmBases, disposalMethods));
        });
    }

    /// <summary>
    /// Reports the cases that have no body of their own to inspect: an abstract <c>DisposeAsync</c> implementation, and an
    /// interface the View re-lists that maps to a method declared on an intermediate class.
    /// </summary>
    private static void AnalyzeNamedType(SymbolAnalysisContext context, ImmutableArray<INamedTypeSymbol> mvvmBases, ImmutableArray<IMethodSymbol> disposalMethods)
    {
        var namedType = (INamedTypeSymbol)context.Symbol;
        if (namedType.TypeKind != TypeKind.Class || FindMvvmBase(namedType, mvvmBases) is not { } mvvmBase)
        {
            return;
        }

        foreach (var interfaceMethod in disposalMethods)
        {
            if (namedType.FindImplementationForInterfaceMember(interfaceMethod) is not IMethodSymbol implementation)
            {
                continue;
            }

            if (SymbolEqualityComparer.Default.Equals(implementation.ContainingType, namedType))
            {
                // A method with a body is checked by AnalyzeDisposalBlock
                if (implementation.IsAbstract && interfaceMethod.Name == "DisposeAsync")
                {
                    Report(context.ReportDiagnostic, implementation.Locations, namedType, interfaceMethod, mvvmBase);
                }

                continue;
            }

            // Skip a method that was already checked as an implementation on the class that declares it, one from metadata,
            // and a mapping inherited from the base class, which is reported once on the class that re-listed the interface
            if (implementation.DeclaringSyntaxReferences.IsEmpty
                || SymbolEqualityComparer.Default.Equals(implementation.ContainingType.FindImplementationForInterfaceMember(interfaceMethod), implementation)
                || SymbolEqualityComparer.Default.Equals(namedType.BaseType?.FindImplementationForInterfaceMember(interfaceMethod), implementation))
            {
                continue;
            }

            var search = new BaseDisposalSearch(context.Compilation, mvvmBases, namedType, interfaceMethod.Name, context.CancellationToken);
            if (!ReachesMvvmBaseDisposal(implementation, disposing: null, search))
            {
                Report(context.ReportDiagnostic, namedType.Locations, namedType, interfaceMethod, mvvmBase);
            }
        }
    }

    private static void AnalyzeDisposalBlock(OperationBlockAnalysisContext context, ImmutableArray<INamedTypeSymbol> mvvmBases, ImmutableArray<IMethodSymbol> disposalMethods)
    {
        // An implicit implementation shares the interface method's name, and an explicit one lists the interface method
        if (context.OwningSymbol is not IMethodSymbol method
            || (method.Name is not ("Dispose" or "DisposeAsync") && method.ExplicitInterfaceImplementations.IsEmpty)
            || FindMvvmBase(method.ContainingType, mvvmBases) is not { } mvvmBase)
        {
            return;
        }

        foreach (var interfaceMethod in disposalMethods)
        {
            // The interface maps to the defining part of a partial method, and the block belongs to the implementing part
            if (method.ContainingType.FindImplementationForInterfaceMember(interfaceMethod) is not IMethodSymbol implementation
                || !SymbolEqualityComparer.Default.Equals(implementation.PartialImplementationPart ?? implementation, method.PartialImplementationPart ?? method))
            {
                continue;
            }

            var search = new BaseDisposalSearch(context.Compilation, mvvmBases, method.ContainingType, interfaceMethod.Name, context.CancellationToken);

            // The block under analysis has a semantic model already, so the View's own methods in its file need no new model
            foreach (var block in context.OperationBlocks)
            {
                if (block.SemanticModel is { } semanticModel)
                {
                    search.SemanticModels[semanticModel.SyntaxTree] = semanticModel;
                }
            }

            var callsBaseDisposal = context.OperationBlocks
                .SelectMany(DescendantsOutsideLambdas)
                .Any(operation => IsBaseDisposalCall(operation, method, callerDisposing: null, search));

            if (!callsBaseDisposal)
            {
                Report(context.ReportDiagnostic, method.Locations, method.ContainingType, interfaceMethod, mvvmBase);
            }
        }
    }

    /// <summary>
    /// Enumerates an operation and its descendants in source order. The walk skips the bodies of lambdas and anonymous
    /// methods, which may never run. It uses a stack, not recursion, so a deep expression does not use the thread's stack.
    /// </summary>
    private static IEnumerable<IOperation> DescendantsOutsideLambdas(IOperation operation)
    {
        var pending = new Stack<IOperation>();
        pending.Push(operation);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            yield return current;

            // The last child goes on the stack first, so that the first child comes out first
            foreach (var child in current.ChildOperations.Reverse())
            {
                if (child is not IAnonymousFunctionOperation)
                {
                    pending.Push(child);
                }
            }
        }
    }

    /// <summary>
    /// Determines whether an operation is a call on this object that runs the MVVM base class's disposal. A dynamic call has
    /// no bound method, so it counts when it has the name of the disposal method, for all arguments.
    /// </summary>
    /// <param name="operation">The operation to check.</param>
    /// <param name="caller">The method that contains the operation.</param>
    /// <param name="callerDisposing">The known value of parameter 0 of <paramref name="caller"/>, or <see langword="null"/>.</param>
    /// <param name="search">The search that the check is part of.</param>
    private static bool IsBaseDisposalCall(IOperation operation, IMethodSymbol caller, bool? callerDisposing, BaseDisposalSearch search)
        => operation switch
        {
            IInvocationOperation invocation => IsThisObject(invocation.Instance, invocation)
                && InvocationReachesMvvmBaseDisposal(invocation, caller, callerDisposing, search),
            IDynamicInvocationOperation { Operation: IDynamicMemberReferenceOperation member } dynamicInvocation
                => member.MemberName == search.DisposalMethodName && IsThisObject(member.Instance, dynamicInvocation),
            _ => false
        };

    /// <summary>
    /// Determines whether an invocation on this object reaches the MVVM base class's disposal. When the method that runs (see
    /// <see cref="FindCalledMethod"/>) has a body in this compilation, the search checks that body with the value that the
    /// call passes to <c>disposing</c>. Otherwise the call counts only when it has the name of the disposal method, or is a
    /// disposal method of the MVVM base, and does not pass <see langword="false"/>. So a framework call such as
    /// <c>StateHasChanged</c> does not count.
    /// </summary>
    /// <param name="invocation">The invocation on this object.</param>
    /// <param name="caller">The method that contains the invocation.</param>
    /// <param name="callerDisposing">The known value of parameter 0 of <paramref name="caller"/>, or <see langword="null"/>.</param>
    /// <param name="search">The search that the check is part of.</param>
    private static bool InvocationReachesMvvmBaseDisposal(IInvocationOperation invocation, IMethodSymbol caller, bool? callerDisposing, BaseDisposalSearch search)
    {
        var disposing = FindPassedDisposing(invocation, caller, callerDisposing, search);
        var calledMethod = FindCalledMethod(invocation, search);
        if (calledMethod is not null && HasKnownBody(calledMethod, search))
        {
            return ReachesMvvmBaseDisposal(calledMethod, disposing, search);
        }

        // Any disposal method of the MVVM base runs its cleanup, also when the View's disposal method has the other name.
        // Use the method that runs: for ((IDisposable)this).Dispose(), the bound method is on IDisposable, not on the MVVM base
        var target = invocation.TargetMethod;
        var runMethod = calledMethod ?? target;
        var isMvvmBaseDisposal = IsMvvmBase(runMethod.ContainingType, search.MvvmBases) && runMethod.Name is "Dispose" or "DisposeAsync";
        return (target.Name == search.DisposalMethodName || isMvvmBaseDisposal) && disposing != false;
    }

    /// <summary>
    /// Determines whether a receiver is this object: <c>this</c>, <c>base</c> or no receiver, also through <c>this?.</c> and
    /// through a conversion that is not user-defined, such as a cast or <c>as</c>. The receiver of an initializer, such as
    /// <c>Add</c> in <c>new MyBag { 1 }</c>, is the new object.
    /// </summary>
    /// <param name="receiver">The receiver of the call.</param>
    /// <param name="call">The call, to find the conditional access when the receiver is <c>?.</c>.</param>
    private static bool IsThisObject(IOperation? receiver, IOperation call)
    {
        receiver = FindAccessedReceiver(receiver, call);
        while (receiver is IConversionOperation { Conversion.IsUserDefined: false } conversion)
        {
            receiver = conversion.Operand;
        }

        return receiver is IInstanceReferenceOperation { ReferenceKind: InstanceReferenceKind.ContainingTypeInstance };
    }

    /// <summary>
    /// Finds the operation that gives the object of a call. For <c>a?.Dispose()</c>, the receiver of the call is a placeholder,
    /// and the object is <c>a</c>: the part before <c>?.</c> of the nearest conditional access whose part after <c>?.</c>
    /// holds the call.
    /// </summary>
    /// <param name="receiver">The receiver of the call.</param>
    /// <param name="call">The call.</param>
    private static IOperation? FindAccessedReceiver(IOperation? receiver, IOperation call)
    {
        if (receiver is not IConditionalAccessInstanceOperation)
        {
            return receiver;
        }

        var current = call;
        var parent = call.Parent;
        while (parent is not null && (parent is not IConditionalAccessOperation conditionalAccess || conditionalAccess.WhenNotNull != current))
        {
            current = parent;
            parent = parent.Parent;
        }

        return (parent as IConditionalAccessOperation)?.Operation;
    }

    /// <summary>
    /// Finds the method that an invocation on this object runs. A call on <c>base</c>, or a call that is not virtual, runs the
    /// bound method. A virtual call runs the most derived override of the same virtual slot in the View type. An interface
    /// call runs the View type's implementation, with the same rule.
    /// </summary>
    /// <param name="invocation">The invocation on this object.</param>
    /// <param name="search">The search that gives the View type.</param>
    /// <returns>The method, or <see langword="null"/> when the View type does not implement the interface method.</returns>
    private static IMethodSymbol? FindCalledMethod(IInvocationOperation invocation, BaseDisposalSearch search)
    {
        var target = invocation.TargetMethod;
        if (!invocation.IsVirtual)
        {
            return target;
        }

        if (target.ContainingType.TypeKind == TypeKind.Interface)
        {
            return search.ViewType.FindImplementationForInterfaceMember(target) is IMethodSymbol implementation
                ? FindMostDerivedOverride(implementation, search.ViewType)
                : null;
        }

        return FindMostDerivedOverride(target, search.ViewType);
    }

    /// <summary>
    /// Finds the first method of the virtual slot of <paramref name="method"/> from <paramref name="viewType"/> upward. A
    /// <see langword="new"/> method with the same signature is another slot.
    /// </summary>
    /// <param name="method">A method of the slot.</param>
    /// <param name="viewType">The type of the View.</param>
    private static IMethodSymbol FindMostDerivedOverride(IMethodSymbol method, INamedTypeSymbol viewType)
    {
        var slot = FindVirtualSlot(method);
        for (var type = viewType; type is not null; type = type.BaseType)
        {
            foreach (var candidate in type.GetMembers(method.Name).OfType<IMethodSymbol>())
            {
                if (SymbolEqualityComparer.Default.Equals(FindVirtualSlot(candidate), slot))
                {
                    return candidate;
                }
            }
        }

        return method;
    }

    /// <summary>
    /// Finds the virtual slot of a method: the declaration of the first method that it overrides, through all its overrides.
    /// </summary>
    /// <param name="method">The method.</param>
    private static IMethodSymbol FindVirtualSlot(IMethodSymbol method)
    {
        while (method.OverriddenMethod is { } overriddenMethod)
        {
            method = overriddenMethod;
        }

        return method.OriginalDefinition;
    }

    /// <summary>
    /// Determines whether a method runs the MVVM base class's cleanup when its <c>disposing</c> parameter receives
    /// <paramref name="disposing"/>. A method without a body in this compilation runs it, except when it receives
    /// <see langword="false"/>. For any other method, the search checks the calls in its body. A method and value that are
    /// already on the active path do not run the cleanup through that call, so a cycle stops. A call at a depth of
    /// <see cref="MaxSearchDepth"/> counts.
    /// </summary>
    /// <param name="method">The method to check.</param>
    /// <param name="disposing">The value that parameter 0 of <paramref name="method"/> receives, or <see langword="null"/>.</param>
    /// <param name="search">The search that the check is part of.</param>
    private static bool ReachesMvvmBaseDisposal(IMethodSymbol method, bool? disposing, BaseDisposalSearch search)
    {
        if (!HasKnownBody(method, search))
        {
            return disposing != false;
        }

        var definition = GetImplementationPart(method);
        MethodKey key = (definition, disposing);
        if (search.FinishedResults.TryGetValue(key, out var isReached))
        {
            return isReached;
        }

        if (search.ActivePath.Count >= MaxSearchDepth)
        {
            return true;
        }

        if (!search.ActivePath.Add(key))
        {
            return false;
        }

        isReached = definition.DeclaringSyntaxReferences
            .Where(reference => search.Compilation.ContainsSyntaxTree(reference.SyntaxTree))
            .Any(reference =>
                GetSemanticModel(search, reference.SyntaxTree).GetOperation(reference.GetSyntax(search.CancellationToken), search.CancellationToken) is { } body
                && DescendantsOutsideLambdas(body).Any(operation => IsBaseDisposalCall(operation, definition, disposing, search)));

        search.ActivePath.Remove(key);
        search.FinishedResults[key] = isReached;
        return isReached;
    }

    /// <summary>
    /// Determines whether the analyzer can see the body that a method runs: the method is declared in this compilation, it is
    /// not on an MVVM base class, and it is not abstract.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="search">The search that gives the compilation and the MVVM base classes.</param>
    private static bool HasKnownBody(IMethodSymbol method, BaseDisposalSearch search)
    {
        var implementation = GetImplementationPart(method);
        return !IsMvvmBase(implementation.ContainingType, search.MvvmBases)
            && !implementation.IsAbstract
            && implementation.DeclaringSyntaxReferences.Any(reference => search.Compilation.ContainsSyntaxTree(reference.SyntaxTree));
    }

    /// <summary>
    /// Gets the part of a method that has the body. A call to a partial method binds to its defining part, so for a partial
    /// method this is the implementing part.
    /// </summary>
    /// <param name="method">The method.</param>
    private static IMethodSymbol GetImplementationPart(IMethodSymbol method)
        => method.OriginalDefinition.PartialImplementationPart ?? method.OriginalDefinition;

    /// <summary>
    /// Finds the value that an invocation passes to parameter 0 of its target, when that parameter is a <see cref="bool"/>.
    /// A constant, written or by default, gives its value. A reference to parameter 0 of <paramref name="caller"/>, also
    /// through an identity conversion, gives <paramref name="callerDisposing"/>, but only when the caller cannot write to it.
    /// All other values are unknown.
    /// </summary>
    /// <param name="invocation">The invocation.</param>
    /// <param name="caller">The method that contains the invocation.</param>
    /// <param name="callerDisposing">The known value of parameter 0 of <paramref name="caller"/>, or <see langword="null"/>.</param>
    /// <param name="search">The search that gives the semantic models.</param>
    /// <returns>The value, or <see langword="null"/> when it is unknown or the target has no <c>bool</c> parameter 0.</returns>
    private static bool? FindPassedDisposing(IInvocationOperation invocation, IMethodSymbol caller, bool? callerDisposing, BaseDisposalSearch search)
    {
        var target = invocation.TargetMethod;
        if (target.Parameters.Length == 0 || target.Parameters[0].Type.SpecialType != SpecialType.System_Boolean)
        {
            return null;
        }

        var value = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value;
        while (value is IConversionOperation { Conversion.IsIdentity: true } conversion)
        {
            value = conversion.Operand;
        }

        if (value?.ConstantValue is { HasValue: true, Value: bool constant })
        {
            return constant;
        }

        return callerDisposing is not null
            && value is IParameterReferenceOperation { Parameter: { Ordinal: 0 } parameter }
            && SymbolEqualityComparer.Default.Equals(parameter.ContainingSymbol, caller)
            && !CanWriteTo(caller, parameter, search)
                ? callerDisposing
                : null;
    }

    /// <summary>
    /// Determines whether a method can write to its parameter anywhere in its body, its local functions or its lambdas. The
    /// compiler decides this with a data flow analysis of each body: the parameter is written, or its address is taken. When
    /// the analysis does not succeed, the parameter counts as written.
    /// </summary>
    /// <param name="method">The method, for a partial method its implementing part.</param>
    /// <param name="parameter">The parameter of <paramref name="method"/>.</param>
    /// <param name="search">The search that gives the semantic models.</param>
    private static bool CanWriteTo(IMethodSymbol method, IParameterSymbol parameter, BaseDisposalSearch search)
        => method.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(search.CancellationToken))
            .OfType<BaseMethodDeclarationSyntax>()
            .Select(declaration => (SyntaxNode?)declaration.Body ?? declaration.ExpressionBody?.Expression)
            .Any(body => body is not null && GetSemanticModel(search, body.SyntaxTree).AnalyzeDataFlow(body) is var dataFlow
                && (dataFlow is not { Succeeded: true }
                    || dataFlow.WrittenInside.Contains(parameter, SymbolEqualityComparer.Default)
                    || dataFlow.UnsafeAddressTaken.Contains(parameter, SymbolEqualityComparer.Default)));

    /// <summary>
    /// Gets the semantic model of a syntax tree, and keeps it in the search for the next method in the same tree.
    /// </summary>
    /// <param name="search">The search that keeps the semantic models.</param>
    /// <param name="syntaxTree">A syntax tree of the compilation of <paramref name="search"/>.</param>
    private static SemanticModel GetSemanticModel(BaseDisposalSearch search, SyntaxTree syntaxTree)
    {
        if (!search.SemanticModels.TryGetValue(syntaxTree, out var semanticModel))
        {
            semanticModel = CreateSemanticModel(search.Compilation, syntaxTree);
            search.SemanticModels.Add(syntaxTree, semanticModel);
        }

        return semanticModel;
    }

    [SuppressMessage(
        "MicrosoftCodeAnalysisCorrectness",
        "RS1030:Do not invoke Compilation.GetSemanticModel() method within a diagnostic analyzer",
        Justification = "The analyzer needs the bound operations of another method that a disposal method calls, which the analysis context does not give. It opens a model only for the syntax trees of those methods.")]
    private static SemanticModel CreateSemanticModel(Compilation compilation, SyntaxTree syntaxTree)
        => compilation.GetSemanticModel(syntaxTree);

    private static bool IsMvvmBase(INamedTypeSymbol type, ImmutableArray<INamedTypeSymbol> mvvmBases)
        => mvvmBases.Any(mvvmBase => SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, mvvmBase));

    private static void Report(Action<Diagnostic> reportDiagnostic, ImmutableArray<Location> locations, INamedTypeSymbol view, IMethodSymbol interfaceMethod, INamedTypeSymbol mvvmBase)
        => reportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.ViewDisposalBypassed,
            locations.FirstOrDefault() ?? view.Locations.FirstOrDefault() ?? Location.None,
            view.Name,
            interfaceMethod.ContainingType.Name,
            mvvmBase.Name));

    private static INamedTypeSymbol? FindMvvmBase(INamedTypeSymbol namedType, ImmutableArray<INamedTypeSymbol> mvvmBases)
    {
        for (var current = namedType.BaseType; current is not null; current = current.BaseType)
        {
            foreach (var mvvmBase in mvvmBases)
            {
                if (SymbolEqualityComparer.Default.Equals(current.OriginalDefinition, mvvmBase))
                {
                    return mvvmBase;
                }
            }
        }

        return null;
    }

    private static IMethodSymbol? GetInterfaceMethod(Compilation compilation, string interfaceMetadataName, string methodName)
        => compilation.GetTypeByMetadataName(interfaceMetadataName)?
            .GetMembers(methodName)
            .OfType<IMethodSymbol>()
            .FirstOrDefault();

    /// <summary>
    /// The state of one search for the MVVM base class's disposal (see <see cref="ReachesMvvmBaseDisposal"/>). The search
    /// keeps the methods and values on the active path, the result of each method and value that it finished, and one
    /// semantic model for each syntax tree that it opens.
    /// </summary>
    private sealed class BaseDisposalSearch
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="BaseDisposalSearch"/> class.
        /// </summary>
        /// <param name="compilation">The compilation that contains the View.</param>
        /// <param name="mvvmBases">The MVVM base classes.</param>
        /// <param name="viewType">The type of the View whose disposal the search checks.</param>
        /// <param name="disposalMethodName">The name of the disposal method: <c>Dispose</c> or <c>DisposeAsync</c>.</param>
        /// <param name="cancellationToken">The token to cancel the search.</param>
        public BaseDisposalSearch(Compilation compilation, ImmutableArray<INamedTypeSymbol> mvvmBases, INamedTypeSymbol viewType, string disposalMethodName, CancellationToken cancellationToken)
        {
            Compilation = compilation;
            MvvmBases = mvvmBases;
            ViewType = viewType;
            DisposalMethodName = disposalMethodName;
            CancellationToken = cancellationToken;
        }

        /// <summary>
        /// Gets the compilation that contains the View.
        /// </summary>
        public Compilation Compilation { get; }

        /// <summary>
        /// Gets the MVVM base classes.
        /// </summary>
        public ImmutableArray<INamedTypeSymbol> MvvmBases { get; }

        /// <summary>
        /// Gets the type of the View. A virtual call on this object runs the override that is nearest to this type.
        /// </summary>
        public INamedTypeSymbol ViewType { get; }

        /// <summary>
        /// Gets the name of the disposal method: <c>Dispose</c> or <c>DisposeAsync</c>.
        /// </summary>
        public string DisposalMethodName { get; }

        /// <summary>
        /// Gets the token to cancel the search.
        /// </summary>
        public CancellationToken CancellationToken { get; }

        /// <summary>
        /// Gets the methods, each with the value of its <c>disposing</c> parameter, whose calls the search is following.
        /// </summary>
        public HashSet<MethodKey> ActivePath { get; } = [];

        /// <summary>
        /// Gets the result of each method and value that the search finished: whether the method reaches the base disposal.
        /// </summary>
        public Dictionary<MethodKey, bool> FinishedResults { get; } = [];

        /// <summary>
        /// Gets the semantic model of each syntax tree that the search opened or got from the operation block.
        /// </summary>
        public Dictionary<SyntaxTree, SemanticModel> SemanticModels { get; } = [];
    }
}
