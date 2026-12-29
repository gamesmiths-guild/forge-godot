# Designing Graphs

How to think in Statescript: what belongs in a graph, how to shape one, and which habits make it hard to change later. For the parts a graph is made of, see the [Statescript overview](README.md) and [Subgraphs](subgraphs.md).

The graphs in the pictures come from the [Statescript sample](../../forge_samples/demos/03_statescript/README.md), so you can open and play them.

## Say What Should Be True

Most scripting lists steps: do this, check that, then do this. A graph can do that too, but it's at its best describing **state**: while this is the case, that should be the case. It doesn't only react to what happens in the game: it defines what is true in it.

So start with words instead of nodes. Write the feature down in sentences that begin with "while":

> While the brazier is lit, its flame shows, its lamp shines and enemies keep coming.
>
> While the player stands next to it, pressing **E** lights it or puts it out.

Each "while" becomes a state node, and what follows it goes into that node's subgraph. When the "while" ends, everything in the subgraph ends with it, so you never have to draw the part that switches things off.

Most graphs use both styles, each in its own place:

| Style | Reads as | Use it for |
|-------|----------|------------|
| **Declarative** | While this, that. | The structure of a feature: what holds, and for how long. |
| **Imperative** | Do this, then this. | The leaves: what happens the moment something starts, ends or hits. |

The larger the feature, the more of it should be declarative.

## Start With Data

Data alone already covers much of what a graph could do. Look here before adding a node:

