# BLAZMVVM0022: View Disposal Bypass

## Diagnostic Information

- **Diagnostic ID**: BLAZMVVM0022
- **Category**: Blazing.Mvvm
- **Severity**: Warning
- **Title**: View bypasses the MVVM base class disposal

## Description

A View that derives from [`MvvmComponentBase<TViewModel>`](xref:Blazing.Mvvm.Components.MvvmComponentBase`1), [`MvvmOwningComponentBase<TViewModel>`](xref:Blazing.Mvvm.Components.MvvmOwningComponentBase`1) or [`MvvmLayoutComponentBase<TViewModel>`](xref:Blazing.Mvvm.Components.MvvmLayoutComponentBase`1) should extend the base class disposal, not replace it. When a component implements both disposal interfaces, Blazor calls only `DisposeAsync` ([ASP.NET Core Razor component disposal](https://learn.microsoft.com/aspnet/core/blazor/components/component-disposal)), and the base classes implement it. The rule reports two patterns:

**A View that implements `IAsyncDisposable` itself.** The View's method receives Blazor's only disposal call, so the base class cleanup never runs:

- the View stays subscribed to its ViewModel's `PropertyChanged` event;
- a recipient ViewModel stays active, so a strong-reference messenger keeps it alive;
- the service scope of an `MvvmOwningComponentBase` View is not released;
- a transient ViewModel stays with the container until its scope ends.

**A View that re-implements `IDisposable` without calling the base disposal.** The base class still calls the View's method and still releases what it owns, but the View stays subscribed to its ViewModel and a recipient ViewModel stays active. With a scoped or singleton ViewModel, that keeps the closed View alive. Exception: the `DisposeAsync` method of `MvvmOwningComponentBase` releases the View's subscriptions before it calls the View's `IDisposable.Dispose`. So when Blazor disposes an owning View, the subscriptions are released. A direct call of `Dispose()` does not release them.

A re-implementation is not reported when it reaches the base disposal: `base.Dispose()` or `Dispose(true)` for `IDisposable`, or `base.DisposeAsync()` for `IAsyncDisposable`, which only `MvvmOwningComponentBase` exposes. Any disposal method of the base counts for both interfaces. The rule follows the overload that C# binds, through intermediate classes and through helper methods, when their source is in the same project. A call does not count when it lands on a method that skips the base, such as a `Dispose(bool)` override or a `new` method without a base call. A call that passes `false` to `Dispose(bool)`, as a literal, a constant or a default value, skips the managed cleanup and does not count. The rule cannot read a method in another assembly or project. A call to such a method counts when it has the name of the disposal method, and does not count when it has another name.

The rule reports the method that implements the interface, on the type that declares it. It also reports a View that re-lists `IDisposable` or `IAsyncDisposable` when the interface then maps to a method an intermediate class declared to hide the base method, such as `public new void Dispose() { }`, because re-listing turns that hidden method into the one Blazor calls. That diagnostic is on the View that re-lists the interface, not on the classes that derive from it.

## Examples

### ❌ Incorrect

```razor
@page "/orders"
@inherits MvvmComponentBase<OrdersViewModel>
@implements IAsyncDisposable

@code {
    private IJSObjectReference? _module;

    public async ValueTask DisposeAsync() // BLAZMVVM0022
    {
        if (_module is not null)
        {
            await _module.DisposeAsync();
        }
    }
}
```

```razor
@page "/orders"
@inherits MvvmComponentBase<OrdersViewModel>
@implements IDisposable

@code {
    private Timer? _timer;

    public new void Dispose() // BLAZMVVM0022
    {
        _timer?.Dispose();
    }
}
```

### ✅ Correct

Extend the base class cleanup by overriding `Dispose(bool)`:

```razor
@page "/orders"
@inherits MvvmComponentBase<OrdersViewModel>

@code {
    private Timer? _timer;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer?.Dispose();
        }

        base.Dispose(disposing);
    }
}
```

When cleanup must be asynchronous, override `DisposeAsyncCore`. On `MvvmComponentBase` and `MvvmLayoutComponentBase`, it runs before the base class cleanup, while the ViewModel can still be called. On `MvvmOwningComponentBase`, the View has already released its subscriptions to the ViewModel when `DisposeAsyncCore` runs:

```razor
@page "/orders"
@inherits MvvmComponentBase<OrdersViewModel>

@code {
    private IJSObjectReference? _module;

    protected override async ValueTask DisposeAsyncCore()
    {
        try
        {
            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // JS interop is unavailable once the circuit has disconnected
        }

        await base.DisposeAsyncCore();
    }
}
```

> [!NOTE]
> On `MvvmOwningComponentBase`, the base `DisposeAsyncCore` releases the service scope, so call it last and do not omit it.

## Scope

The rule checks only a View that implements `IAsyncDisposable` or re-implements `IDisposable`. It does not check an override of `Dispose(bool)` or `DisposeAsyncCore` that skips the base call, because the base class calls these overrides itself. Always call the base in these overrides. When a re-implemented disposal method calls such an override, the rule follows the call and reports the View.

## Known limits

The rule reads the calls in a method. It does not read control flow. These cases can give a wrong result:

- A base call counts in all places of the method, also in a branch that does not run, or in a local function that nothing calls. The rule then misses a report.
- A base call in a lambda or an anonymous method does not count. The rule then gives a false report.
- The rule does not follow a call through a local variable, a property, a delegate, or a static or extension method that receives `this`. The rule then gives a false report.
- The rule does not follow a helper method with another name in another assembly or project, also when the helper calls the base. The rule then gives a false report. Suppress the diagnostic with `#pragma warning disable BLAZMVVM0022` in this case.
- A method in another assembly or project with the name of the disposal method counts, also when it skips the base. Only a call that passes `false` to it does not count.
- The rule knows the `disposing` value only from a constant or from the `disposing` parameter. A value from a field, a local variable or a calculation counts as `true`.
- The rule does not follow a virtual call in the MVVM base or in a method in another assembly.
- A `dynamic` call counts by its name only. For example, `((dynamic)this).Dispose()` in the View's own `Dispose` counts, but at run time it calls the View's method again. A `dynamic` call that passes `false` also counts. The rule then misses a report.
- In a View based on `MvvmOwningComponentBase`, a call to `((IDisposable)this).Dispose()` from the View's own `DisposeAsync` gives a false report, because that call runs `OwningComponentBase` code, which the rule does not follow. The MVVM cleanup does run, because `OwningComponentBase.Dispose()` calls `Dispose(true)`. Call `Dispose(true)` or `base.DisposeAsync()` instead: the rule counts both.
- A chain of more than 64 methods counts at that depth.
- Rare shapes can also give a wrong result: a cast of `this` to a derived class, a generic or variant interface method, an iterator method, or a user-defined conversion of `this`.

## Code Fix

No code fix is provided. Moving cleanup into `Dispose(bool)` or `DisposeAsyncCore` changes when and how it runs, so the change is left to the author.

## Related

- **[BLAZMVVM0013](BLAZMVVM0013.md)**: MvvmOwningComponentBase Usage
- **[BLAZMVVM0015](BLAZMVVM0015.md)**: Dispose Pattern
- **[When a ViewModel is disposed](../configuration/view-models.md#when-a-viewmodel-is-disposed)**
