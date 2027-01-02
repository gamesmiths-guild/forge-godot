# Forge Nodes

This page documents all custom nodes provided by the Forge for Godot plugin.

## Core Nodes

### ForgeEntity

The central node for adding Forge system functionality to any game object.

<img src="images/quick-start/player-scene.png" alt="A player scene with a ForgeEntity holding an attribute set and two effects" width="280">

**Properties:**

- `BaseTags` (ForgeTagContainer): Container for the entity's immutable tags.
- `SharedVariableDefinitions` (ForgeSharedVariableSet): Defines shared variables accessible by all Statescript graphs running on this entity.
- `Networked` (bool): Whether the server simulates the entity and every client shows it, in a [networked session](networking.md#networked-entities). Offline it changes nothing.
- `NetworkOwner` (int, not exported): The multiplayer peer id whose player the entity is: 1 for the server's own, 0 for the world's. Set it on the server before the entity enters the tree.
- `NetworkId` (read-only): The id the entity is known by on every machine in a session.
- `IsMirror` (read-only): Whether the entity is a client's copy of one the server simulates. A mirror doesn't advance or start its own effects and abilities, and holds what the server sends.
- `LagCompensation` (EntityLagCompensation): Whether what a client's actions hit meets the entity where that client was shown it, a moment behind the server: Default, or Never to have them meet it where it is. See [Hits](networking.md#hits).
- `CompensateQueries` (bool): Whether the server runs the entity's ticks, its queries and collisions, and the sweep of a [`ForgeProjectile3D` or 2D](#forgeprojectile2d--forgeprojectile3d) it lives on, against the world as the client whose player it belongs to saw it, as for a shot, a blast or a hitbox. See [Hits](networking.md#hits).
- `CompensationFadeMs` (int): How long that compensation takes to fade out, counted from the entity's first tick. 0 compensates its first tick alone, and a negative value as long as it runs, as one that lives on should, such as a hitbox under its player. The default is 250.
- `IsPredicted` (read-only): Whether the entity is the client's own player, or a networked scene the player's graphs spawned, which the client predicts: it runs live, and the session advances it through each tick its clock simulates rather than the entity advancing itself. See [Its own player](networking.md#its-own-player).

**Description:**

`ForgeEntity` implements the `IForgeEntity` interface and provides a ready-to-use component for any Godot node. It automatically initializes Forge attributes, tags, effects, abilities, and shared variables.

Additionally, `ForgeEntity` drives the entity's simulation on its own:

- **Each physics step** (`_PhysicsProcess`), it calls `EntitySimulation.Advance`. `ForgeBootstrap` has already begun every entity's tick for the session clock's tick (`ForgeManagers.Instance.Clock`, which is the server's on a server in a [networked session](networking.md#the-clock)), before any entity advances: it restarted each random and made each input's frame current, so a roll one entity makes on another, or a graph reading another entity's input, uses the current step. `Advance` runs the input stage and the movement stage, advances timed and periodic effects by the step, then runs the Statescript fixed rail, which holds the timers and the state nodes that move bodies or query physics. See [Simulation Tick](https://github.com/gamesmiths-guild/forge/blob/main/docs/simulation.md). An entity a [`ForgeWorldHistory`](#forgeworldhistory) keeps is begun and advanced by it instead.
- **Each frame** (`_Process`), it calls `Abilities.UpdateAbilities` for the frame-rail graph updates. Once every node has processed, the Forge bootstrap autoload calls `Abilities.PresentAbilities` on every `ForgeEntity` for the presentation pass: the animations, sounds and visual properties its graphs show start and stop there, on the net change since the last frame. An ability one node starts and a later one ends within the same frame is never shown. See [Presentation pass](https://github.com/gamesmiths-guild/forge/blob/main/docs/simulation.md#presentation-pass).
- **Its `Random`** is a `DeterministicRandom` seeded once per entity, which restarts every physics step. Random nodes, random resolvers and chance-to-apply effects on the entity draw from it, so a step's rolls depend only on the seed and the step.
- **Its `Input`** is the input its simulation reads each physics step, or `null` for an entity nobody controls. A [`ForgeInputCollector`](#forgeinputcollector) child sets it to the local player's input. Abilities bound to an input action activate from it, and the input nodes and resolvers read it. See [Input](https://github.com/gamesmiths-guild/forge/blob/main/docs/input.md).
- **Its `Mover`** moves its body in the movement stage of each physics step, or is `null` for an entity the simulation doesn't move. A [`ForgeCharacterMovement2D` or `ForgeCharacterMovement3D`](#forgecharactermovement2d--forgecharactermovement3d) child sets it. See [Movement](https://github.com/gamesmiths-guild/forge/blob/main/docs/simulation.md#movement).
- **In a session**, a networked entity is replicated by the session in its multiplayer branch: the server registers it as it gets ready, a client keeps it as a mirror, or predicts it when it's that client's player, and freeing it on the server despawns it on every client. See [Networking](networking.md#networked-entities).
- **When it's freed**, it's torn down through `EntitySimulation.Teardown`: its abilities are cancelled and cleared, and its effects end with `EffectRemovalReason.Destroyed`, so their components, `OnActiveEffectRemoved` and their cues, as interrupted, learn they ended. What its abilities showed, such as a light a [Node Property Override](statescript/nodes/interop-nodes.md#properties) brightened, ends then too. One freed with `Free()` from inside one of its own changes, such as an effect callback, is torn down once that change unwinds, with its node already gone. Without it, a shared effect still active on a freed entity would keep it in memory. Leaving the tree without being freed, such as when reparented, ends nothing. One a `ForgeWorldHistory` released from limbo has let go of everything already, and is freed without a teardown. See [Ending an entity](https://github.com/gamesmiths-guild/forge/blob/main/docs/simulation.md#ending-an-entity).

**Usage:**

```csharp
// Get a reference to ForgeEntity
var forgeEntity = GetNode<ForgeEntity>("ForgeEntity");

// Access attributes
int health = forgeEntity.Attributes["PlayerAttributes.Health"].CurrentValue;

// Check tags
bool hasFireTag = forgeEntity.Tags.AllTags.HasTag(
    Tag.RequestTag(ForgeManagers.Instance.TagsManager, "element.fire"));
```

#### Rolling an Entity Back

A `ForgeEntity` can be put back as it was after an earlier physics step, like any Forge entity. `EntitySimulation.CaptureSnapshot` takes its attributes, tags, effects, abilities with their Statescript graphs, shared variables, input, random and body, and `EntitySimulation.RestoreSnapshot` puts them back without raising anything. `EntityHistory` keeps the recent steps to roll back to, and replays the ones after. See [Rollback](https://github.com/gamesmiths-guild/forge/blob/main/docs/rollback.md).

```csharp
EntitySnapshot snapshot = EntitySimulation.CaptureSnapshot(forgeEntity);

// ...physics steps later...

EntitySimulation.RestoreSnapshot(forgeEntity, snapshot);
```

What Godot adds:

- **The body** comes back through its [`ForgeCharacterMovement2D` or `ForgeCharacterMovement3D`](#forgecharactermovement2d--forgecharactermovement3d): position, rotation, velocity and floor contact. Godot's physics world can't be rewound, so a replayed step moves the body against the world as it is now.
- **What graphs do in the scene** follows the restore. Nodes that hold something there, such as a Collision Override's layers or the signal a Signal Listener watches, let go of it before the restore and take hold again after. Presentation nodes, such as Node Property Override and Play Animation, show the net change in the presentation pass at the end of the frame.
- **Nodes outside the entity**, scenes its graphs instantiated among them, stay as they are.

Take and restore snapshots between physics steps, from your own code rather than from a signal or handler the simulation raised.

To roll a whole level back together, with the entities that died or were spawned since, add a [`ForgeWorldHistory`](#forgeworldhistory). State a node keeps outside Forge can join the entity's snapshots through the entity's `StateHook`; see [State outside Forge](https://github.com/gamesmiths-guild/forge/blob/main/docs/rollback.md#state-outside-forge).

#### Observing an Entity from a Godot Node

Forge exposes its runtime state through plain C# `event` members rather than Godot signals, so a UI node subscribes to them directly on the manager that owns the state. These are change notifications — distinct from the Forge [Events system](https://github.com/gamesmiths-guild/forge/blob/main/docs/events.md), which is a tag-routed bus for simulation logic. Four feeds cover everything a HUD reads:

| What you are drawing | Feed | Reached through |
|---|---|---|
| A single value — health bar, mana globe | [`EntityAttribute.OnValueChanged`](https://github.com/gamesmiths-guild/forge/blob/main/docs/attributes.md#from-outside-the-attributeset) | `Entity.Attributes["Set.Attribute"]` |
| Status icons, state-driven visuals | [`EntityTags.OnTagsChanged`](https://github.com/gamesmiths-guild/forge/blob/main/docs/tags.md#reacting-to-tag-changes) | `Entity.Tags` |
| A buff bar | [`EffectsManager` change notifications](https://github.com/gamesmiths-guild/forge/blob/main/docs/effects/README.md#observing-effects) | `Entity.EffectsManager` |
| An ability bar or action slots | [`EntityAbilities` change notifications](https://github.com/gamesmiths-guild/forge/blob/main/docs/abilities.md#observing-abilities) | `Entity.Abilities` |

Each is a plain `event`, so the pattern is the same for all four — subscribe once the entity is ready, unsubscribe when the observer leaves the tree:

```csharp
public partial class EntityHud : Control
{
    [Export]
    public ForgeEntity? Entity { get; set; }

    private EntityAttribute? _health;

    public override void _Ready()
    {
        if (Entity is null)
        {
            return;
        }

        _health = Entity.Attributes["CharacterAttributes.Health"];
        _health.OnValueChanged += HandleHealthChanged;

        Entity.Tags.OnTagsChanged += HandleTagsChanged;

        Entity.EffectsManager.OnActiveEffectAdded += HandleEffectAdded;
        Entity.EffectsManager.OnActiveEffectChanged += HandleEffectChanged;
        Entity.EffectsManager.OnActiveEffectRemoved += HandleEffectRemoved;

        Entity.Abilities.OnAbilityGranted += HandleAbilityGranted;
        Entity.Abilities.OnAbilityChanged += HandleAbilityChanged;
        Entity.Abilities.OnAbilityRemoved += HandleAbilityRemoved;
    }

    public override void _ExitTree()
    {
        if (Entity is null)
        {
            return;
        }

        if (_health is not null)
        {
            _health.OnValueChanged -= HandleHealthChanged;
        }

        Entity.Tags.OnTagsChanged -= HandleTagsChanged;

        Entity.EffectsManager.OnActiveEffectAdded -= HandleEffectAdded;
        Entity.EffectsManager.OnActiveEffectChanged -= HandleEffectChanged;
        Entity.EffectsManager.OnActiveEffectRemoved -= HandleEffectRemoved;

        Entity.Abilities.OnAbilityGranted -= HandleAbilityGranted;
        Entity.Abilities.OnAbilityChanged -= HandleAbilityChanged;
        Entity.Abilities.OnAbilityRemoved -= HandleAbilityRemoved;
    }

    private void HandleHealthChanged(EntityAttribute attribute, int change) =>
        SetHealthBar(attribute.CurrentValue, attribute.Max);

    private void HandleTagsChanged(TagContainer allTags) => RefreshStatusIcons(allTags);

    private void HandleEffectAdded(ActiveEffectHandle handle) => AddBuffIcon(handle);

    private void HandleEffectChanged(ActiveEffectHandle handle) => RefreshBuffIcon(handle);

    private void HandleEffectRemoved(ActiveEffectHandle handle, EffectRemovalReason reason) => RemoveBuffIcon(handle);

    private void HandleAbilityGranted(AbilityHandle handle) => AddAbilitySlot(handle);

    private void HandleAbilityChanged(AbilityHandle handle) => SetSlotEnabled(handle, !handle.IsInhibited);

    private void HandleAbilityRemoved(AbilityHandle handle) => RemoveAbilitySlot(handle);
}
```

Two Godot-specific points:

- **Always unsubscribe in `_ExitTree`.** A `ForgeEntity` you observe from elsewhere — an enemy's health bar, a targeting frame — usually outlives the observer, and a handler on a freed node throws.
- **`ForgeEntity` builds its managers in `_Ready`**, so a node that subscribes must run after it. Rely on Godot's bottom-up `_Ready` order (children first) by subscribing from `_Ready` on an ancestor of the entity, or otherwise defer subscription until after the entity is ready.

Both `ActiveEffectHandle` and `AbilityHandle` are stable for the whole life of what they point at, which makes them good dictionary keys for the icon or slot they belong to. Each is still readable inside its removal handler and invalid immediately after, so read the name, stacks, level or duration there rather than storing the handle for later.

The feeds carry more than the lifecycle shown above. `EffectsManager` also reports applications, executions and denials; `EntityAbilities` reports activation, ending and refused activations — `OnAbilityActivationFailed` is the one to hook for "why did nothing happen when I pressed the button", since it also fires for activations driven by triggers and Statescript nodes. See the linked core pages for the full tables.

### ForgeInputCollector

Collects the local player's input for its parent `ForgeEntity`, one frame per physics step.

**Properties:**

- `AimSource` (ForgeAimSource): Where the aim comes from: `None`, `MouseGround3D` (the point under the cursor on the ground, as `AimActivationData.FromMouseGround` finds it), `Camera3D` (what the active camera looks at) or `Mouse2D` (the point under the cursor in 2D).
- `AimCollisionMask` (3D physics layers): What a 3D aim's ray hits.

**Description:**

Add it as a child of the player's `ForgeEntity`. On ready it gives the entity an `Input` carrying the project's input actions and vectors, two project settings:

| Setting | Holds |
|---|---|
| `forge/input/actions` | The input actions, in the order that gives each its slot. Up to 64. |
| `forge/input/vectors` | Analog vectors, each written as four comma-separated actions: negative x, positive x, negative y, positive y. Up to 4. |

Every physics step, before any other node's, it submits one frame:

- **Presses and releases** are caught from unhandled input as they arrive. A press the interface consumes never reaches the game, not even as held, until it is let go. A tap shorter than a physics step still counts as a press and a release.
- **Held actions, vectors and the aim** are sampled when the step begins. A vector comes from `Input.GetVector` over its four actions, so a stick and four keys behave the same.

- **Pausing the tree** drops the presses and releases caught but not yet sent, and on resuming the collector reads what is held afresh: a button held through the pause, or pushed during it, is held without a press.

When the collector leaves the tree it submits an empty frame, so nothing it held stays held.

In a [networked session](networking.md#networked-entities), a networked entity's collector reads the devices only on the machine whose player owns the entity (`NetworkOwner`); everywhere else it submits nothing, and the server hands the owner's input to the entity instead.

Abilities whose `ForgeAbilityData` names an input action activate from it, and the input nodes and resolvers read it through their **Input Source**. See [Input is read from the Input Source](statescript/nodes/input-action-node.md#input-is-read-from-the-input-source).

### ForgeCharacterMovement2D / ForgeCharacterMovement3D

Walks the character body an entity lives on from the entity's input, once per physics step.

**Properties:**

- `SpeedAttribute` (string): The attribute the walking speed comes from, picked from the project's attribute sets. Its decimal places give its unit: a `Speed` of `500` with two decimal places walks at 5 units per second.
- `Acceleration` (float): How fast the body speeds up toward the move vector, in units per second squared. The default is 45 in 3D and 4500 in 2D.
- `Friction` (float): How fast the body slows down with no move input, in units per second squared. The default is 60 in 3D and 6000 in 2D.
- `BlockingTags` (ForgeTagContainer): While the entity has any of these tags, the body doesn't walk or turn.
- `FaceAim` (bool): Whether the body turns to face the input's aim.
- `Visual` (Node3D / Node2D): The child that shows the body. When the client predicting the entity puts the body right, the visual eases from where it was shown instead of jumping with it. Unset, a correction shows at once.
- `CorrectionEasing` (float): How long a correction takes to ease out, in seconds. The default is 0.15.
- `CorrectionSnapDistance` (float): How far a correction may move the body and still ease; one that moves it further, as a respawn does, shows at once. The default is 2 units in 3D and 200 pixels in 2D.
- `MoveRelativeToAim` (bool, 3D): Whether the move vector turns with the aim's heading, as in first person: forward walks where the player looks.
- `JumpSpeed` (float): How fast a jump leaves the ground, in units per second. Zero, the default, doesn't jump. A floating 2D body doesn't jump.
- `GravityScale` (float): How many times the project's default gravity the body falls by. The default is 1. More makes a jump shorter and quicker.
- `AirControl` (float): The share of `Acceleration` and `Friction` the body steers by in the air. The default, 1, steers as on the ground.
- `KeepAirSpeed` (bool): Whether the body keeps its speed in the air, as in an arena shooter: the input only adds speed toward where it points, up to the walking speed, and nothing slows the body down, so a jump's run-up or a [blast's](shots.md#blasts-and-knockback) push carries it.
- `MoveLeft`, `MoveRight`, `MoveForward`, `MoveBack` in 3D, or `MoveLeft`, `MoveRight`, `MoveUp`, `MoveDown` in 2D: The four input actions of the move vector. They default to `move_left`, `move_right`, `move_up` and `move_down`.
- `Jump` (string): The input action that jumps, pressed on the ground. The default is `jump`.

**Description:**

Add it as a child of a `ForgeEntity` that sits inside a `CharacterBody3D` or `CharacterBody2D`, usually next to a [`ForgeInputCollector`](#forgeinputcollector). It becomes the entity's `Mover` and runs in the movement stage of the entity's tick: after the abilities bound to the tick's input activate, and before effects advance and graphs run.

Each step, the component:

1. **Applies gravity.** In the body's grounded motion mode, a body that wasn't on the floor after the last step gains the project's default gravity times `GravityScale`. The floating motion mode has none.
2. **Walks.** The move vector is the entity's input read with `GetVector` over the four move actions, so a registered vector and four buttons both work. The body's velocity moves toward the move vector times the speed by `Acceleration`, or toward zero by `Friction` when there's no move input.
   - **3D:** the body walks on X and Z. `MoveForward` walks toward -Z.
   - **2D, floating motion mode** (top-down): the body walks on both axes.
   - **2D, grounded motion mode** (side view): the body walks on X only, from the axis of `MoveLeft` and `MoveRight` alone. Register those as actions rather than in a vector with up and down: a vector cuts a diagonal to a length of 1, so holding up would slow the walk.
3. **Turns** to face the input's aim direction in world space, with `FaceAim` on.
4. **Jumps** when the jump action was pressed on the ground, with a `JumpSpeed`.
5. **Moves** with `MoveAndSlide`, and records whether the body ended on the floor.

In the air, the walk steers by `AirControl`, or with `KeepAirSpeed` only adds speed. `Knockback(impulse)` adds to the body's velocity from a tick, as a blast does, and lifts it off the ground when it points up; a client's mirror ignores it, since the server's push arrives with the body.

While the entity has a blocking tag, the component skips steps 2 and 3: the walking velocity drops to zero, the facing stays put, and the body still falls. A dash's [Move Body](statescript/nodes/spatial-nodes.md#move-body) then sweeps the body on its own. Give the dash ability a tag such as `movement.block` while it runs, and list that tag here.

The component owns the body's velocity. [Nav Move To](statescript/nodes/navigation-nodes.md) writes a velocity for the game's own controller to move by, so it doesn't combine with this component.

It captures and restores the body for rollback: position, rotation, velocity and whether the body is on the floor. A restore also refreshes the body's floor, wall and ceiling contacts for the restored place, so the [character readers](statescript/resolvers/spatial-getters.md#the-character-readers) see them right away. What the body's last move reported, such as its real velocity, reads as standing still until it moves again. A restore that puts the body exactly where it already is, as each step of a [replay](#forgeworldhistory) ends with, leaves it alone, so its next move starts from the contacts its last one found. Custom movement can implement the same contract; see [Movement](https://github.com/gamesmiths-guild/forge/blob/main/docs/simulation.md#movement).

On the client that predicts the entity, a custom mover can also implement `ICorrectionReceiver` to ease what shows its body. After each correction the session calls its `EaseCorrection(moved)`, with where the body was shown before from where it is now, in global space: add it to what is left of the one before, show the body that far off, and bring that back to zero over a few frames.

For blasts to push the body, a custom mover can also implement `IKnockbackReceiver`. A [blast](shots.md#blasts-and-knockback) calls its `Knockback(impulse)` with the velocity to add, in global space: add it to the velocity the mover captures, so it rolls back with the tick. A client's mirror is never pushed, since the server's push arrives with the body.

**Usage:**

```text
Player (CharacterBody3D)
├── CollisionShape3D
└── ForgeEntity
    ├── ForgeAttributeSet          AttributeSetClass = MovementAttributes
    ├── ForgeInputCollector        AimSource = MouseGround3D
    └── ForgeCharacterMovement3D   SpeedAttribute = MovementAttributes.Speed, FaceAim = on
```

### ForgeHitbox2D / ForgeHitbox3D

A part of an entity a shot can hit, as a head or a torso: a static body of collision shapes that moves with the entity's animation, under a `BoneAttachment3D` (or a bone's `RemoteTransform2D` target) or anywhere under the entity's body.

**Properties:**

- `Tags` (ForgeTagContainer): The tags a hit on the part reports, such as one for a head.
- `StrengthScale` (float): How much a hit on the part scales a shot's strength by. The default is 1; a head that takes double has 2.

Put it on a layer of its own, which the entity's movement doesn't collide with and shots do. See [Hitboxes](shots.md#hitboxes).

### ForgeHitboxes2D / ForgeHitboxes3D

The hitboxes of an entity: every `ForgeHitbox2D` or `ForgeHitbox3D` under the entity's body, found as it gets ready, and the animators that pose them. Add it next to the entity's `ForgeEntity`.

**Properties:**

- `Animators` (NodePath array): The AnimationPlayer and AnimationTree nodes that pose the hitboxes.

On the server, it records where each hitbox stands against the entity's body every tick, so a lag-compensated shot meets the hitboxes as the shooter's client showed them, with the body. The animators it names advance in physics ticks, before the entities' ticks, and a Play Animation node plays them on a dedicated server too. See [Hitboxes](shots.md#hitboxes).

### ForgeWorldHistory

Keeps the recent physics steps of every `ForgeEntity` under its parent, so the game can pause and roll the whole level back together.

**Properties:**

- `HistorySeconds` (double): How far back the level can be rolled, in seconds. The default is 5.

**Description:**

Add it to a level, under the node the level's entities live under. On ready it takes every `ForgeEntity` under its parent, and entities spawned there later join as they become ready. In a [networked session](networking.md#its-own-player) a client's session advances its own player and holds its mirrors, so the history takes in neither, nor the entities in the cosmetic scenes its own player's graphs show, and a placed entity it held leaves it as the client makes it a mirror. An entity moved out from under its parent leaves the history still holding on to everything, since it lives on, and can join another, while one moved out of limbo comes back to life as it is; a history taken out of the tree and put back takes its entities back and starts over. From then on it runs them through a core [`WorldHistory`](https://github.com/gamesmiths-guild/forge/blob/main/docs/rollback.md#world-history):

- **Each physics step**, right after the input collectors, it begins every entity's tick, advances each in the order they joined, and records the step. An entity whose processing is off, by its own physics step or a disabled ancestor, isn't advanced but is still recorded. `ForgeBootstrap` and the entities' own physics steps leave its entities alone. The history numbers the steps itself, so they carry on from a step rolled back to.
- **An entity that dies goes to limbo** instead of being freed. The [Queue Free](statescript/nodes/scene-nodes.md#queue-free) node on the node an entity lives on, a [Scene](statescript/nodes/scene-nodes.md) node letting go of an entity it spawned, or `Despawn(entity)` from code, takes it out of the world: its node leaves processing, physics and visibility, and is freed once no step held has it, without a [teardown](#forgeentity), since it let go of everything as it went to limbo. An entity freed any other way can't come back, so the history forgets it and warns, and it's torn down.
- **An entity spawned into the level is seeded from the step**, and its place among that step's spawns, rather than at random (a networked entity in a session rolls from the session's seed instead), so one a replay spawns again rolls the way the one spawned first did.
- **`Seek(tick)`** shows the level as a step held left it: every entity in it then is restored, entities that died since come back from limbo, and entities spawned since go there. Bodies are put in place without interpolating.

Pause the tree to stop the level. The node pauses with it, so the level always stops between two steps. While paused, seek to any step from `History.OldestTick` to `History.NewestTick`, back or forward, as often as needed. Unpausing continues from the step shown: the steps after it are left behind, the entities spawned in them are freed, and the ones that died in them live on. The first physics step after a seek records nothing, which lets the physics server catch up with the bodies the seek put back before a step queries them.

Everything the level must bring back lives in Forge: attributes, tags, effects, abilities and their graphs, shared variables, input, and the bodies the movement components move. A [GDScript ability](gdscript.md#prediction-and-rewind) comes back only when its script is predicted. A script's own fields stay as they are, unless they go through the entity's `StateHook`. On screen, the next presentation pass shows the restored state:

- **Cues** follow the rollback: the persistent cues of effects it took away end, and those it brought back start again. See [Cues after a restore](https://github.com/gamesmiths-guild/forge/blob/main/docs/cues.md#cues-after-a-restore).
- **Graph presentation nodes** show the restored activations. A [Play Animation](statescript/nodes/presentation-nodes.md#animation) still running shows the pose the restored step gives it, and a [Play Audio](statescript/nodes/presentation-nodes.md#audio) waits while the game is paused and plays on from the right place once it isn't.
- **Particle systems** on an entity that the seek showed, hid or moved start over if they're emitting, since particles can't go back with the level: a hidden system would otherwise keep its particles where they froze, and a moved one where it was.
- **Views** that read Forge state every frame, rather than waiting for change events, show it straight away.

**Replaying.** With `Replaying` on, each physics step runs the step after the one shown again, from the recording and with the input frames it was recorded with, through [`WorldHistory.Replay`](https://github.com/gamesmiths-guild/forge/blob/main/docs/rollback.md#replaying-a-world), instead of a live step. `Desynced` is raised for each step that came out differently from the recording, with a `WorldDesync` that can describe every value that differed. The level stays as the recording left each step, and waits at the newest step held until `Replaying` is turned off. Seek, turn `Replaying` on and unpause to watch the level play back; anything a step did that a replay can't do again, such as a body moved by hand between steps, shows up as a desync. Bodies pressed into each other can also show one: how Godot pushes overlapping bodies apart depends on physics state a rollback can't reach, so a replay can leave one a thousandth of a unit from where it was recorded.

`LastRecordTime` and `LastRecordBytes` say what recording the last step cost, for a readout like the Rewind sample's.

**Usage:**

```text
Level (Node3D)
├── Player (CharacterBody3D)
│   └── ForgeEntity ...
├── Spawned (Node3D)
│   └── Enemy (CharacterBody3D)
│       └── ForgeEntity ...
└── ForgeWorldHistory              HistorySeconds = 5
```

```csharp
// From a pause menu that keeps processing while the tree is paused.
GetTree().Paused = true;

// One second back, at 60 physics steps per second.
worldHistory.Seek(worldHistory.History.NewestTick!.Value - 60);

// Carries on from there.
GetTree().Paused = false;
```

```csharp
// Or plays the steps after it again, checking each against the recording.
worldHistory.Desynced += desync => GD.Print($"Step {desync.Tick} ran differently:\n{desync.Describe()}");
worldHistory.Replaying = true;
GetTree().Paused = false;
```

### ForgeNetworkSession

Hosts or joins a networked session over Godot's high-level multiplayer, on ENet, and runs the Forge network session on top of it every physics step: the handshake, the clock, the players' input up to the server, and the world's state down to every client. One per scene that plays online. See [Networking](networking.md) for the setup.

**Properties:**

- `Port` (int): The port to host on or join. The default is 7777.
- `MaxClients` (int): How many clients a server accepts, or 0 for as many as ENet allows (4095). The default is 4.
- `Manifest` ([`ForgeNetworkManifest`](resources.md#forgenetworkmanifest)): The asset manifest both ends build their registry from. Left empty, the project's is used.
- `ReplicateScriptContextData` (bool): Whether the data GDScript applies effects and activates abilities with travels to clients, as registered C# data does. Set it alike on both ends. See [GDScript](gdscript.md#networking). The default is off.
- `InputEventTags` ([`ForgeTagContainer`](resources.md#forgetagcontainer)): The tags a player may raise as input events with `RaiseInputEvent(tag)`, children included. The server raises only these from what a client sends. Set it alike on both ends. See [What a client sends](networking.md#what-a-client-sends).
- `LocalPlayer` ([`ForgeEntity`](#forgeentity)): The entity this machine's player controls, whose input a client sends up each tick. Set by the session to the networked entity with an input that this machine's peer owns, as it appears.
- `SpawnParent` (Node): Where a client adds the entities the server spawns. Left empty, the current scene.
- `RelevancyRadius` (float): How far from every entity a client owns another entity can be and still reach that client, or 0 for everything everywhere. Read as hosting starts.
- `SendRate` (NetworkSendRate): How often the server sends each client the world: every tick, every second tick or every fourth. The default is every second tick, 32 a second at a 64 Hz tick. Read as hosting starts.
- `InterpolationMode` (InterpolationDelayMode): Fixed, at `InterpolationDelayMs`, or Adaptive, worked out from how the state packets arrive: one send interval on a steady link, more for jitter and loss. The default is Fixed.
- `InterpolationDelayMs` (int): How far behind the newest state it holds a client shows the server's entities, their bodies and everything else the server sent of them, when the mode is Fixed or an adaptive one hasn't measured the link yet. The default is 70, a little over two sends at 32 a second.
- `AdaptiveDelayMinMs`, `AdaptiveDelayMaxMs` (int): The bounds of an adaptive delay. One send interval is the shortest whatever the minimum says. The defaults are 0 and 250. Read as the client joins.
- `InterpolationSnapDistance` (float): How far apart two states of a body may be, in units, for a client to ease between them. One further, as a respawn makes, shows the body where it went at once, and at 0 every move does. The default is 2.
- `MaxRewindMs` (int): How far back the server tests a client's shots. A client shown the world further behind is compensated this far and leads the rest. The default is 500. Read as hosting starts. See [Hits](networking.md#hits).
- `LeadMarginTicks` (int): How many ticks beyond a round trip a client runs ahead of the server. The default is 2.
- `LeadToleranceTicks` (int): How far a client's clock may drift from its target, in ticks, before it's steered toward it. The default is 1.
- `BodyPositionSteps`, `BodyVelocitySteps`, `BodyRotationBits` (int): How finely bodies are rounded as they travel: steps in a unit, steps in a unit per second, and bits a rotation component. The defaults are 1000, 100 and 9. Read as the session hosts or joins; a client whose values differ from the server's is refused.
- `LatencyMs`, `JitterMs`, `LossPercent`: The network conditioner, applied to this machine's outgoing packets. Changeable while playing. A release export ignores them.

**Signals:** `PeerJoined(peerId)` and `PeerLeft(peerId)` on the server; `Connected`, `Refused(reason)` and `Disconnected` on a client; `LocalPlayerChanged(player)` on both. The C# event `InputTaken` is raised on the server every physics step for every client, with the `InputCommand` the tick runs for it and how it arrived, after it was handed to the entities the client owns.

**Description:**

`Host(dedicated)` creates the server on `Port` and registers the networked entities already in its multiplayer branch as placed; with `dedicated` set, the game shows nothing and the presentation passes are skipped. `Join(address)` binds the client's placed networked entities as mirrors, by their place in the scene, and connects; whether the server accepts comes later through the signals. `Leave()` frees what the server spawned on a client, and disconnects; a server disconnects everyone. `RegisterEffectContext<TData>(key, write, read)` says how the custom data of a type that effects are applied with travels, on both ends, before hosting or joining, and `RegisterActivationData<TData>(key, write, read)` does for the data abilities are activated with. `BeginLagCompensation(peer)` and `EndLagCompensation()`, on a server, put the other entities' bodies where a client's player was shown them and back, for a hit that code tests itself ([Hits](networking.md#hits)). `ForgeNetworkSession.Of(node)` finds the session a node plays in, and `LocalPeer` is this machine's peer id. `Mode` says what this machine is, `State` where a client stands, and `RoundTripTime`, `CurrentInterpolationDelayMs`, `ServerTick`, `TicksAhead`, `ServerInputDepth`, `PacketsLost`, `Confirmations`, `Corrections`, `LastCorrectionTicks`, `BytesSentPerSecond` and `BytesReceivedPerSecond` are what the overlay shows.

Every physics step, a server sends each client what changed since the state it last acknowledged, then hands each client's command for the tick to the entities the client owns. A client shows the entities it mirrors each frame, `InterpolationDelayMs` behind the newest state it holds, about half a round trip behind the server: it places their bodies, before any other node's process, and applies what the server sent of them by then.

On a server its physics step runs with the input collectors', before `ForgeBootstrap` begins the entities' ticks, so a command handed to an entity is the one that entity's tick reads. On a client it runs after every tick has begun, a world history's included, and before any entity's, so it sends the input frame its tick reads before simulating the tick. It advances the client's own player, and what the player's graphs spawn, itself, through each tick the steering of its own clock gives the step, and after a correction eases the visuals of the ones a `ForgeCharacterMovement3D` or `2D` moves. See [Its own player](networking.md#its-own-player). `DedicatedRequested` is true when the game was started with the user argument `--dedicated`.

```csharp
// A menu.
if (ForgeNetworkSession.DedicatedRequested)
{
    session.Host(dedicated: true);
}

hostButton.Pressed += () => session.Host();
joinButton.Pressed += () => session.Join(addressField.Text);

// The server: a player for every client that joins, freed when it leaves.
session.PeerJoined += peerId =>
{
    var player = playerScene.Instantiate<Node3D>();
    player.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = (int)peerId;
    level.AddChild(player);
};

// A camera on this machine's player, wherever it's spawned.
session.LocalPlayerChanged += player => cameraRig.Target = player?.GetParent<Node3D>();
```

### ForgeNetworkOverlay

What the session is doing, in a corner. It's a `CanvasLayer`; add it anywhere in a scene that has a [`ForgeNetworkSession`](#forgenetworksession).

**Properties:**

- `Session` ([`ForgeNetworkSession`](#forgenetworksession)): The session to show. Left empty, the first in the tree is shown.
- `ShownAtStart` (bool): Whether the overlay starts shown.
- `KeepInRelease` (bool): Whether the overlay works in a release export too, for a playtest. Off by default: there it shows nothing and takes no key.
- `ToggleKey` (Key): Shows and hides the overlay. The default is F3.
- `ConditionerKey` (Key): Cycles the session's conditioner through a perfect, a good, a far and a poor link. The default is F4.
- `TagReportKey` (Key): Prints the tags this machine sent, most sent first. The default is F5.

**Description:**

Set a key to None to turn it off. The overlay marks the keys it answers to as handled, so pick ones your game doesn't use. In a release export the session has no conditioner, so its key does nothing there.

The overlay shows the tick and tick rate, the mode and state, a client's round trip, estimated server tick, lead, input depth, how far behind it shows the world and why (the mode, and for Adaptive the jitter and loss) with the measured send interval, mirrored entities, newest state and late state packets, with its predicted entities' confirmed and corrected ticks and how far the last correction rolled back, a server's replicated entities and its clients with their input depth and received, lost and late ticks, bytes up and down per second, and the conditioner's settings.

### ForgeAttributeSet

Configuration node for attribute sets used with ForgeEntity.

<img src="images/quick-start/attribute-set-node.png" alt="A ForgeAttributeSet node with per-instance starting values" width="420">

**Properties:**

- `AttributeSetClass` (string): Name of the C# class extending AttributeSet. Hidden once `Definition` is set.
- `Definition` ([`ForgeAttributeSetDefinition`](attribute-set-definitions.md)): A definition to build the set from as the game starts, with no generated class and no build, in place of `AttributeSetClass`.
- `Hooks` (Resource): With a `Definition`, a resource whose script extends `ForgeAttributeSetScript`, which hears the set's attributes change. See [GDScript](gdscript.md#attribute-sets).
- `InitialAttributeValues` (Dictionary): Per-attribute `Default`, `Min` and `Max` overrides for the values the attribute set's constructor declares.

**Description:**

`ForgeAttributeSet` lets you configure attribute sets directly in the Godot editor. It uses reflection to instantiate and apply initial values for any custom AttributeSet.

The class named by `AttributeSetClass` can be one you wrote or one generated from an [attribute set definition](attribute-set-definitions.md) — this node cannot tell the two apart, and neither can anything else that consumes attributes.

> **Attribute values are integers.** `Default`, `Min` and `Max` are all `int`, as are `CurrentValue`, `BaseValue`, `Modifier` and `Overflow` at runtime — a deliberate choice for deterministic simulation. Store fractional stats scaled (a `Speed` of `475` meaning `4.75`) and declare the scale with `InitializeAttribute(..., decimalPlaces: 2)`. See [Attribute Values Are Integers](https://github.com/gamesmiths-guild/forge/blob/main/docs/attributes.md#attribute-values-are-integers) in the core docs.

**Everything in the inspector is authored raw**, including these fields — a `Speed` storing hundredths is typed as `475`, not `4.75`. That is deliberate: a modifier's `ScalableFloat`, an attribute requirement's bounds and a cue's magnitude bounds are all raw too, and several of them (a chance, a period, a coefficient) have no attribute to be scaled by in the first place. One unit everywhere beats a rule that holds in one panel and not the next.

What the inspector does do is **tell you what the raw number reads as**. When the attribute set declares decimal places, the header gains a `— 2 decimals` suffix and each field gains a dimmed reading before it:

```text
Speed — 2 decimals
  Default  (4.74) [  475 ]
  Min      (0.00) [    0 ]
  Max     (10.00) [ 1000 ]
```

**Usage:**

```csharp
// Define your attribute set
public class CharacterAttributes : AttributeSet
{
    public EntityAttribute Health { get; private set; }
    public EntityAttribute Mana { get; private set; }

    public CharacterAttributes()
    {
        Health = InitializeAttribute(nameof(Health), 100, 0, 100);
        Mana = InitializeAttribute(nameof(Mana), 50, 0, 100);
    }
}
// Reference this class in AttributeSetClass property and configure in the Inspector.
```

## Effect Nodes

### ForgeEffect

References a ForgeEffectData resource in the scene.

**Properties:**

- `EffectData` (ForgeEffectData): The effect data resource.

**Description:**

`ForgeEffect` connects an effect definition with node-based effect application in the scene tree. When added as a child of certain nodes, it may be automatically applied to entities or objects.

**Usage:**

```csharp
var effectNode = GetNode<ForgeEffect>("DamageEffect");
var effectData = effectNode.EffectData.GetEffectData();
```

### EffectArea2D / EffectArea3D

Extends Godot's Area2D/Area3D; applies effects to entities that enter, stay in, or exit the area, using child ForgeEffect nodes.

<p>
<img src="images/quick-start/level-scene.png" alt="A campfire EffectArea2D with a collision shape and a ForgeEffect child" width="280">
<img src="images/quick-start/campfire-area.png" alt="EffectArea2D properties" width="420">
</p>

**Properties:**

- `EffectOwner` (Node): Entity ultimately responsible for the effect (e.g., the player who placed the area).
- `EffectSource` (Node): The node causing the effect (e.g., the area itself).
- `EffectLevel` (int): Level of all applied effects.
- `TriggerMode` (EffectTriggerMode): Determines when to apply and remove effects (`OnEnter`, `OnExit`, `OnStay`).

**Description:**

Effect areas are the idiomatic way to implement hazards, traps, fields, and persistent buffs/debuffs.
- **OnEnter:** Applies effects once when an entity enters.
- **OnExit:** Applies effects once when an entity exits.
- **OnStay:** Adds effects on enter, removes on exit.

**Usage:**

1. Add an EffectArea2D/3D node to your scene.
2. Add a CollisionShape as a child.
3. Set EffectOwner and EffectSource in the Inspector or code.
4. Set EffectLevel and TriggerMode as needed.
5. Add ForgeEffect child nodes for each effect.

### EffectRayCast2D / EffectRayCast3D

Extends Godot's RayCast nodes; applies effects to entities hit by the ray, using the same trigger patterns as area nodes.

**Properties:**

- `EffectOwner` (Node): Entity ultimately responsible for the effect (e.g., the player who placed the area).
- `EffectSource` (Node): The node causing the effect (e.g., the area itself).
- `EffectLevel` (int): Level of all applied effects.
- `TriggerMode` (EffectTriggerMode): Determines when to apply and remove effects (`OnEnter`, `OnExit`, `OnStay`).

**Description:**

Ideal for spells, lasers, or line-of-sight triggers. Automatically checks for IForgeEntity on collided objects.

**Usage:**

- Add to scene and set properties.
- Add child ForgeEffect nodes for any effect it should apply on hit.

### EffectShapeCast2D / EffectShapeCast3D

Extends ShapeCast nodes; applies effects to entities detected by a shape cast.

**Properties:**

- `EffectOwner` (Node): Entity ultimately responsible for the effect (e.g., the player who placed the area).
- `EffectSource` (Node): The node causing the effect (e.g., the area itself).
- `EffectLevel` (int): Level of all applied effects.
- `TriggerMode` (EffectTriggerMode): Determines when to apply and remove effects (`OnEnter`, `OnExit`, `OnStay`).

**Description:**

Great for melee sweeps, cone attacks, or custom AoE checks.

**Usage:**

- Add the node, configure shape and properties.
- Add ForgeEffect child nodes as needed.

### ForgeProjectile2D / ForgeProjectile3D

Extends Area2D/Area3D; travels along its own forward each physics step and applies its child ForgeEffect nodes to whatever it hits. The generic projectile, so a fireball, an arrow or a bullet is a scene rather than a C# class.

**Properties:**

- `Speed` (float): Units per second. Defaults to `10` in 3D and `400` in 2D.
- `MaxLifetime` (float): Seconds before it expires. Default `5`.
- `MaxRange` (float): Distance before it expires. Zero means unlimited.
- `Pierce` (int): How many extra targets it hits before `DestroyOnHit` frees it. Zero frees it on the first. With `DestroyOnHit` off it is not a limit at all — the projectile keeps hitting until its lifetime or range ends.
- `DistanceFalloffCurve` (Curve): Sampled at distance travelled over `MaxRange` and passed to the effects as context data.
- `DestroyOnHit` (bool): Default on.
- `IncludeAreas` (bool): Whether areas count as hits, as well as bodies.
- `Swept` (bool): Default on — see below.

**Description:**

Moves −Z in 3D and +X in 2D, so **aim is simply instantiation rotation**: binding [`InstantiateScene3DNode`](statescript/nodes/scene-nodes.md#the-instantiating-pair)'s Rotation to [`Look At`](statescript/resolvers/look-at-resolver.md) — or the 2D node's Rotation to an angle — is the whole launch story, and there is no `Launch` method to call.

It carries `ForgeEffect` children exactly as `EffectArea3D` does, and implements `IInstantiationReceiver`, so owner and source arrive from whatever spawned it. On a hit it resolves the target through [`ForgeEntityBridge`](helper-classes.md#forgeentitybridge) and applies its effects with the falloff sampled from the curve.

**Signals:** `Hit(Node)` and `Expired()`.

**`Swept` closes the tunnelling question, and defaults on.** An area is tested for overlaps once per physics step, so a projectile whose step is longer than a wall is thick was never tested anywhere inside that wall and appeared on the far side of it. Swept, each step is a shape cast along the motion instead, and the projectile is placed *at* the impact rather than past it on the step that ends it.

Two costs come with it. The cast is not free, and **the first enabled `CollisionShape` child becomes the query's shape** — a projectile built from several shapes or from a `CollisionPolygon` has no single shape to sweep and says so with a warning rather than silently sweeping one of them. That is why it is an export and not the only behavior.

Pierce works by **re-sweeping with each collider it met excluded**, so a piercing shot reports everything along the step in the order it met them. The exclusion list is kept for the whole flight rather than per step, so a collider already answered for cannot stop the sweep again. The caster needs no special case: a projectile spawned inside its owner meets the owner on its first cast, skips it as the owner, and the exclusion that follows is exactly what should happen for the rest of the flight.

`Pierce` counts down on every hit, but only `DestroyOnHit` acts on the count reaching zero — so an endlessly piercing beam-like projectile is `DestroyOnHit` off, bounded by `MaxLifetime` or `MaxRange` instead.

While swept, monitoring is switched off — nothing reads the overlap list any more, and an armed area pays for a test per step that decides nothing. The projectile stays *monitorable*, so areas watching for it still see it.

## Cue Nodes

### ForgeCueHandler (Abstract)

Base node for implementing handlers for visual and audio feedback.

**Properties:**

- `CueTag` (string): The gameplay cue tag this handler responds to.

**Description:**

Extend `ForgeCueHandler` to implement custom logic for visual/audio response to gameplay events. Registers and unregisters with the Forge CuesManager automatically. Before writing one, check whether the [cue handler library](#cue-handler-library) below already covers it.

Handlers run at the end of the frame, not the moment a cue fires. The Forge bootstrap autoload turns on the CuesManager's [deferred dispatch](https://github.com/gamesmiths-guild/forge/blob/main/docs/cues.md#deferred-dispatch) and dispatches the frame's cues after every other node has processed, so a cue applied and removed within one frame never reaches a handler.

Each phase has **two overloads**: one taking the target entity, and one taking only the parameters. Override the second when the effect belongs to the screen rather than to whoever was hit — that is what the camera shake and hit stop handlers do.

`WarnOnce(message)` reports a misconfiguration — a path pointing at nothing, a curve on an emitter that cannot scale — exactly once per message rather than once per application. One handler serves every target of its cue, so a bad path is wrong for all of them, and suppressing per *message* rather than per handler stops a handler's first problem hiding its second.

**Usage:**

```csharp
[GlobalClass]
public partial class DamageCueHandler : ForgeCueHandler
{
    [Export]
    public PackedScene? ParticleEffect { get; set; }

    // Called when an effect with this cue is applied
    public override void _CueOnApply(IForgeEntity forgeEntity, CueParameters? parameters)
    {
        // E.g., spawn the initial effect
    }

    // Called when an effect with this cue executes (instant and periodic effects only)
    public override void _CueOnExecute(IForgeEntity forgeEntity, CueParameters? parameters)
    {
        // Spawn particles, play sounds, etc.
        if (parameters == null || ParticleEffect == null) return;
        if (forgeEntity is not Node node) return;

        var effect = ParticleEffect.Instantiate();
        GetTree().Root.AddChild(effect);
        // Custom placement based on parameters...
    }

    // Called when an effect with this cue is updated
    public override void _CueOnUpdate(IForgeEntity forgeEntity, CueParameters? parameters)
    {
        // Update ongoing effects
    }

    // Called when an effect with this cue is removed
    public override void _CueOnRemove(IForgeEntity forgeEntity, bool interrupted)
    {
        // Clean up or spawn removal effects
    }

    // Called on removal instead of _CueOnRemove when the target was freed first, such as an enemy killed by the hit.
    // Release what the handler keeps for it elsewhere, without touching its node.
    public override void _CueOnRemoveFreedTarget(IForgeEntity forgeEntity, bool interrupted)
    {
    }
}
```

### GDScriptCueHandler

A cue handler written in GDScript.

- `Handler` (Resource): An instance of a script that extends `ForgeCueScript`. Each handler node runs its own copy.

Set `CueTag` as on any handler. See [GDScript](gdscript.md#cue-handlers).

## Cue Handler Library

Six concrete handlers ship with the plugin, so the common visual and audio hookups need no C# at all. Add one to the scene, set its `CueTag`, and fill in its exports.

![Particles, animation and audio handlers sharing the cue.burn tag](images/quick-start/burn-cues.png)

All six inherit `CueTag` and `WarnOnce` from [`ForgeCueHandler`](#forgecuehandler-abstract). **(M)** marks an optional `MagnitudeCurve`, sampled at the cue's normalized magnitude.

### ParticlesCueHandler

Drives a particle emitter already in the target's scene, which is what keeps the material, draw pass and local-coords flag where an artist authored them.

- `ParticlesPath` (string): Path to the emitter, from the node the target lives on. Empty means the target's first emitter child.
- `OneShotOnExecute` (bool, default on): Executing restarts the emitter rather than only switching emission on.
- `MagnitudeCurve` (Curve) **(M)**: Written as the emitter's amount ratio.

Applying starts emission, removing stops it, executing bursts. One class covers all four emitter types; they share no base class in Godot, so the operations switch over them. **The magnitude curve reaches only the GPU pair** — `amount_ratio` is the one knob that scales emission without reallocating the particle buffer, and the CPU emitters do not have it, so a curve on one says so rather than silently doing nothing.

### InstantiateSceneCueHandler

The general-purpose visual: a telegraph, an impact burst, a shield bubble, a scorch mark.

- `Scene` (PackedScene)
- `Attach` (CueAttachMode): `TargetEntity` or `World`.
- `Lifetime` (float): Seconds an executed instance lives. Zero or less leaves it to free itself.
- `MagnitudeCurve` (Curve) **(M)**: Multiplied into the scene's authored scale.

Executing spawns and forgets; applying spawns and holds, and removing frees what it spawned — which is what ties a bubble to the effect that put it there. It plays at the cue's `Position` when it has one, else at a well-known `position` custom parameter, else at the target's position. A cue's `Normal` turns the instance so its Y axis points along it, as a spark on the surface a shot hit needs. Custom parameters don't travel to clients, but `Position` and `Normal` do, so a networked cue places by those.

**Placement happens before parenting**, written as a local transform through the parent's, because `AddChild` readies the instance and a scene that measures its own position in `_Ready` would otherwise see the position the scene was authored at.

### AudioCueHandler

- `PlayerPath` (string): An existing audio player. Empty falls back to `Stream`, then to the target's first audio player child.
- `Stream` (AudioStream): Creates a player on the target instead. Ignored when `PlayerPath` resolves.
- `PlayOnApply` (bool, default on): Off leaves a persistent cue's sound to its executions. A one-shot on a periodic effect wants that: the application is when the effect starts, the ticks are when it does something.
- `PlayOnExecute` (bool, default on): Off leaves a persistent cue's sound to its application. A periodic effect executes its cues every tick, and a loop restarted on each tick is a loop played on top of itself.
- `StopOnRemove` (bool, default on): Off lets a tail finish after the effect has gone.
- `MagnitudeCurve` (Curve) **(M)**: Sets the volume as a linear gain where one is full.

Two ways to say what plays: a path, for anything whose bus, attenuation or stream randomization is authored; or a bare stream, for the common case where a cue is one sound and adding a node to every entity that can receive it is the only obstacle. A created player matches the target's dimension, so a sound on a 3D character is positional without the cue saying so.

A sound the cue starts while its player can't process, such as one a rewind brings back while the game is paused, waits for the game to go on, as the sounds playing when it paused do. Godot would otherwise play it straight away.

**One player per target, not one per playback.** A player created per execution and freed on `Finished` never frees for a looping stream, so a hit cue firing ten times a second would stack ten never-freed players a second onto its target. `MaxPolyphony` keeps what made per-playback players attractive — repeated executes still overlap instead of cutting each other off.

**The curve replaces the volume rather than scaling it.** The volume is written *onto* a shared player, so adding to it would compound: each application would read back a level that already included the last one, and the sound would walk up until it clipped. With a curve, the cue decides the level; without one, the player's own mix stands.

### AnimationCueHandler

- `PlayerPath` (string): Empty means the target's first animation player child.
- `ApplyAnimation`, `ExecuteAnimation`, `RemoveAnimation` (string): One clip per phase.
- `Interrupt` (bool, default on): Off yields to a clip already playing unless it is one of the handler's own — a flinch that would cut an attack short is left to the attack, while a removal still ends the loop its application started.

Three names rather than one animation with a mode, because a stun that starts, holds and ends is three different clips and the alternative is three handlers under three cue tags. A phase left empty plays nothing, which makes a one-phase cue a single filled field.

### CameraShakeCueHandler

- `Amplitude` (float, default `0.1`): In the camera's own units — world units in 3D, pixels in 2D.
- `Duration` (float, default `0.25`): For an executed shake. Ignored while a cue is applied, which shakes until removal.
- `MagnitudeCurve` (Curve) **(M)**: Scales the amplitude, so a scratch and a critical do not shake identically.

### HitStopCueHandler

- `TimeScale` (float, default `0.05`)
- `Duration` (float, default `0.08`)
- `MagnitudeCurve` (Curve) **(M)**: Scales the duration, so a heavier hit hangs longer.

Writes `Engine.TimeScale` for a moment and restores whatever was in force before. It is global — that is what a hit stop *is* — which means two of them fighting over the same moment is one handler's stop, so put one in the scene and let cue tags decide when it fires.

### The two screen effects

`CameraShakeCueHandler` and `HitStopCueHandler` are the only handlers that **do not touch their target**: they read the cue's phase and nothing else, which is what "presentation only" turns out to mean in code. They are cue handlers rather than graph nodes for the same reason — nothing about a screen effect belongs to the entity that was hit, and a graph node that could shake the screen would be a node that has to know *which* screen.

Three details they share:

- **The shake writes the camera's offset, never its transform**, because a game's camera is nearly always driven by a rig that would fight a transform write every frame.
- **Both count in wall clock, not frame delta.** A hit stop measured in scaled time at a twentieth speed would last twenty times as long as it says, and a shake driven by scaled time would crawl through exactly the hit stop it exists to punctuate.
- **Both put back what they found** when they end or leave the tree, so a handler freed mid-effect cannot leave the whole game in slow motion with nothing left to undo it.

## Best Practices

- Use **ForgeEntity** for any game object needing Forge's systems.
- Use **EffectArea/RayCast/ShapeCast** for persistent environment effects and hazards, prefer these over custom code for triggers, traps, or fields.
- Use **ForgeProjectile2D/3D** for linear projectiles rather than writing a mover; aim it by spawning it rotated.
- Use **ForgeEffect** as a child to define the effects any effect-applier node will use.
- Reach for the **cue handler library** first, and implement custom **ForgeCueHandler** nodes for presentation it does not cover.
- When in doubt, favor the provided nodes and resources, they handle complex cases (ownership, cleanup, stacking) automatically.
