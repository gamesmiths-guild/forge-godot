# Statescript


Statescript is a state-based scripting system for defining ability behaviors in Forge. Instead of writing C# classes that implement `IAbilityBehavior`, you create a **graph** of interconnected nodes that describes how an ability executes, what conditions it checks, and how long it stays active.

In Forge for Godot, graphs are authored visually through the built-in **Statescript graph editor** in the Godot editor.

![The shield ability from the samples as a Statescript graph](../images/statescript/shield-graph.png)

**Key benefits:**

- **Visual authoring**: Build ability logic in a node graph editor without writing code.
- **Composable**: Combine simple nodes into complex behaviors through connections.
- **Data-driven**: Nodes read their parameters from variables and property resolvers, making graphs configurable without code changes.
- **Integrated**: Statescript graphs plug directly into the Abilities system as a drop-in replacement for `IAbilityBehavior`.

For core Statescript API documentation, see the [core Forge Statescript documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/README.md).

## Core Concepts

### Graphs

A **graph** is a collection of **nodes** connected by **ports**. Every graph has exactly one **Entry node** that starts execution when the ability activates. The graph may optionally have one or more **Exit nodes** that force the ability to end immediately.

A graph is a **definition** (a flyweight). At runtime, each ability activation creates its own `GraphProcessor` with independent state through a `GraphContext`, so the same graph definition can be shared across multiple ability instances.

### Execution Model

Statescript uses a hybrid execution model:

- **Declarative**: State nodes declare "this should be the case while I'm active." A Timer node declares "I should be active for 3 seconds." When the condition is no longer satisfied, the node deactivates itself.
- **Imperative**: Messages flow through the graph synchronously. When the Entry node fires, its message propagates through conditions and actions in sequence.

Build the structure of a feature declaratively and keep imperative steps at its leaves. [Designing Graphs](designing-graphs.md) shows how, with graphs from the samples.

When the graph starts:

1. The **Entry node** emits a message through its output port.
2. That message travels through connections, reaching downstream nodes.
3. **Action nodes** execute instantly and pass the message forward.
4. **Condition nodes** evaluate and route the message to the True or False output.
5. **State nodes** activate when they receive a message and remain active over time. A message that reaches one already active is ignored, unless the node was set to [restart](nodes/README.md#restart-on-retrigger).

Once all synchronous propagation is complete, only **state nodes** remain active. These nodes are updated on each physics step via `GraphProcessor.FixedUpdateGraph(deltaTime)`, and each frame via `GraphProcessor.UpdateGraph(deltaTime)`. When a state node deactivates (e.g., a timer expires), it may emit messages that trigger further actions, conditions, or other state nodes.

**The graph completes when no state nodes remain active.**

### Message Propagation

Messages flow from output ports to input ports. This propagation is **synchronous within a single cascade**: when a node emits a message, all downstream nodes process it immediately, depth-first, before returning control to the emitting node.

### Node Categories

| Category | Purpose | Behavior |
|-----------|---------|----------|
| **Entry** | Starts the graph | Emits a message when the graph starts. One per graph. |
| **Exit** | Stops the graph | Stops all execution when reached. Optional. |
| **Action** | Instant operation | Executes immediately and passes the message forward. |
| **Condition** | Branches execution | Evaluates a test and routes the message to True or False. |
| **State** | Maintains active state over time | Activates on input, remains active, deactivates based on internal logic. |
| **Flow** | Routes messages | Derives straight from `Node` and declares its own ports, like the Switch node's case ports. |

For the built-in node index and links to the core per-node documentation, see [Nodes](nodes/README.md).

### Reaching the Engine

The core Statescript library is engine-agnostic, so nothing in it knows about scenes, physics, cameras or input. Forge for Godot adds those as ordinary nodes and resolvers, which is what lets a dash, a projectile, an area of effect or a trap be authored without writing an `IAbilityBehavior`:

| Concern | Nodes | Resolvers |
|---------|-------|-----------|
| Scenes and the tree | [Scene Nodes](nodes/scene-nodes.md) | [Scene Graph and Interop](resolvers/scene-graph-resolvers.md) |
| Transforms and motion | [Spatial Nodes](nodes/spatial-nodes.md) | [Spatial Getters](resolvers/spatial-getters.md) |
| Physics writes | [Physics Nodes](nodes/physics-nodes.md) | [Spatial Getters](resolvers/spatial-getters.md) |
| Physics queries | [Physics Query Nodes](nodes/physics-query-nodes.md) | [Physics Queries](resolvers/physics-queries.md), [Shapes](resolvers/shapes.md) |
| Animation and audio | [Presentation Nodes](nodes/presentation-nodes.md) | [Engine and Timing](resolvers/engine-resolvers.md) |
| Input and aim | [InputActionNode](nodes/input-action-node.md) | [Input](resolvers/input-resolvers.md), [Camera and Aim](resolvers/camera-and-aim.md) |
| Navigation | [Navigation Nodes](nodes/navigation-nodes.md) | [Navigation](resolvers/navigation-resolvers.md) |
| A game's own scripts | [Interop Nodes](nodes/interop-nodes.md) | [Scene Graph and Interop](resolvers/scene-graph-resolvers.md) |

Presentation driven by *effects* rather than by a graph goes through cues instead — see the [cue handler library](../nodes.md#cue-handler-library).

### Simulation and Presentation

Nodes that only show something — playing an animation or a sound, writing a visual property — are **presentation** nodes, and the editor marks them with a **Presentation** badge in the title bar. Nodes with no badge are **simulation** nodes: they change gameplay. A presentation state node starts and stops what it shows in the presentation pass the Forge bootstrap runs at the end of each frame, once every node has processed, so something that comes and goes within one frame is never shown, and how long it lasts is counted in physics steps rather than read from the engine. Gameplay must never depend on what a presentation node writes. See [Simulation and presentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/state/README.md#simulation-and-presentation).

The badge shows the kind a node has in its graph: a simulation node acting on something a presentation node made, such as a Move To flying a cosmetic scene's instance, is presentation there, and its badge says so. In a networked game, clients run what is presentation, and the editor's **Region** menu frames nodes that run only on clients or only on the server: see [Graphs on a client](../networking.md#graphs-on-a-client).

### Snapshots

A graph run can be taken as a snapshot and put back later (`GraphProcessor.CaptureSnapshot` and `RestoreSnapshot`), which is what rollback builds on. A restore runs no node code: it swaps in copies of the node contexts and graph variables, and the presentation pass then shows only what changed. See [Snapshots](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/README.md#snapshots). An entity snapshot takes one of every graph the entity's abilities run, along with the rest of the entity; see [Rolling an Entity Back](../nodes.md#rolling-an-entity-back).

The plugin's nodes that hold something in the engine while they run let go of it for the activation a restore replaces and take hold of it again for the one it brings back, so the engine matches the restored run:

| What the node holds | Nodes |
|---|---|
| A signal connection | Signal Listener, and Nav Move To's avoidance callback |
| An override it puts back when it ends | Collision Override, Force Override, Node Enabled Override (the four simulation aspects) |
| A group membership | Node Group |
| A debug marker | the monitored physics queries and Force Override, which draw a new one on their next step |

What a graph spawned with Scene or Instantiate Scene belongs to the world, not to the graph, so a restore doesn't take it back. Custom nodes follow the same rules, described in [Rollback-safe nodes](nodes/custom-nodes.md#rollback-safe-nodes).

## Subgraphs

State nodes have **Subgraph** output ports in addition to regular Event output ports. Both emit a regular message when the state node activates, but the critical difference is what happens when a disable signal is sent:

- **Event ports (e.g., OnActivate)**: Downstream nodes are **independent** of the port's lifetime.
- **Subgraph ports**: Downstream state nodes are **owned by the port**. When a disable-subgraph signal is sent through the port, it forcefully deactivates any active state nodes reached through Subgraph connections.

When a state node deactivates, all of its Subgraph ports are automatically cleaned up. But custom state nodes can also control individual Subgraph ports independently while the node remains active, enabling patterns like switching between different active subgraphs.

For a deep dive, see [Subgraphs](subgraphs.md).

## Variables and Data

Graphs define **variables** that hold mutable state during execution. Variables are scoped to a single graph execution instance.

Nodes read data through **input properties** resolved at runtime by **property resolvers**, which can pull values from:

- **Graph variables**: Mutable values local to this graph execution.
- **Shared variables**: Entity-level values accessible by all graphs on the same entity.
- **Attributes**: Entity attribute values.
- **Tags**: Whether the entity has a specific tag.
- **Activation context**: Data passed when the ability was activated.
- **Comparisons**: Boolean expressions composed from other resolvers.
- **Constants**: Fixed values embedded in the graph.

For details, see [Variables and Data](variables.md).

### The `(None)` Input Option

Most input rows always hold a resolver: a fresh slot is seeded with a sensible default (an entity input starts at `Owner`, a numeric input at a constant) so what the editor shows is what runs.

Some inputs instead treat *being unbound* as a state of its own, and those rows offer a `(None)` entry at the top of the resolver dropdown. Picking it removes the binding entirely, which is the only way to author that state — a grant with no source at all rather than the owner, a cue fired with no parameter set rather than zeros, an event raised with no payload. These rows start at `(None)`, so their default matches what the runtime documents, and a collapsed row badges as `(None)`.

The distinction comes from the runtime: a node declares such an input with `IsOptional: true`, and the editor derives the `(None)` entry from that rather than from a per-editor list. An input that merely falls back to a default when unbound (`Entity` → the owner, `Level` → the context level) does *not* get a `(None)` entry, because selecting the equivalent resolver expresses the same thing.

For the full rationale, see the [core Unbound Inputs documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/README.md#unbound-inputs).

### Angles: radians flow, degrees are typed

Every angle that moves between nodes and resolvers is in **radians**. That is what a rotation read off a transform reports, what the trigonometry resolvers take and return, and what core's numeric toolbox — `Lerp`, `Wrap`, `Delta Angle`, `Rotate Towards`, `Pi` — speaks throughout.

Every angle a designer *types* is in **degrees**. A row whose value is authored rather than computed is labelled `(deg)` and its constant field shows degrees while storing the radians the graph runs on, the same way Godot's own inspector presents `Node2D.rotation`. Typing `90` into `Quaternion From Euler Angles` gives a quarter turn with no `Deg To Rad` in front of it.

The conversion belongs to the **constant**, not to the slot, so nothing is converted twice and nothing is converted by surprise:

- A constant in an angle row is degrees. So are the three components when the row is filled with `Vector From Values`, since building a vector out of typed numbers is still typing.
- **Anything else in that row is left alone.** Bind a variable, an attribute, `Entity Rotation 2D` or an `ATan2` into an angle row and it passes through in radians, because that value was computed rather than typed.
- `Deg To Rad` and `Rad To Deg` still exist for the conversions a graph genuinely needs to perform on a computed value.

A row whose unit depends on how the node is configured is never marked as an angle, so nothing on it is converted — `Rotate To`'s **Value** row means seconds under `Duration` and radians per second under `Speed`. Its editor still labels it (`Duration (s)` or `Speed (rad/s)`) by reading the mode; what it cannot do is claim one unit for a constant that would be converted the same way in both.

## Ability Integration

Statescript integrates with the Abilities system through `GraphAbilityBehavior`:

1. When the ability **activates**, the graph starts processing.
2. Each physics step, `OnFixedUpdate(deltaTime)` advances the active state nodes, and each frame `OnUpdate(deltaTime)` advances the few that follow the frame.
3. When the graph **completes** or an **Exit node** is reached, the ability instance ends.
4. If the ability is **canceled**, the graph is stopped and all active nodes are disabled.

For details on the core `GraphAbilityBehavior` API, see the [core Ability Integration documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/ability-integration.md).

### In Godot

In Forge for Godot, you use the **Statescript graph editor** to create graphs visually, and `StatescriptAbilityBehavior` (a Godot resource) to link them to abilities:

1. Create a `StatescriptGraph` resource.
2. Double-click it to open the Statescript editor and start designing your graph visually.
3. Create a `ForgeAbilityData` resource.
4. Set the ability's `AbilityBehavior` to a `StatescriptAbilityBehavior`.
5. Assign your `StatescriptGraph` to the behavior's `Statescript` property.

The `ForgeEntity` node drives graph updates on two rails: `Abilities.UpdateAbilities(delta)` in its `_Process` method, and `EntitySimulation.Advance` in its `_PhysicsProcess` method, which advances effects and then runs `Abilities.FixedUpdateAbilities`. `ForgeBootstrap` begins each `ForgeEntity`'s tick, restarting its random and taking its input frame, before any of them advances. If you implement `IForgeEntity` directly, you must drive **both** yourself — the timers and the built-in nodes that move a body, steer an agent or query physics (Move To, Rotate To, Look At, Nav Move To, Force Override, Overlap, Ray, Sweep, Line Of Sight) only run on the fixed rail, and a host that never calls it leaves them activated and stuck. Restart its random each step too: call `EntitySimulation.Tick(entity, tick, delta)`, which restarts it and then advances, or, when entities affect each other, `EntitySimulation.BeginTick` for all of them before `EntitySimulation.Advance` for any. And present it: the bootstrap presents only `ForgeEntity` nodes, so call `Abilities.PresentAbilities()` once per frame, after every update of that frame, or its presentation nodes never show anything.

> **Threaded physics is not supported.** Overlap, Ray, Sweep and Line Of Sight run their first query during activation, so that a watch reports what is already there on the frame it begins rather than one frame later. Activation happens wherever the graph was driven from, which isn't always a physics step: an ability activated from `_Input` or `_Process` starts its graph there. Godot only guarantees `World2D`/`World3D.direct_space_state` inside `_physics_process` when `physics/2d/run_on_separate_thread` or `physics/3d/run_on_separate_thread` is on, so those settings must stay off.

## Loop Detection

Statescript graphs must be **acyclic**. The framework validates this at graph construction time and rejects connections that would create loops.

## Documentation

- [Designing Graphs](designing-graphs.md): How to think in Statescript: what belongs in a graph, how to shape one, and the usual mistakes.
- [Nodes](nodes/README.md): Built-in node index for Forge for Godot, with Godot-specific node pages where needed.
- [Subgraphs](subgraphs.md): Deep dive into subgraph lifetime, patterns, and common pitfalls.
- [Variables and Data](variables.md): Variables, shared variables, and property resolvers.
- [Statescript Enums](enums.md): Authoring integers by name, and naming a Switch's cases or a State Machine's states.
- [Property Resolvers](resolvers/README.md): Index of the resolver set available in Forge for Godot, with local pages for Godot-specific resolver resources.
- [Physics Debug Drawing](physics-debug-drawing.md): What the query nodes and resolvers draw, and the one switch that turns it on.
- [Custom Statescript Nodes](nodes/custom-nodes.md): How to create custom Action, Condition, and State nodes for Godot.
- [Custom Resolvers](custom-resolvers.md): Creating custom property resolvers to expose game-specific data.
- [Custom Editors](custom-editors.md): Creating custom node and resolver editors for the Statescript graph editor.
- [Core Statescript Documentation](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/README.md): API reference and C# code examples.