| You want | Use |
|----------|-----|
| Damage or healing over time | An [effect](../resources.md#forgeeffectdata) with a `Period` |
| A buff, a slow or a stun that runs out | An effect with a `Duration` |
| A cost or a cooldown | The [ability](../resources.md#forgeabilitydata)'s `CostEffect` and `CooldownEffects`, which a `Try Commit Ability` node applies |
| A sound or a visual that goes with an effect | A [cue](../resources.md#forgecue) on the effect |
| A state that others can check, such as "stunned" | A [tag](../gameplay-tags.md), from an effect or from the ability's `ActivationOwnedTags` |
| An ability that can't be used while stunned | The ability's `ActivationBlockedTags` |
| An ability that starts on its own | The ability's `TriggerSource`: an event or a tag |

The graph is for what's left, the part that is special to this ability.

## Give Every State an Owner

Every state node has a `Subgraph` port that lasts as long as the node does. Some also have a port for each situation they watch, so pick the one that finishes your sentence:

| While... | Node | Port |
|----------|------|------|
| a condition holds, or doesn't | `Condition Monitor` | `TrueSubgraph`, `FalseSubgraph` |
| something is in an area, or nothing is | `Overlap 3D` | `WhileOverlapping`, `WhileEmpty` |
| the view is clear, or blocked | `Line Of Sight 3D` | `WhileClear`, `WhileBlocked` |
| a ray or a shape hits something, or doesn't | `Ray 3D`, `Sweep 3D` | `WhileHit`, `WhileClear` |
| a button is held | `Input Action` | `WhilePressed` |
| one of several modes is on | `State Machine` | One per state |
| some time, an effect or an animation lasts | `Timer`, `Effect`, `Play Animation` | `Subgraph` |

The `3D` nodes have `2D` versions with the same ports.

Then fill the subgraph with nodes that **hold** something. Many actions have a state node that does the same thing and undoes it at the end:

| Does it once | Holds it, then undoes it |
|--------------|--------------------------|
| `Apply Effect` | `Effect` |
| `Execute Cue` | `Cue` |
| `Grant Ability Permanently` | `Grant Ability` |
| `Instantiate Scene 3D` | `Scene 3D` |
| `Set Collision Bits 3D` | `Collision Override 3D` |
| `Set Node Property` | `Node Property Override` |
| `Set Node Enabled` | `Node Enabled Override` |

## Example: An Enemy's Brain

One graph runs the sample's enemy from the moment it's ready. In words:

> While the player is out of reach, and nothing blocks its movement, the enemy walks to the player.
>
> While the player is in reach, it keeps trying to attack.
>
> When its health reaches zero, or it falls off the level, it bursts and is gone.

![The enemy brain graph: an Overlap 3D owns the walk and the attack, and two listeners lead to the death burst](../images/statescript/enemy-brain-graph.png)

Read from the left, the graph says the same:

- **`Overlap 3D` watches the attack range and owns both halves.** `WhileEmpty` and `WhileOverlapping` are never active together, so the enemy can't chase and attack at once.
- **A `Condition Monitor` owns the walk** while the enemy has no `movement.block` tag. The attack's cooldown grants that tag, so the enemy stands still after a swing, then walks again. A stun would only need to grant the same tag. A walk also ends by itself, when it arrives or finds no path, so the `Loop Timer` beside it starts it again every half second.
- **Nothing says "stop walking".** The walk ends when what it depends on ends.
- **Dying is a row of steps**, because it happens once: spawn the burst, then free the enemy.

## Keep Steps at the Leaves

Steps are the right style for something that happens in one go. The attack the brain asks for is nothing else: start the cooldown, turn to the target, swing, apply the damage.

The dash uses both styles. It commits and plays its sound as steps, and from there the roll animation [owns everything else](subgraphs.md#what-is-a-subgraph).

## One Graph, One Job

An entity can run many abilities at once, so a feature can be several small graphs. The brain decides *when* to attack and the attack decides *how*. That's why the [networked sample](../../forge_samples/demos/05_networked_statescript/README.md) can give its enemy another brain and reuse the attack as it is.

Graphs don't need to know each other. They meet on the entity:

- A **tag** is a state others can check, like `movement.block`.
- An **event** is a moment, like `event.hit.melee`, which activates Thorns.
- An **attribute** is a number, like health.
- A [shared variable](variables.md#shared-variables) is for anything else.

## Example: One Variable, and the Graph Follows

The brazier's graph has two rows that share one variable, `lit`. The bottom row is steps: while the player is close, pressing **E** flips it. The top row is everything that is true while it's on.

![The brazier graph: a Condition Monitor on lit owns the flame, the lamp and the enemies, and a button press flips the variable](../images/statescript/brazier-graph.png)

The bottom row doesn't know what a lit brazier does, so giving it smoke only touches the top row. Putting it out takes no nodes at all: the flame and the lamp go back to how they were, no more enemies come, and an ember in flight is gone too.

## Variables Last One Run

Graph variables start over with every run: each time the ability is activated, they're back at their initial values. The brazier can keep `lit` in its graph only because that graph never stops running.

What has to outlast a run, such as a combo counter that goes up with each attack, belongs to the entity: in an attribute, a tag, or a [shared variable](variables.md#shared-variables) for anything else. See [Shared vs. Graph Variables](variables.md#shared-vs-graph-variables) for how the two kinds differ.

## When Everything Ends Together

Not every graph needs nesting. The shield, [pictured in the overview](README.md), starts its effect, its cue and its listeners one after another, because they all last exactly as long as the ability. It drops when a hit costs more mana than the player has, when mana runs low, or when the key is pressed again. All three lead to one `Exit`, which ends everything at once.

## Decide How It Ends

An ability [ends](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/README.md#graph-completion) when none of its state nodes is active. Some finish by themselves, like `Timer` and `Play Animation`. Others keep going until something ends them: an `Input Action` watches its button, a listener listens, a `Cue` stays on. They stop when the subgraph they're in ends, when the graph reaches an [`Exit`](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/nodes/README.md#exit-node), or when the ability is canceled.

So decide which of these your ability is:

- **It ends by itself.** Everything in it finishes, or is in the subgraph of something that does. The dash is over when its roll is.
- **An `Exit` ends it.** A press, an event or a condition decides when it's over, as in the shield.
- **It never ends.** The brain and the brazier run for as long as their entity is in the level.

All three are fine. The common mistake is an ability that keeps running [when it wasn't meant to](#an-ability-that-never-ends).

## Common Mistakes

In the diagrams, **thick arrows** leave a subgraph port and own what they reach.

### A timer that keeps checking

Instead of this:

```mermaid
flowchart LR
    Timer["Loop Timer<br/>every 0.1s"] --> Blocked{"movement.block?"}
    Blocked -->|True| Stop["Stop walking"]
    Blocked -->|False| Walk["Walk again"]
```

Do this:

```mermaid
flowchart LR
    Monitor["Condition Monitor<br/>no movement.block"] ==>|TrueSubgraph| Walk["Nav Move To 3D"]
```

The timer asks the same question again and again, and each answer needs steps of its own. A `Condition Monitor` looks every physics step and owns the result, so the walk starts and stops with it. When only the moment of the change matters, `Tag Listener`, `Attribute Listener` and `Event Listener` report it as it happens.

### Undoing by hand

Instead of this:

```mermaid
flowchart LR
    Input["Input Action"] -->|OnPressed| Apply["Apply Effect<br/>slow"]
    Input -->|OnReleased| Remove["Remove Effect<br/>slow"]
```

Do this:

```mermaid
flowchart LR
    Input["Input Action"] ==>|WhilePressed| Slow["Effect<br/>slow"]
```

Holding the button to charge a shot slows the character. Undone by hand, it works until something cancels the ability with the button still down: `OnReleased` never comes, and the character stays slow. An `Effect` in `WhilePressed` is removed however the ability ends, and needs no variable to remember what to remove.

### An ability that never ends

Instead of this:

```mermaid
flowchart LR
    Marker["Cue<br/>aim marker"] --> Input["Input Action"]
    Input -->|OnPressed| Range{"In range?"}
    Range -->|True| Throw["Instantiate Scene 3D<br/>grenade"]
```

Do this:

```mermaid
flowchart LR
    Marker["Cue<br/>aim marker"] --> Input["Input Action"]
    Input -->|OnPressed| Range{"In range?"}
    Range -->|True| Throw["Instantiate Scene 3D<br/>grenade"]
    Throw --> Exit["Exit"]
```

The ability shows a marker, and a press throws the grenade if the spot is in range. Nothing ends the `Input Action`, so without the `Exit` the ability is still running after the throw: the marker stays, every press throws another grenade, and by default the ability can't be activated again.

### A For Each that applies something to everyone

`Apply Effect`, `Effect`, `Execute Cue`, `Cue` and `Raise Event` take a list of targets. Thorns hurts everyone around the player with one `Apply Effect`, and the damage still falls off with distance, because `Context Data` is worked out [for each target](https://github.com/gamesmiths-guild/forge/blob/main/docs/statescript/resolvers/effect-context-data-resolver.md#reading-the-target):

![The Thorns graph: one Apply Effect hits every entity in the area](../images/statescript/thorns-graph.png)

### A variable that repeats the graph

A bool like `is_charging`, set when charging starts and cleared when it ends, says what the graph already knows. Put what depends on charging into its subgraph instead. For several modes, use a `State Machine` with a [name for each state](enums.md).

## When Timers and Loops Are Right

They're right when time or repetition is what you mean:

- **Something lasts for a while.** A `Timer` owns it.
- **Something repeats at a pace.** The brazier sends an enemy every five seconds, and a burst of three shots is a `Repeat`.
- **Something is worth trying again.** The brain asks for its attack every 0.1 seconds, and the attack's cooldown decides when it works.
- **Each element needs its own steps or its own moment.** Lightning that jumps from target to target is a `For Each` with an interval.

## Before You Call It Done

- Can you read the graph aloud in "while" sentences?
- Is something started in one place and stopped in another?
- Could an effect, a tag or a trigger do a part of it?
- Does every timer stand for time, rather than for "check again"?
- Does it end when it should, or run forever on purpose?
- Would a part of it make sense as an ability of its own?

## Related Docs

- [Statescript overview](README.md)
- [Subgraphs](subgraphs.md)
- [Nodes](nodes/README.md)
- [Variables and Data](variables.md)
