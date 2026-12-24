# Custom Nodes

For now statescript ships with a small set of built-in nodes (`SetVariableNode`, `ExpressionNode`, `TimerNode`), but the system is designed to be extended. This page explains how to create custom Action, Condition, and State nodes for your game.

For additional code examples, see the [core Nodes documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/README.md).

## Creating a Custom Action Node

Action nodes perform instant operations. To create one, inherit from `ActionNode` and override the `Execute` method.

**Steps:**

1. Create a new C# class that extends `ActionNode`.
2. Override `Description` to provide a human-readable summary (shown in editor).
3. Override `DefineParameters` if your node reads input properties or writes output variables.
4. Override `Execute` to implement the action logic.

**Example - Apply Effect Action:**

```csharp
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;

public class ApplyEffectNode : ActionNode
{
    private readonly EffectData _effectData;

    public ApplyEffectNode(EffectData effectData)
    {
        _effectData = effectData;
    }

    public override string Description => "Applies an effect to the ability's target.";

    protected override void Execute(GraphContext graphContext)
    {
        if (!graphContext.TryGetActivationContext<AbilityBehaviorContext>(out var context))
        {
            return;
        }

        if (context.Target is null)
        {
            return;
        }

        var effect = new Effect(_effectData, new EffectOwnership(context.Owner, context.Source));
        context.Target.EffectsManager.ApplyEffect(effect);
    }
}
```

> **Key points:**
> - The constructor receives node-specific data. In Godot, constructor parameters are populated from the node's `CustomData` dictionary via reflection.
> - `Execute` runs synchronously. After it returns, the output port emits automatically.
> - Access the ability context through `graphContext.TryGetActivationContext` when your node needs entity or ability data.

## Creating a Custom Condition Node

Condition nodes evaluate a boolean test. Inherit from `ConditionNode` and override the `Test` method.

**Example - Has Tag Condition:**

```csharp
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Gamesmiths.Forge.Tags;

public class HasTagNode : ConditionNode
{
    private readonly Tag _tag;

    public HasTagNode(Tag tag)
    {
        _tag = tag;
    }

    public override string Description => $"Checks if the owner has the tag '{_tag}'.";

    protected override bool Test(GraphContext graphContext)
    {
        if (!graphContext.TryGetActivationContext<AbilityBehaviorContext>(out var context))
        {
            return false;
        }

        return context.Owner.Tags.AllTags.HasTag(_tag);
    }
}
```

> **Tip:** For many condition use cases, the built-in `ExpressionNode` combined with property resolvers (`TagQueryResolver`, `ComparisonResolver`) is sufficient and avoids creating custom classes entirely.

## Creating a Custom State Node

State nodes are more complex because they persist over time and manage their own lifecycle. Inherit from `StateNode<T>` where `T` is a context class that holds per-instance runtime state.

**Steps:**

1. Create a context class that extends `StateNodeContext` (or implements `INodeContext`).
2. Create the node class that extends `StateNode<T>`.
3. Override `OnActivate` to initialize state when the node receives a message.
4. Override `OnDeactivate` to clean up state.
5. Override `OnFixedUpdate` to advance logic on each physics step, or `OnUpdate` to advance it each frame. Use the fixed rail for anything that changes gameplay — counting time, moving a body, querying the physics world — so the result doesn't depend on the frame rate and comes out the same when its ticks are [replayed](https://github.com/gamesmiths-guild/forge/blob/main/docs/rollback.md); use the frame rail only for what follows the rendered frame, such as polling a device.
6. Call `DeactivateNode` or `DeactivateNodeAndEmitMessage` when the node should deactivate.

**Example - Cooldown State Node:**

```csharp
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;

// Per-instance context for the cooldown node.
public class CooldownNodeContext : StateNodeContext
{
    public double ElapsedTime { get; set; }
    public double Duration { get; set; }
}

public class CooldownNode : StateNode<CooldownNodeContext>
{
    public const byte DurationInput = 0;

    public override string Description => "Waits for a duration, then deactivates.";

    protected override void DefineParameters(
        List<InputProperty> inputProperties,
        List<OutputVariable> outputVariables)
    {
        inputProperties.Add(new InputProperty("Duration", typeof(double)));
    }

    protected override void OnActivate(GraphContext graphContext)
    {
        var context = graphContext.GetNodeContext<CooldownNodeContext>(NodeID);
        context.ElapsedTime = 0;

        // Read the duration from the bound input property.
        if (graphContext.TryResolve(InputProperties[DurationInput].BoundName, out double duration))
        {
            context.Duration = duration;
        }
    }

    protected override void OnDeactivate(GraphContext graphContext)
    {
        // Cleanup if needed.
    }

    protected override void OnFixedUpdate(double deltaTime, GraphContext graphContext)
    {
        var context = graphContext.GetNodeContext<CooldownNodeContext>(NodeID);
        context.ElapsedTime += deltaTime;

        if (context.ElapsedTime >= context.Duration)
        {
            DeactivateNode(graphContext);
        }
    }
}
```

