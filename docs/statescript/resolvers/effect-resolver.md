# EffectResolver

> **Type:** `Gamesmiths.Forge.Godot.Resources.Statescript.Resolvers.EffectResolverResource`
>
> **Output Type:** `Effect`

Authors a single `Effect` instance for effect-oriented node inputs in the Godot Statescript editor, combining a `ForgeEffectData` selection with the effect's level, ownership and SetByCaller magnitudes.

## Authoring in Godot

The editor exposes four collapsible sections: **Effect Data**, **Level**, **Ownership**, and **SetByCaller**.

- **Effect Data**: assign one `ForgeEffectData` resource.
- **Level**: authors the effect level. It defaults to [AbilityLevelResolver](ability-level-resolver.md); pick any int-compatible resolver (for example a constant or a variable) to override it.
- **Ownership**: authors the effect owner/source pair through a nested [OwnershipResolver](ownership-resolver.md). It defaults to the current ability owner and source.
- **SetByCaller**: authors the effect's [SetByCaller magnitudes](https://github.com/gamesmiths-guild/forge/blob/main/docs/effects/modifiers.md#setbycallerfloat), for values only known when the graph runs, such as damage worked out from the hit that activated the ability. **Add** makes a row for one magnitude: its **Tag** is the identifier tag the effect's data reads, and its **Magnitude** is any numeric resolver. In **array** mode, every effect gets the same magnitudes.
- This resolver resource is used by nodes such as [ApplyEffectNode](../nodes/apply-effect-node.md) and [EffectNode](../nodes/effect-node.md).

## Runtime Binding

At graph-build time, the Godot resource binds a lazy effect resolver wrapping the selected `ForgeEffectData` resource(s) plus the nested level, ownership and magnitude resolvers. The `ForgeEffectData` is converted to runtime `EffectData` (and the core `EffectFromDataResolver` / `EffectArrayFromDataResolver` built) only when the input is resolved, so graph building (including editor-time builds such as connection loop detection) never eagerly materializes effect data. When the level or ownership section is left empty, the produced effect falls back to the current ability level and owner/source, or to level `1` and an empty ownership without an ability context. A **SetByCaller** row without a tag sets nothing.

## Related Docs

- [Resolvers Reference](README.md)
- [Core EffectFromDataResolver](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/resolvers/effect-from-data-resolver.md)
- [AbilityLevelResolver](ability-level-resolver.md)
- [OwnershipResolver](ownership-resolver.md)
- [SetByCallerMagnitudeResolver](set-by-caller-magnitude-resolver.md)
- [ApplyEffectNode](../nodes/apply-effect-node.md)
- [EffectNode](../nodes/effect-node.md)
