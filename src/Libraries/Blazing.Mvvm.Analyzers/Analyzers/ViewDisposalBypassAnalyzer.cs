using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Blazing.Mvvm.Analyzers.Analyzers;

/// <summary>
/// Analyzer that detects a View which bypasses the disposal of its MVVM component base class. A View that implements
/// <c>IAsyncDisposable</c> itself receives the renderer's only disposal call, so the base class cleanup never runs unless the
/// View calls the base <c>DisposeAsync</c>, which only <c>MvvmOwningComponentBase</c> exposes. A View that re-implements
/// <c>IDisposable</c> is reported only when it does not call the base disposal, because the base class then still releases
/// the ViewModel it owns, but never unsubscribes from or deactivates its ViewModel.
/// </summary>
/// <remarks>
/// A base call counts when it is in the method body or in a local function, and not when it is only inside a lambda or
/// anonymous method, which may never run. A View that re-lists a disposal interface is also checked when the method the
/// interface then maps to is declared on an intermediate class, where it hid the base method without implementing anything.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ViewDisposalBypassAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] MvvmBaseMetadataNames =
    [
        AnalyzerConstants.TypeNames.MvvmComponentBaseMetadataName,
        AnalyzerConstants.TypeNames.MvvmOwningComponentBaseMetadataName,
        AnalyzerConstants.TypeNames.MvvmLayoutComponentBaseMetadataName
    ];

    private static ImmutableHashSet<IMethodSymbol> NoActivePath => ImmutableHashSet.Create<IMethodSymbol>(SymbolEqualityComparer.Default);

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

            if (!ReachesMvvmBaseDisposal(implementation, mvvmBases, NoActivePath, context.CancellationToken))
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
            if (!SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(interfaceMethod), method))
            {
                continue;
            }

            var callsBaseDisposal = context.OperationBlocks
                .SelectMany(DescendantsOutsideLambdas)
                .OfType<IInvocationOperation>()
                .Any(invocation => IsBaseDisposalCall(invocation, method, interfaceMethod.Name, mvvmBases, context.CancellationToken));

            if (!callsBaseDisposal)
            {
                Report(context.ReportDiagnostic, method.Locations, method.ContainingType, interfaceMethod, mvvmBase);
            }
        }
    }

    /// <summary>
    /// Enumerates an operation and its descendants, skipping the bodies of lambdas and anonymous methods, which may never run.
    /// </summary>
    private static IEnumerable<IOperation> DescendantsOutsideLambdas(IOperation operation)
    {
        yield return operation;

        foreach (var child in operation.ChildOperations)
        {
            if (child is IAnonymousFunctionOperation)
            {
                continue;
            }

            foreach (var descendant in DescendantsOutsideLambdas(child))
            {
                yield return descendant;
            }
        }
    }

    /// <summary>
    /// Determines whether an invocation runs the base disposal: a call on the View with no written arguments, or with one
    /// written argument to a <c>Dispose(bool)</c>, where the method the call binds to reaches the MVVM base class's disposal
    /// (see <see cref="ReachesMvvmBaseDisposal"/>). Parameters the call leaves to their default values do not change that, so
    /// a call binding to an overload with extra optional parameters is followed like any other. Excluded are calls on another
    /// object such as a field, the method calling itself, an unrelated overload, and a <c>Dispose(bool)</c> that receives
    /// <see langword="false"/>, written or by default, which skips the managed cleanup.
    /// </summary>
    private static bool IsBaseDisposalCall(IInvocationOperation invocation, IMethodSymbol method, string disposalMethodName, ImmutableArray<INamedTypeSymbol> mvvmBases, CancellationToken cancellationToken)
    {
        var target = invocation.TargetMethod;
        if (target.Name != disposalMethodName
            || invocation.Instance is not IInstanceReferenceOperation
            || SymbolEqualityComparer.Default.Equals(target, method))
        {
            return false;
        }

        var takesDisposingFlag = disposalMethodName == "Dispose"
            && target.Parameters.Length > 0
            && target.Parameters[0].Type.SpecialType == SpecialType.System_Boolean;
        if (takesDisposingFlag
            && invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value.ConstantValue is { HasValue: true, Value: false })
        {
            return false;
        }

        // An omitted optional argument appears as a default-value argument, so only the written ones decide the overload's role
        return invocation.Arguments.Count(argument => argument.ArgumentKind != ArgumentKind.DefaultValue) switch
        {
            0 => ReachesMvvmBaseDisposal(target, mvvmBases, NoActivePath, cancellationToken),
            1 => takesDisposingFlag && ReachesMvvmBaseDisposal(target, mvvmBases, NoActivePath, cancellationToken),
            _ => false
        };
    }

    /// <summary>
    /// Determines whether a disposal method runs the MVVM base class's cleanup: it is declared on an MVVM base class, or on an
    /// intermediate class whose method calls the base disposal in turn. A method an intermediate class declared to hide the
    /// base method, without calling it, does not. A method compiled into another assembly has no source to inspect and is
    /// assumed to reach the base, so a correct View is never reported for it. A method already on
    /// <paramref name="activePath"/> does not reach the base through that call: overloads that call each other in a cycle
    /// reach it only if a method on the cycle calls the base disposal itself.
    /// </summary>
    /// <param name="method">The disposal method to check.</param>
    /// <param name="mvvmBases">The MVVM base classes.</param>
    /// <param name="activePath">The methods whose calls the check is following to reach <paramref name="method"/>.</param>
    /// <param name="cancellationToken">The token to cancel the check.</param>
    private static bool ReachesMvvmBaseDisposal(IMethodSymbol method, ImmutableArray<INamedTypeSymbol> mvvmBases, ImmutableHashSet<IMethodSymbol> activePath, CancellationToken cancellationToken)
    {
        if (IsMvvmBase(method.ContainingType, mvvmBases) || method.DeclaringSyntaxReferences.IsEmpty)
        {
            return true;
        }

        if (activePath.Contains(method))
        {
            return false;
        }

        var pathToCalls = activePath.Add(method);
        return method.DeclaringSyntaxReferences.Any(reference =>
            SyntaxCallsBaseDisposal(reference.GetSyntax(cancellationToken), method, mvvmBases, pathToCalls, cancellationToken));
    }

    /// <summary>
    /// A syntactic version of <see cref="IsBaseDisposalCall"/>, for a method declared on another class, whose operations this
    /// analyzer does not see from the type being analyzed: <c>base.Dispose()</c>, <c>base.DisposeAsync()</c>, or
    /// <c>Dispose(bool)</c> with one argument, positional or named, where the method found for the call reaches the MVVM base
    /// class's disposal. A call that passes <see langword="false"/> to the leading <c>Dispose(bool)</c> parameter of that method
    /// does not count: a literal <see langword="false"/> argument for it, or a <see langword="false"/> default when the call
    /// leaves it out, either with no argument or with a named argument for another parameter. Without argument types the
    /// lookup (see <see cref="FindCallTarget"/>) takes a single argument to be the <see cref="bool"/> of <c>Dispose(bool)</c>,
    /// so a one-argument call that C# binds to another overload is matched to <c>Dispose(bool)</c> instead.
    /// </summary>
    private static bool SyntaxCallsBaseDisposal(SyntaxNode declaration, IMethodSymbol method, ImmutableArray<INamedTypeSymbol> mvvmBases, ImmutableHashSet<IMethodSymbol> activePath, CancellationToken cancellationToken)
        => declaration
            .DescendantNodes(node => node is not AnonymousFunctionExpressionSyntax)
            .OfType<InvocationExpressionSyntax>()
            .Any(invocation =>
            {
                var (receiver, name) = invocation.Expression switch
                {
                    MemberAccessExpressionSyntax memberAccess => (memberAccess.Expression, memberAccess.Name.Identifier.ValueText),
                    IdentifierNameSyntax identifier => ((ExpressionSyntax?)null, identifier.Identifier.ValueText),
                    _ => (null, null)
                };

                if (name != method.Name || receiver is not (null or BaseExpressionSyntax or ThisExpressionSyntax))
                {
                    return false;
                }

                var arguments = invocation.ArgumentList.Arguments;
                var isCandidate = arguments.Count switch
                {
                    // Without arguments only base.X() leaves the method; X() and this.X() would call the method itself
                    0 => receiver is BaseExpressionSyntax,
                    1 => method.Name == "Dispose",
                    _ => false
                };

                var isBaseCall = receiver is BaseExpressionSyntax;
                return isCandidate
                    && FindCallTarget(isBaseCall ? method.ContainingType.BaseType : method.ContainingType, method.Name, arguments.FirstOrDefault(), isPrivateAccessible: !isBaseCall) is { } target
                    && !SymbolEqualityComparer.Default.Equals(target, method)
                    && !PassesFalseToDisposing(target, arguments)
                    && ReachesMvvmBaseDisposal(target, mvvmBases, activePath, cancellationToken);
            });

    /// <summary>
    /// Finds the instance method that a call to <paramref name="name"/> with at most one argument binds to, searching from
    /// <paramref name="type"/> up, as C# does: the most derived class with an applicable method wins, and within it a method
    /// that takes exactly those arguments is preferred over one that relies on optional parameters. Within each of these two
    /// groups, a method whose parameter has the argument's own ref kind is preferred over one whose parameter only accepts it,
    /// so a by-value argument binds to a by-value parameter before an <c>in</c> parameter. A single argument is taken
    /// to be the <see cref="bool"/> of <c>Dispose(bool)</c>. A positional argument maps to the first parameter, and a named
    /// argument to the parameter with that name. The parameter must accept the argument's <c>ref</c>, <c>in</c> or <c>out</c>
    /// keyword, or its absence, and each other parameter of the method must be optional. Unlike C#, the lookup also considers
    /// an <see langword="override"/>, so a call that C# binds to an optional-parameter overload declared next to an override
    /// is matched to the override.
    /// </summary>
    /// <param name="type">The class the lookup starts from.</param>
    /// <param name="name">The name of the method called.</param>
    /// <param name="argument">The single argument the call passes, or <see langword="null"/> when the call has no argument.</param>
    /// <param name="isPrivateAccessible">Whether a private method declared on <paramref name="type"/> itself can be called.</param>
    private static IMethodSymbol? FindCallTarget(INamedTypeSymbol? type, string name, ArgumentSyntax? argument, bool isPrivateAccessible)
    {
        var argumentCount = argument is null ? 0 : 1;
        var argumentName = argument?.NameColon?.Name.Identifier.ValueText;
        for (var current = type; current is not null; current = current.BaseType)
        {
            IMethodSymbol? bestCandidate = null;
            var bestRank = int.MaxValue;
            foreach (var candidate in current.GetMembers(name).OfType<IMethodSymbol>())
            {
                var mappedParameter = argument is null
                    ? null
                    : candidate.Parameters.FirstOrDefault(parameter => argumentName is null || parameter.Name == argumentName);

                if (candidate.IsStatic
                    || (candidate.DeclaredAccessibility == Accessibility.Private && !(isPrivateAccessible && SymbolEqualityComparer.Default.Equals(current, type)))
                    || (argument is not null && (mappedParameter is null || !AcceptsArgument(mappedParameter, argument)))
                    || (argumentCount == 1 && candidate.Parameters[0].Type.SpecialType != SpecialType.System_Boolean)
                    || candidate.Parameters.Any(parameter => !SymbolEqualityComparer.Default.Equals(parameter, mappedParameter) && !parameter.IsOptional && !parameter.IsParams))
                {
                    continue;
                }

                // Lower ranks first: taking exactly the written arguments beats relying on optional parameters, and within each,
                // a parameter whose ref kind matches the argument exactly beats one that only accepts it
                var matchesRefKind = argument is null || (mappedParameter is not null && MatchesRefKindExactly(mappedParameter, argument));
                var rank = (candidate.Parameters.Length == argumentCount ? 0 : 2) + (matchesRefKind ? 0 : 1);
                if (rank < bestRank)
                {
                    bestCandidate = candidate;
                    bestRank = rank;
                }
            }

            if (bestCandidate is not null)
            {
                return bestCandidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Determines whether the ref kind of <paramref name="parameter"/> is the one <paramref name="argument"/> is passed with:
    /// none for an argument without a keyword, and <c>ref</c>, <c>in</c> or <c>out</c> for an argument with that keyword.
    /// </summary>
    /// <param name="parameter">The parameter the argument maps to.</param>
    /// <param name="argument">The argument the call passes.</param>
    private static bool MatchesRefKindExactly(IParameterSymbol parameter, ArgumentSyntax argument)
        => parameter.RefKind == (argument.RefKindKeyword.Kind() switch
        {
            SyntaxKind.RefKeyword => RefKind.Ref,
            SyntaxKind.InKeyword => RefKind.In,
            SyntaxKind.OutKeyword => RefKind.Out,
            _ => RefKind.None
        });

    /// <summary>
    /// Determines whether <paramref name="parameter"/> accepts <paramref name="argument"/>, as C# allows: an argument without a
    /// keyword binds to a value, <c>in</c> or <c>ref readonly</c> parameter, a <c>ref</c> argument to a <c>ref</c>, <c>in</c> or
    /// <c>ref readonly</c> parameter, an <c>in</c> argument to an <c>in</c> or <c>ref readonly</c> parameter, and an <c>out</c>
    /// argument only to an <c>out</c> parameter.
    /// </summary>
    /// <param name="parameter">The parameter the argument maps to.</param>
    /// <param name="argument">The argument the call passes.</param>
    private static bool AcceptsArgument(IParameterSymbol parameter, ArgumentSyntax argument)
        => argument.RefKindKeyword.Kind() switch
        {
            SyntaxKind.RefKeyword => parameter.RefKind is RefKind.Ref or RefKind.In or RefKind.RefReadOnlyParameter,
            SyntaxKind.InKeyword => parameter.RefKind is RefKind.In or RefKind.RefReadOnlyParameter,
            SyntaxKind.OutKeyword => parameter.RefKind == RefKind.Out,
            _ => parameter.RefKind is RefKind.None or RefKind.In or RefKind.RefReadOnlyParameter
        };

    /// <summary>
    /// Determines whether a call with at most one argument passes <see langword="false"/> to a leading <c>Dispose(bool)</c>
    /// parameter of <paramref name="target"/>, which skips the managed cleanup. A positional argument, or one named after that
    /// parameter, passes its own value. A call without arguments, or with a named argument for another parameter, passes the
    /// parameter's default value.
    /// </summary>
    /// <param name="target">The method the call binds to.</param>
    /// <param name="arguments">The arguments the call passes.</param>
    private static bool PassesFalseToDisposing(IMethodSymbol target, SeparatedSyntaxList<ArgumentSyntax> arguments)
    {
        if (arguments.Count == 0)
        {
            return DefaultsDisposingToFalse(target);
        }

        var argument = arguments[0];
        return argument.NameColon is null || argument.NameColon.Name.Identifier.ValueText == target.Parameters[0].Name
            ? argument.Expression.IsKind(SyntaxKind.FalseLiteralExpression)
            : DefaultsDisposingToFalse(target);
    }

    /// <summary>
    /// Determines whether a call that leaves out the leading parameter of <paramref name="method"/> passes <see langword="false"/> to a leading
    /// <c>Dispose(bool)</c> parameter through its default value, which skips the managed cleanup.
    /// </summary>
    /// <param name="method">The method the call binds to.</param>
    private static bool DefaultsDisposingToFalse(IMethodSymbol method)
        => method.Name == "Dispose"
            && method.Parameters.Length > 0
            && method.Parameters[0].Type.SpecialType == SpecialType.System_Boolean
            && method.Parameters[0].HasExplicitDefaultValue
            && method.Parameters[0].ExplicitDefaultValue is false;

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
}
