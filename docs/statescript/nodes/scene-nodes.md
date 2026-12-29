# Scene Nodes

> **Namespace:** `Gamesmiths.Forge.Godot.Core.Statescript.Nodes.Action` and `.State`
>
> **Add Node group:** Action → **Scene**, State → **Scene**
>
> **Network kind:** Presentation for Instantiate Scene and Scene, Simulation for the rest

These nodes are **Godot-only** — there is no core Forge counterpart, so this page is their reference rather than a Godot-authoring supplement to one.

They cover the two things a graph does to the scene tree itself: putting scenes into it, and moving or removing nodes already in it. Godot groups round it off, since a group is how a level names a set of nodes that no path or hierarchy walk can reach.

## The instantiating pair

`InstantiateScene3D`/`InstantiateScene2D` (Action) spawn and forget. `Scene3D`/`Scene2D` (State) own what they spawned: the instance is created on activation and freed on deactivation, so a summon lasts exactly as long as the node does.

What they spawn belongs to the world rather than to the graph, so restoring a [graph snapshot](../README.md#snapshots) neither frees an instance spawned after it nor brings back one freed since. In a level with a [`ForgeWorldHistory`](../../nodes.md#forgeworldhistory), an instance that is an entity goes to limbo rather than being freed when the State node lets go of it, as [Queue Free](#queue-free) sends one, so rolling the level back to while the node held it brings it back. A cosmetic instance a graph of the client's own player makes in a [networked session](../../networking.md#its-own-player) isn't in the level history, so it's freed as in any other level, while a networked one waits in the session's limbo, as under [Queue Free](#queue-free).

They are a 2D/3D pair even though a scene carries its own dimension, because the *transform* the graph hands them does not: Position and Rotation are a `Vector3` and a `Quaternion` in 3D, and a `Vector2` and a single angle in 2D — a `Rotation (deg)` row, [typed in degrees](../README.md#angles-radians-flow-degrees-are-typed).

### Settings

| Setting | Values | Meaning |
|---|---|---|
| **Parent** | `CurrentScene`, `Entity`, `Node` | Where the instance is added. `Entity` uses the Parent Entity row's node, `Node` uses the Parent Node row. |
| **Pass ownership** | checkbox, default on | Calls `IInstantiationReceiver.OnInstantiated(owner, source)` on the instance with the ability's owner and source, which is how a spawned `ForgeProjectile3D` learns who fired it. |
| **Restart On Retrigger** | checkbox, default off | **State nodes only.** When a message reaches the node while its instance lives, frees the instance and spawns a new one with a fresh lifetime; off, the message is ignored. The subgraph is disabled first and starts over for the new instance, since whatever ran in it was working on the one that was freed. |

### Inputs

| Index | Label | Type | Notes |
|---|---|---|---|
| 0 | Scene | `PackedScene` | Required. Authored with the **Constant** scene resolver, or read from a `Scene` variable. |
| 1 | Position | `Vector3` / `Vector2` | Optional. **Unbound means "where the caster is"** rather than the world origin, which is the sane default for an instance that only cares about rotation. Under `Entity` parenting that is the Parent Entity's node; under the other two, where the Parent Entity row is not shown, it is the ability's owner. |
| 2 | Rotation | `Quaternion` / `double` | Optional. Unbound, and in 3D a zero quaternion, leave the scene's authored rotation. |
| 3 | Parent Entity | `IForgeEntity` | **Shown under `Entity` parenting only.** What the instance is parented to, and what an unbound Position is measured from. |
| 4 | Parent Node | `Node` | **Shown under `Node` parenting only.** |
| 5 | Lifetime | `double` | **State nodes only.** Seconds before the node self-deactivates, counted in fixed steps. Zero or less means "until aborted". |

### Outputs and ports

| Kind | Index | Name | Type | Notes |
|---|---|---|---|---|
| Output | 0 | Instance | `Node` | What was spawned. |
| Output | 1 | Instance Entity | `IForgeEntity` | The entity on the instance, when it has one. |
| Port | 4 | OnLifetimeEnd | Event | **State nodes only.** Emits when the lifetime elapses, as opposed to an abort. |

**Placement happens before parenting.** The transform is applied as a *local* one through the parent's transform, because `AddChild` readies the instance and a scene that measures its own position in `_Ready` — `ForgeProjectile3D` recording where it launched from — has to see the position it was actually spawned at. The same ordering is what lets Godot handle physics interpolation unaided: entering the tree resets the instance at the transform it already has, and a second, deferred reset at the end of its first frame or tick covers anything `OnInstantiated` or `_Ready` moves afterwards. These nodes add no reset of their own, because an explicit one would cancel that deferred half.

**Cosmetic scenes show everywhere; networked scenes are the server's.** Instantiate Scene and Scene are presentation nodes, so in a [networked session](../../networking.md#graphs-on-a-client) every machine that shows the entity makes its own instance of a cosmetic scene, a client as the server says, and a node acting on the instance, such as a Move To flying it, is presentation in its graph. A scene whose own `ForgeEntity` is networked is the server's to spawn, which sends it to every client: on a client these nodes instantiate nothing for it and write no output, except in a graph of the client's [own player](../../networking.md#its-own-player), where they make it ahead of the server and the server's spawn binds it. While a correction runs ticks again on the client predicting the entity, these nodes find what those ticks made instead of instantiating again, by the node, the tick and how many it made before in the tick: they write it to their outputs again, and a Scene node holds it again and frees it as it ends. A node that executes in another tick than it first did, as after a wind-up the correction makes longer, takes the nearest instance of a tick up to that one that no longer makes it, or else of a later tick. It stays where it is by then rather than being placed again, since other entities a position can depend on aren't back where they were. Either way it has to be of the same scene and made under the same parent, wherever a graph moved it since: where the correction picks another scene, or puts it on another target, the old instance is freed and a new one made. A correction also makes the cosmetic instances its ticks make only now, as in a run the client hears of late, but not one that's gone already, such as a burst that freed itself. One the graph freed already is made again too, since the corrected ticks can keep it longer, and is freed again where they end it, so its `_Ready` can run a second time for an instance nobody sees. What no tick that runs again makes is freed, taking along what was moved under it, as Queue Free does, except the cosmetic instances that stay, which go back under the parent they were made under. What they spawn on the server belongs to the same player as the entity the graph runs on, unless the scene's entity already has a `NetworkOwner`.

## Queue Free

Frees a node from the scene, guarded against a node that has already been freed. Unpaired: a node to free is a node in either dimension. A [`ForgeEntity`](../../nodes.md#forgeentity) freed with it is torn down: its abilities are cancelled, and its effects end, their cues with them.

The node an entity of a [`ForgeWorldHistory`](../../nodes.md#forgeworldhistory) lives on goes to limbo instead of being freed, so rolling the level back brings the entity back, and so does one a client predicts in a [networked session](../../networking.md#its-own-player): it waits hidden until the server's despawn of it, and a correction to while it was there brings it back. One freed any other way, as by freeing a node above the one it lives on, leaves the client's timeline for good, and the server's spawn of it, if it arrives later, makes another.

| Index | Label | Type | Notes |
|---|---|---|---|
| 0 | Node | `Node` | Required. |

## Reparent

Moves a node under a new parent — the stick-to-target, pick-up and drop primitive.

| Setting | Values | Meaning |
|---|---|---|
| **Keep World Transform** | checkbox, default on | Off keeps the node's position *relative to its parent*, which is what attaching to a hand or a socket marker wants. |

| Index | Label | Type | Notes |
|---|---|---|---|
| 0 | Node | `Node` | Required. The node that moves. |
| 1 | New Parent | `Node` | Required. The node it moves under. |

Neither row falls back to the ability's owner, unlike the [interop nodes](interop-nodes.md): "reparent me" and "reparent onto me" are different questions and an empty row reads as neither. The three reparents Godot rejects outright — a node with no parent, a node moved onto itself, and a node moved under its own descendant — are checked here first and reported as authoring warnings instead of engine errors.

Reparenting takes the node out of the tree and back in, and re-entry resets its physics interpolation, so a node that jumps because **Keep World Transform** is off lands in one frame without this node doing anything about it.

## Godot groups

A Godot group is a name attached to scene nodes, and it is the one way to reach a set assembled by hand across a level — every spawn point, every cover marker, a whole patrol. Reading a group is the [`Nodes In Node Group` and `Entities In Node Group` resolvers](../resolvers/scene-graph-resolvers.md#godot-groups); these three nodes write to one.

| Node | Arch | Setting | Input | Behavior |
|---|---|---|---|---|
| `AddToNodeGroupNode` | Action | **Group** (text) | Node (required) | Puts the node in the group permanently. |
| `RemoveFromNodeGroupNode` | Action | **Group** (text) | Node (required) | Takes it out permanently. |
| `NodeGroupNode` | State | **Group** (text) | Node (required) | Holds the membership for as long as the node is active, removing it on deactivation *or abort*. |

All three are dimension-neutral: a group is a name in the scene tree, not a physics concept.

**Only a membership the node added is one it removes.** `NodeGroup` checks whether the node was already in the group when it activated, and leaves it alone if it was — a node the level author put in the group was never this ability's to take away.

The consequence is that **the membership lasts exactly as long as the hold that added it**, and a second hold over the same node and group is a no-op in both directions: it adds nothing on activation and removes nothing on deactivation. So the node leaves the group when the *adding* hold ends, whether that is before or after the other one — it is not a reference count, and it is not "whichever ends last" the way the value overrides in [Interop Nodes](interop-nodes.md) are. A group is a set, so the second hold has nothing to add and nothing to give back; two abilities that need to mark the same node independently want a group each.

## Related Docs

- [Nodes Reference](README.md)
- [Scene Graph and Interop Resolvers](../resolvers/scene-graph-resolvers.md) — `Constant` (scene), `Node Path`, `Node From Entity`, the group readers
- [Interop Nodes](interop-nodes.md)
- [Forge Nodes](../../nodes.md#forgeprojectile2d--forgeprojectile3d) — `ForgeProjectile3D`, the scene these nodes most often spawn
