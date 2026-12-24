# EffectContextDataResolver

> **Type:** `Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers.EffectContextDataResolverResource`
>
> **Output Type:** `EffectApplicationContext`

Authors the optional **Context Data** input of [ApplyEffectNode](../nodes/apply-effect-node.md) and [EffectNode](../nodes/effect-node.md). It selects an `IEffectContextDataProvider` that builds custom data from the current graph state and passes it through the effect pipeline, where custom calculators and executions read it with `EffectEvaluatedData.TryGetContextData<TData>`.

## Authoring in Godot

The editor exposes a single **Provider** dropdown.

- The dropdown lists every `IEffectContextDataProvider` discovered in any loaded assembly, plus a **(None)** option.
- Choosing **(None)** leaves the input unbound, so effects are applied without context data.
- Choosing a provider passes the value it produces (wrapped in an `EffectApplicationContext`) to the effects the node applies, worked out once for each target.
- If the provider declares authored inputs, each one renders below the dropdown as its own foldable resolver section (constant, variable, activation data, math, …), so designers can author the values the provider receives.
- Inside those sections, the [element resolvers](array-operations.md#lambda-operands-and-iteration-scope) read the target: **Element Entity** is the target itself and **Element Index** its position in the list. An area effect that weakens with distance reads the position of **Element Entity**, with no loop. To give every target the same value instead, such as a single random roll, store it in a variable before the node runs and read that variable here.

To make a provider appear in the dropdown, derive from `EffectContextDataProvider<TData>` and override `CreateData`:

```csharp
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Providers;

public sealed record DamageContext(float Damage, bool IsCritical);

public sealed class DamageContextProvider : EffectContextDataProvider<DamageContext>
{
    public override DamageContext CreateData(GraphContext graphContext, EffectContextDataInputs inputs)
    {
        graphContext.TryResolve("damage", out float damage);
        graphContext.TryResolve("isCritical", out bool isCritical);
        return new DamageContext(damage, isCritical);
    }
}
```

Override `Inputs` to expose authored resolvers in the editor and read them from the `EffectContextDataInputs` bag. See [Custom Statescript Nodes](../nodes/custom-nodes.md#effect-context-data-providers) for the full provider workflow, including the authored-inputs example.

## Runtime Binding

At graph-build time, the Godot resource looks up the selected provider in the discovery registry and binds Forge's core `EffectContextDataResolver`. The provider's `CreateData` runs at application time, once for each target, so graph building never invokes it. Providers are discovered via reflection and shared as cached instances, so they must be stateless.

## Related Docs

- [Resolvers Reference](README.md)
- [Core EffectContextDataResolver](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/resolvers/effect-context-data-resolver.md)
- [Custom Statescript Nodes](../nodes/custom-nodes.md#effect-context-data-providers)
- [ApplyEffectNode](../nodes/apply-effect-node.md)
- [EffectNode](../nodes/effect-node.md)