### Supporting restarts

A message that reaches a state node while it is active is a [retrigger](README.md#restart-on-retrigger), and it is ignored unless the node knows how to start over. To let it, take a `restartOnRetrigger` constructor parameter, pass it to the base constructor, and override `OnRestart`:

```csharp
public class CooldownNode(bool restartOnRetrigger = false)
    : StateNode<CooldownNodeContext>(restartOnRetrigger)
{
    // ...

    protected override void OnRestart(GraphContext graphContext)
    {
        // Activation only resets the elapsed time and reads the duration, so starting over is activating again.
        OnActivate(graphContext);
    }
}
```

The parameter is what the editor looks for: a node that takes it gets a **Restart On Retrigger** checkbox in its Settings section with no editor code, stored in `CustomData` like any other constructor argument. `OnRestart` runs without a deactivation first, so a node that holds something — an applied effect, a spawned instance, a signal connection — releases it there before acquiring it again. Releasing can reach the rest of the graph — a signal it emits, a subgraph it ends — and so end the node or stop the graph along the way, so check that the node context it released from is still `Active` before acquiring again. The rest of the rule is in the [core Retriggers docs](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/state/README.md#retriggers).

### Nodes that only show something

A node that plays an animation, starts a sound or writes a visual property declares `NetworkKind => NodeNetworkKind.Presentation`, and the editor marks it with a **Presentation** badge. A state node of that kind does its engine work in `OnPresentationActivated` and undoes it in `OnPresentationDeactivated`, which the presentation pass calls at the end of the frame, on net change. Its `OnActivate` keeps what gameplay needs, such as counting the length of what it plays in `OnFixedUpdate`. After a rewind keeps its activation running at another point of it, the pass calls `OnPresentationRestored` to let it catch up, such as seeking to the pose its counted time gives; it returns `false` while it can't, as a sound can't while the game is paused, and is asked again at the next pass.

**Resolve inputs in `OnActivate`, not in the pass.** Keep what the presentation needs — the player, the light, the values to show — in the node context, and have `OnPresentationActivated` read it from there. A resolver can draw from the graph's random, which presentation must not touch since a peer that does not present would draw differently, and an input can change before the pass runs. `PlayAnimationNode` and `NodePropertyOverrideNode` are the worked examples; the full contract is in the [core Simulation and presentation docs](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/state/README.md#simulation-and-presentation).

```csharp
public class GlowNodeContext : StateNodeContext
{
    public Light3D? Light { get; set; }
}

public class GlowNode(string lightPath = "") : StateNode<GlowNodeContext>
{
    public override NodeNetworkKind NetworkKind => NodeNetworkKind.Presentation;

    protected override void OnActivate(GraphContext graphContext)
    {
        GlowNodeContext nodeContext = graphContext.GetNodeContext<GlowNodeContext>(NodeID);
        graphContext.TryGetActivationContext(out AbilityBehaviorContext? ability);

        nodeContext.Light = ForgeEntityBridge.TryGetEntityChild(ability?.Owner, lightPath, out Light3D? light)
            ? light
            : null;
    }

    protected override void OnDeactivate(GraphContext graphContext)
    {
    }

    protected override object? OnPresentationActivated(GraphContext graphContext)
    {
        Light3D? light = graphContext.GetNodeContext<GlowNodeContext>(NodeID).Light;

        if (light is null || !GodotObject.IsInstanceValid(light))
        {
            return null;
        }

        light.Visible = true;
        return light;
    }

    protected override void OnPresentationDeactivated(object? presentation)
    {
        if (presentation is Light3D light && GodotObject.IsInstanceValid(light))
        {
            light.Visible = false;
        }
    }
}
```

### Rollback-safe nodes

A [graph snapshot](../README.md#snapshots) copies every node context member by member and puts copies back on restore, without running `OnActivate` or `OnDeactivate`. Three rules keep a node correct through that, and the [core docs](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/state/README.md#writing-rollback-safe-nodes) have the full contract:

- **Keep what a run changes in the node context**, never in fields of the node, which every run shares.
- **Give a copy collections of its own.** Override `OnCopied` and replace each collection the node changes in place, such as a `List`, a `HashSet` or a `Godot.Collections.Array` it fills each step. Values and references the node only reads need nothing.
- **Let go of engine holds and take hold again.** A node that holds something in the engine while it runs, such as a signal connection or an overridden property, overrides `OnRestoreDetach` to let go of it for the activation a restore replaces and `OnRestoreAttach` to take hold of it again from what its context recorded. Neither emits or changes gameplay.

A callable connected to a signal captures what it was built with, so attaching builds a new one for the restored context rather than connecting the recorded one again:

```csharp
public class PickupNodeContext : StateNodeContext
{
    public Area3D? Area { get; set; }

    public Callable Entered { get; set; }
}

public class PickupNode : StateNode<PickupNodeContext>
{
    protected override void OnActivate(GraphContext graphContext)
    {
        PickupNodeContext nodeContext = graphContext.GetNodeContext<PickupNodeContext>(NodeID);
        graphContext.TryGetActivationContext(out AbilityBehaviorContext? ability);

        nodeContext.Area = ForgeEntityBridge.TryGetEntityChild(ability?.Owner, "%Pickup", out Area3D? area)
            ? area
            : null;

        Connect(graphContext, nodeContext);
    }

    protected override void OnDeactivate(GraphContext graphContext)
    {
        Disconnect(graphContext.GetNodeContext<PickupNodeContext>(NodeID));
    }

    protected override void OnRestoreDetach(GraphContext graphContext)
    {
        Disconnect(graphContext.GetNodeContext<PickupNodeContext>(NodeID));
    }

    protected override void OnRestoreAttach(GraphContext graphContext)
    {
        Connect(graphContext, graphContext.GetNodeContext<PickupNodeContext>(NodeID));
    }

    private static void Disconnect(PickupNodeContext nodeContext)
    {
        if (nodeContext.Area is not null
            && GodotObject.IsInstanceValid(nodeContext.Area)
            && nodeContext.Area.IsConnected(Area3D.SignalName.BodyEntered, nodeContext.Entered))
        {
            nodeContext.Area.Disconnect(Area3D.SignalName.BodyEntered, nodeContext.Entered);
        }
    }

    private void Connect(GraphContext graphContext, PickupNodeContext nodeContext)
    {
        if (nodeContext.Area is null || !GodotObject.IsInstanceValid(nodeContext.Area))
        {
            return;
        }

        nodeContext.Entered = Callable.From((Node3D _) => DeactivateNode(graphContext));
        nodeContext.Area.Connect(Area3D.SignalName.BodyEntered, nodeContext.Entered);
    }
}
```

### Adding Custom Output Ports

State nodes can define additional output ports beyond the standard four (OnActivate, OnDeactivate, OnAbort, Subgraph). Custom ports can be `EventPort` instances for independent events, or `SubgraphPort` instances for lifetime-managed subgraphs.

**Example — State Node with a Custom "OnTick" Event Port:**

```csharp
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Gamesmiths.Forge.Statescript.Ports;

public class TickingNodeContext : StateNodeContext
{
    public double ElapsedTime { get; set; }
    public double Interval { get; set; }
    public double TimeSinceLastTick { get; set; }
}

public class TickingNode : StateNode<TickingNodeContext>
{
    public const byte DurationInput = 0;
    public const byte IntervalInput = 1;

    // Custom event port, index starts after SubgraphPort (3).
    public const byte OnTickPort = 4;

    public override string Description => "Ticks at regular intervals, then deactivates.";

    protected override void DefineParameters(
        List<InputProperty> inputProperties,
        List<OutputVariable> outputVariables)
    {
        inputProperties.Add(new InputProperty("Duration", typeof(double)));
        inputProperties.Add(new InputProperty("Interval", typeof(double)));
    }

    protected override void DefinePorts(List<InputPort> inputPorts, List<OutputPort> outputPorts)
    {
        // Call base to get the standard ports (Input, Abort, OnActivate, OnDeactivate, OnAbort, Subgraph).
        base.DefinePorts(inputPorts, outputPorts);

        // Add custom event port. The label is what the Godot graph editor will show.
        outputPorts.Add(CreatePort<EventPort>(OnTickPort, "OnTick"));
    }

    protected override void OnActivate(GraphContext graphContext)
    {
        var ctx = graphContext.GetNodeContext<TickingNodeContext>(NodeID);
        ctx.ElapsedTime = 0;
        ctx.TimeSinceLastTick = 0;

        if (graphContext.TryResolve(InputProperties[DurationInput].BoundName, out double duration))
        {
            ctx.Interval = 1.0; // default
            graphContext.TryResolve(InputProperties[IntervalInput].BoundName, out ctx.Interval);
        }
    }

    protected override void OnDeactivate(GraphContext graphContext)
    {
    }

    protected override void OnFixedUpdate(double deltaTime, GraphContext graphContext)
    {
        var ctx = graphContext.GetNodeContext<TickingNodeContext>(NodeID);
        ctx.ElapsedTime += deltaTime;
        ctx.TimeSinceLastTick += deltaTime;

        if (ctx.TimeSinceLastTick >= ctx.Interval)
        {
            ctx.TimeSinceLastTick -= ctx.Interval;
            EmitMessage(graphContext, OnTickPort);
        }

        if (graphContext.TryResolve(InputProperties[DurationInput].BoundName, out double duration)
            && ctx.ElapsedTime >= duration)
        {
            DeactivateNode(graphContext);
        }
    }
}
```

> **Important:** Use `DeactivateNodeAndEmitMessage` when you need to deactivate the node **and** emit custom event messages in one atomic operation. This ensures the messages fire before the node's Subgraph ports are disabled. Use `EmitMessage` for events that happen while the node remains active (like tick events).

## Creating a Custom Flow Node

Action, Condition, and State cover nodes that *do* something. A node that only decides *where a message goes* fits none of them — it wants its own port layout. Derive straight from `Node`, declare the ports in `DefinePorts`, and route in `HandleMessage`. The built-in `SwitchNode` is exactly this.

Such nodes are discovered automatically and appear under the **Flow** category in the Add Node dialog, drawn with the ports they declare.

**Example — Route to a random output:**

```csharp
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Gamesmiths.Forge.Statescript.Ports;

public class RandomRouteNode(int outputCount = 2) : Node
{
    public const byte InputPort = 0;

    private readonly int _outputCount = outputCount;

    public override string Description => "Routes the incoming message to a random output port.";

    // Tells the graph which ports a message can reach, for loop validation.
    internal override IEnumerable<int> GetReachableOutputPorts(byte inputPortIndex)
    {
        for (var i = 0; i < _outputCount; i++)
        {
            yield return i;
        }
    }

    protected override void DefinePorts(List<InputPort> inputPorts, List<OutputPort> outputPorts)
    {
        inputPorts.Add(CreatePort<InputPort>(InputPort, "Input"));

        for (var i = 0; i < _outputCount; i++)
        {
            outputPorts.Add(CreatePort<EventPort>((byte)i, $"Route {i}"));
        }
    }

    protected override void HandleMessage(InputPort receiverPort, GraphContext graphContext)
    {
        OutputPorts[Random.Shared.Next(_outputCount)].EmitMessage(graphContext);
    }
}
```

### Ports That Depend on Constructor Arguments

As in the example above, the number of ports a node has can come from a constructor argument. The editor builds each node instance through the same factory the graph builder uses, feeding it the node's `CustomData`, so the ports drawn on the canvas are always the ports the built graph will have.

For a designer to *change* that argument, the node needs a custom node editor that persists it — see [Custom Editors](../custom-editors.md#nodes-with-configurable-port-counts). Without one, the node is created with the constructor's default and stays there.

Two rules keep this predictable:

- **Give the argument a default value.** The palette builds each type once from its constructor defaults to read its description and port layout, so an argument with no usable default leaves the node with a generic fallback layout.
- **Append new ports at the end.** Ports are referenced by index, so a layout that grows at the end leaves existing connections untouched. A port that moves when the count changes (like `SwitchNode`'s trailing Default) needs its editor to say so, or connections will land on the wrong port.

## Node Parameters: Input Properties and Output Variables

### Input Properties

Input properties declare what data a node reads. Define them in `DefineParameters`:

```csharp
protected override void DefineParameters(
    List<InputProperty> inputProperties,
    List<OutputVariable> outputVariables)
{
    inputProperties.Add(new InputProperty("Duration", typeof(double)));
    inputProperties.Add(new InputProperty("DamageMultiplier", typeof(float)));
}
```

At runtime, read the resolved value through the `GraphContext`:

```csharp
if (graphContext.TryResolve(InputProperties[0].BoundName, out double duration))
{
    // Use duration.
}
```

The actual value source depends on which resolver is bound to the input in the graph editor.

#### Optional Inputs

If your node treats an *unbound* input as a meaningful state rather than just reading a default, declare it with `IsOptional: true`:

```csharp
inputProperties.Add(new InputProperty("Source", typeof(IForgeEntity), IsOptional: true));
```

The editor reads that flag and gives the input row a `(None)` entry, leaving a fresh slot unbound instead of seeding it with a default resolver. Check for the unbound state through `BoundName`:

```csharp
StringKey sourceName = InputProperties[SourceInput].BoundName;

if (sourceName == StringKey.Empty)
{
    // Authored as (None): behave as if there is no source at all.
}
```

Only set it when being unbound does something no resolver choice can reproduce. If your node would simply substitute a value the author could have bound themselves (an owner fallback, a zero magnitude), leave the flag off so the editor does not offer two ways to say the same thing. See [The `(None)` Input Option](../README.md#the-none-input-option).

### Output Variables

Output variables declare what data a node writes. Define them in `DefineParameters`:

```csharp
protected override void DefineParameters(
    List<InputProperty> inputProperties,
    List<OutputVariable> outputVariables)
{
    outputVariables.Add(new OutputVariable("Result", typeof(int)));
    outputVariables.Add(new OutputVariable("SharedFlag", typeof(bool), VariableScope.Shared));
}
```

At runtime, write values through the `GraphContext`:

```csharp
OutputVariable target = OutputVariables[0];
if (target.Scope == VariableScope.Shared)
{
    graphContext.SharedVariables?.SetVar(target.BoundName, result);
}
else
{
    graphContext.GraphVariables.SetVar(target.BoundName, result);
}
```

## Registering Custom Nodes in Godot

For your custom nodes to appear in the Statescript graph editor, they must be discoverable by the `StatescriptGraphBuilder`. The builder resolves node types by their fully qualified C# type name from loaded assemblies.

When you add a node in the graph editor, select your custom node type from the available options. The editor stores the `RuntimeTypeName` in the `StatescriptNode` resource. At build time, the builder instantiates the node via reflection, passing `CustomData` entries as constructor parameters.

Port labels also come from the runtime node definition. When creating ports, pass a label to `CreatePort<T>(index, label)` so custom flow and event ports appear in the graph editor with the names defined by your node, without changing any plugin code.

**Constructor parameter mapping:**

Constructor parameters are matched by name to entries in the node's `CustomData` dictionary. Parameter types that can be converted from Godot `Variant` values are supported (strings, numbers, `StringKey`, etc.). A parameter with no matching entry falls back to its declared default value.

## Ability Activation Data Providers

Custom typed data passed when an ability is activated travels in two directions, and **one provider covers both**:

- **Sending** — a graph builds the data and passes it when `TryActivateAbilityNode`, `TryActivateAbilitiesByTagNode`, or `TryGrantAbilityAndActivateOnceNode` activates an ability.
- **Reading** — the activated ability's own graph reads members back out through the **Activation Data** resolver.

Derive from `AbilityActivationDataProvider<TData>`, declare `Members` once, and override `CreateData`:

```csharp
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Providers;

public record struct DashData(float Distance, float Speed);

public sealed class DashDataProvider : AbilityActivationDataProvider<DashData>
{
    public override IReadOnlyList<AbilityActivationDataMember> Members =>
    [
        new AbilityActivationDataMember("Distance", typeof(float)),
        new AbilityActivationDataMember("Speed", typeof(float)),
    ];

    public override DashData CreateData(GraphContext graphContext, AbilityActivationDataInputs inputs)
    {
        return new DashData(inputs.Get<float>("Distance"), inputs.Get<float>("Speed"));
    }
}
```

Once defined, on the **sending** side:

1. The provider appears automatically in the **Activation Data** input dropdown on the three ability activation nodes.
2. Each declared member renders its own nested resolver dropdown under the provider, so designers author the values directly on the node; `CreateData` reads them from the `AbilityActivationDataInputs` bag. Leave the provider dropdown on **(None)** to activate without custom data.
3. At runtime, the activated ability's `IAbilityBehavior<DashData>` receives the value.

An ability whose behavior does not accept `TData` still activates and simply ignores the data, which is what makes `TryActivateAbilitiesByTagNode` safe when one tag selects abilities with different activation-data types.

And on the **reading** side, from the same declaration:

1. The provider appears in the **Activation Data** resolver's provider dropdown, and its field dropdown lists the declared members — `Distance` and `Speed` here.
2. `StatescriptAbilityBehavior` sees the resolver, reads the provider's data type, and builds a `GraphAbilityBehavior<DashData>` so the graph receives the typed payload.
3. The resolver reads the selected member straight off that payload.

Because the reading side resolves members on `TData` by name, each `Name` must match a public field or property there — it cannot be an alias. A provider that builds its data purely from graph state, with nothing to author or read back, simply declares no members.

> **Member types:** Declare the type **as the graph sees it** — any type `Variant128` supports (numbers and `System.Numerics` `Vector2`/`Vector3`/`Vector4`/`Quaternion`/`Plane`). Members declared as other types are not offered in either dropdown; reach them with a graph-variable binder or a custom resolver.
>
> When `TData` stores **Godot** math types, still declare the `System.Numerics` equivalent: convert on the way in inside `CreateData` (`new Vector3(v.X, v.Y, v.Z)`), and Forge for Godot converts on the way out automatically when the member is read.

> **Constraint:** A graph supports only one activation data provider on the reading side. If nodes already reference a provider, subsequent nodes are restricted to the same one. This does not limit the sending side, where a graph may activate several abilities with different data types.

Providers are discovered via reflection and shared as cached instances, so keep them stateless. Build everything fresh from the supplied `GraphContext` and `AbilityActivationDataInputs` inside `CreateData`. See [AbilityActivatorResolver](../resolvers/ability-activator-resolver.md).

### Built-in activation data providers

Forge for Godot ships the payload nearly every projectile, blink and ground-targeted skill needs first, so a game does not have to declare its own type and provider just to say where the player was aiming.

```csharp
public readonly record struct AimActivationData(
    Vector3 Origin, Vector3 Direction, Vector3 TargetPoint);

public sealed class AimActivationDataProvider : AbilityActivationDataProvider<AimActivationData>;
```

Declaring the three members makes the payload readable in graphs through the Activation Data resolver **and** sendable from graphs for sub-ability activation. Two helpers build it from scene code:

- `AimActivationData.FromCamera(...)` — first or third person shooters.
- `AimActivationData.FromMouseGround(...)` — top-down and isometric. Resolves against physics first and falls back to the horizontal plane through the source, so pointing at empty sky still yields a usable point. The direction is flattened, because a character aiming at the ground should turn rather than tilt.

`AimActivationData2D` is the twin, with the same three members as `Vector2`s and its own provider. **Its two helpers are not the same two**: `FromMouse` replaces `FromMouseGround` and `FromFacing` replaces `FromCamera`, because a 2D camera has no forward and the way a character already points is what a stick-aimed or heading-aimed game has instead. `FromMouse` casts nothing — a 2D cursor already names a world point exactly, so a ray between the caster and it could only replace where the player pointed with whatever stands in the way. The point is clamped to the aim's reach instead.

> **There is deliberately no target-entity member.** Activation-data members resolve through the value lane, which carries numbers and math structs but not object references, so an entity member would look bindable in the editor and never resolve. Entity targeting already has a home: the ability's own target.

Sampling aim once at activation is also what makes an ability work under authority. An ability bound to an input action gets its aim from the same physics step's input through `AimInputActivationData` - see [ForgeAbilityData](../../resources.md#forgeabilitydata) and [Input Source](input-action-node.md#input-is-read-from-the-input-source).

## Effect Context Data Providers

This is the inverse of an activation data provider. Instead of reading values *out* of ability activation data, an effect context-data provider builds typed data *from* the current graph state and passes it *into* the effect pipeline when `ApplyEffectNode`/`EffectNode` apply an effect. Custom calculators and executions then read it with `EffectEvaluatedData.TryGetContextData<TData>`.

Derive from `EffectContextDataProvider<TData>` and override `CreateData`:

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

Once defined:

1. The provider appears automatically in the **Context Data** input dropdown on `ApplyEffectNode` and `EffectNode`.
2. Select it to wrap the provider's value in an `EffectApplicationContext` that is passed to the effects, built once for each target; leave the dropdown on **(None)** to apply effects without context data.
3. At runtime, calculators and executions read the value through `EffectEvaluatedData.TryGetContextData<DamageContext>`.

### Authored inputs

To let designers author values directly on the node instead of pulling them from graph variables, declare **inputs**. Each declared input renders its own nested resolver dropdown under the provider, and the resolved values arrive through the `EffectContextDataInputs` bag:

```csharp
public sealed record DirectionContext(System.Numerics.Vector3 Direction);

public sealed class DirectionContextProvider : EffectContextDataProvider<DirectionContext>
{
    public override IReadOnlyList<EffectContextDataInput> Inputs =>
        [new EffectContextDataInput("Direction", typeof(System.Numerics.Vector3))];

    public override DirectionContext CreateData(GraphContext graphContext, EffectContextDataInputs inputs)
    {
        return new DirectionContext(inputs.Get<System.Numerics.Vector3>("Direction"));
    }
}
```

Selecting `DirectionContextProvider` shows a **Direction** section with a Vector3 resolver (constant, variable, activation data, ...). Its nested resolvers can read the target the data is for through **Element Entity**. Input value types must be supported by `Variant128`. Note that graph values use `System.Numerics` math types, so convert to Godot's (`new Vector3(v.X, v.Y, v.Z)`) when your `TData` stores Godot types.

Providers are discovered via reflection and shared as cached instances, so keep them stateless. Build everything fresh from the supplied `GraphContext` and `EffectContextDataInputs` inside `CreateData`. See [EffectContextDataResolver](../resolvers/effect-context-data-resolver.md).

### Built-in effect context data provider

`FloatContextDataProvider` declares a single `Value` input typed `float`, which covers the common case of handing one number to a calculation — a damage falloff computed from distance, a charge fraction, a stack multiplier. Select it on `ApplyEffectNode`'s or `EffectNode`'s context-data row, bind the **Value** resolver, and read it back with `EffectEvaluatedData.TryGetContextData<float>`.

## Cue Custom Parameters Providers

A cue custom-parameters provider is the cue-side analog of an effect context-data provider. It builds the `CueParameters.CustomParameters` bag *from* the current graph state and attaches it to every cue the [ExecuteCueNode](execute-cue-node.md), [UpdateCueNode](update-cue-node.md), or [CueNode](cue-node.md) fires. The cue handler then reads the values back by key.

Derive from `CueCustomParametersProvider` and override `CreateCustomParameters`:

```csharp
using System.Collections.Generic;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Providers;

public sealed class DamageCueParametersProvider : CueCustomParametersProvider
{
    public override Dictionary<StringKey, object> CreateCustomParameters(
        GraphContext graphContext,
        CueCustomParameterInputs inputs)
    {
        graphContext.TryResolve("damage", out int damage);
        graphContext.TryResolve("isCritical", out bool isCritical);

        return new Dictionary<StringKey, object>
        {
            ["damage"] = damage,
            ["isCritical"] = isCritical,
        };
    }
}
```

Once defined:

1. The provider appears automatically in the **Custom Parameters** input dropdown on the cue nodes.
2. Select it to attach the dictionary it produces to every fired cue; leave the dropdown on **(None)** to fire cues without custom parameters.
3. At runtime, the cue handler reads the values back from `CueParameters.CustomParameters`.

### Authored inputs

To let designers author values directly on the node instead of pulling them from graph variables, declare **inputs**. Each declared input renders its own nested resolver dropdown under the provider, and the resolved values arrive through the `CueCustomParameterInputs` bag:

```csharp
public sealed class StrengthCueParametersProvider : CueCustomParametersProvider
{
    public override IReadOnlyList<CueCustomParameterInput> Inputs =>
        [new CueCustomParameterInput("Strength", typeof(int))];

    public override Dictionary<StringKey, object> CreateCustomParameters(
        GraphContext graphContext,
        CueCustomParameterInputs inputs)
    {
        return new Dictionary<StringKey, object> { ["strength"] = inputs.Get<int>("Strength") };
    }
}
```

Selecting `StrengthCueParametersProvider` shows a **Strength** section with an int resolver (constant, variable, activation data, ...). Declared input value types must be supported by `Variant128`; a provider that needs object-lane values (entities, tags) can read them directly from the `GraphContext` instead.

Providers are discovered via reflection and shared as cached instances, so keep them stateless. Build everything fresh from the supplied `GraphContext` and `CueCustomParameterInputs` inside `CreateCustomParameters`. See [CueCustomParametersResolver](../resolvers/cue-custom-parameters-resolver.md).

## Event Payload Providers

An event payload provider builds the custom `EventData.Payload` for the [RaiseEventNode](raise-event-node.md) and decomposes a received payload into graph variables for the [EventListenerNode](event-listener-node.md). The same provider serves both directions.

Derive from `EventPayloadProvider<TPayload>`, declare `Members` once, and override `CreatePayload` (build) and `WriteOutputs` (decompose):

```csharp
using System.Collections.Generic;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Providers;

public sealed record HitEventPayload(int Damage, bool IsCritical);

public sealed class HitEventPayloadProvider : EventPayloadProvider<HitEventPayload>
{
    public override IReadOnlyList<EventPayloadMember> Members =>
        [new EventPayloadMember("Damage", typeof(int)), new EventPayloadMember("IsCritical", typeof(bool))];

    public override HitEventPayload CreatePayload(GraphContext graphContext, EventPayloadInputs inputs)
        => new(inputs.Get<int>("Damage"), inputs.Get<bool>("IsCritical"));

    public override void WriteOutputs(HitEventPayload payload, EventPayloadOutputs outputs)
    {
        outputs.Set("Damage", payload.Damage);
        outputs.Set("IsCritical", payload.IsCritical);
    }
}
```

Once defined:

1. The provider appears automatically in the **Payload** input dropdown on both event nodes.
2. On `RaiseEventNode`, each declared member renders as a nested resolver section and `CreatePayload` builds the payload from them. On `EventListenerNode`, the same members each render as a graph-variable dropdown, which `WriteOutputs` writes into.
3. Leave the dropdown on **(None)** to raise or listen without a payload.

Both methods key off the declared names, so the two nodes stay in step by construction.

When a provider is bound, both event nodes use the typed (non-boxing) path: `RaiseEventNode` raises the provider's typed `EventData<TPayload>` (`EventManager.Raise<TPayload>`), and `EventListenerNode` subscribes through the provider's payload type (`EventManager.Subscribe<TPayload>`) and decomposes the typed payload directly, so a raise node and a listener sharing a provider connect with **no boxing**. Use a typed provider for hot, value-type payloads. A provider-less listener falls back to the non-generic catch-all (receives any payload type, boxed); a payload-less raise is non-generic.

`EventPayloadInputs.Get<T>` reads a declared member on the raise side (`default` when unbound); `EventPayloadOutputs.Set<T>` / `SetObject` write it on the listener side. Declared types must be supported by `Variant128`; read or write object-lane values (entities, tags) directly through the `GraphContext` or `SetObject`.

Providers are discovered via reflection and shared as cached instances, so keep them stateless. Build and decompose everything fresh from the supplied arguments. See [EventPayloadResolver](../resolvers/event-payload-resolver.md).

## Best Practices

1. **Prefer built-in nodes and resolvers**: Before creating a custom node, check if the built-in `ExpressionNode` with resolvers can achieve the same result. For custom data sources, consider creating a [custom resolver](../custom-resolvers.md) instead of a custom node.
2. **Keep nodes focused**: Each node should do one thing well. Compose complex behaviors by connecting multiple simple nodes.
3. **Always call DeactivateNode**: State nodes must eventually deactivate. A node that never deactivates will prevent the graph from completing and the ability from ending.
4. **Use OnDeactivate for cleanup**: Any resources, effects, or state set up during `OnActivate` should be cleaned up in `OnDeactivate`.
5. **Handle missing context gracefully**: Not all graphs are driven by abilities. Check `TryGetActivationContext` before accessing ability data.
6. **Use EmitMessage for ongoing events, DeactivateNodeAndEmitMessage for terminal events**: This distinction is important for correct message ordering.
7. **Test with the graph processor**: Create unit tests that build a graph, start the processor, advance time with `FixedUpdateGraph`, and verify the expected behavior.

## See Also

- [Custom Resolvers](../custom-resolvers.md): Creating custom property resolvers for the Statescript graph editor.
- [Custom Editors](../custom-editors.md): Creating custom node and resolver editors for the graph editor UI.
