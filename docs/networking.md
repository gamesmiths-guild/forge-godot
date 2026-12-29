# Networking

Forge for Godot plays a game over the network with one server in charge: the server simulates every entity from the players' input, each client sends only what its player pressed, and the server sends the world back down to every client. This page is the setup. The design, the protocol and what each piece does are in the core's [networking](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/README.md), [replication](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/replication.md) and [effects on the network](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/effects.md) pages. The Networked Statescript sample in `forge_samples/demos/05_networked_statescript/` puts it together, the Networked Arena sample in `forge_samples/demos/06_networked_arena/` does with abilities written in C#, and the Networked GDScript sample in `forge_samples/demos/08_networked_gdscript/` with abilities in GDScript.

## Setup

1. **The session node.** Add a [`ForgeNetworkSession`](nodes.md#forgenetworksession) to the scene that plays online. One session per scene.
2. **Networked entities.** Turn on `Networked` on every [`ForgeEntity`](nodes.md#forgeentity) the server should simulate for everyone: players, enemies, anything whose state matters to more than one machine. See [Networked entities](#networked-entities).
3. **The input actions.** Networked input travels as the project's Forge input actions (`forge/input/actions` and `forge/input/vectors` in Project Settings), so every machine must list the same ones in the same order. A client whose list differs is refused. Input events travel as Forge tags, so the registered tags must match too; a client whose tags differ is refused.
4. **The asset manifest.** Both ends must agree on which effect, ability, graph or networked scene an index means. The editor plugin keeps a [`ForgeNetworkManifest`](resources.md#forgenetworkmanifest) at `res://forge_network_manifest.tres` (the path is `forge/networking/manifest` in Project Settings), regenerated when one of those resources is saved, when the project's files change, and from **Project, Tools, Forge, Regenerate network manifest**. It lists every scene whose own `ForgeEntity` is networked. Commit it; a client whose manifest differs is refused.
5. **The rates.** The session ticks at the project's physics rate. A power of two, such as 64 or 128 (`physics/common/physics_ticks_per_second`), keeps each step exact in floating point, which 60 doesn't. The session's `Send Rate` sends the world every tick, every second tick (the default) or every fourth: at 64 Hz, 64, 32 or 16 times a second. Sending more often lets a client show the world fresher, for more bandwidth.
6. **Host, join, leave.** From a menu or a script:

```csharp
// Host, with a player on this machine.
session.Host();

// Or join.
session.Join("192.168.1.10");

// Later.
session.Leave();
```

`Host` returns an error when the port is taken; `Join` returns one when no client could be made, and reports the connection's fate later through `Connected`, `Refused` (with a `RefusalReason`) or `Disconnected`. The server raises `PeerJoined` and `PeerLeft` with the client's peer id.

## Networked entities

A [`ForgeEntity`](nodes.md#forgeentity) with `Networked` on is simulated by the server and shown on every client. Offline it plays like any other entity.

- **Placed or spawned.** One that is in the scene when the server starts hosting is **placed**: every machine loads the same scene, before hosting or joining, so every client has it too, and each machine numbers its placed entities the same way, by their place in the scene. One that enters the tree on the server later is **spawned**: the server sends it to every client, which makes it from the same scene. A spawned entity's scene must be listed in the manifest, which it is when the scene's own `ForgeEntity` is networked. Host before spawning anything networked.
- **Spawning one.** On the server, instantiate the scene and add it to the tree as usual. Set `NetworkOwner` first when it belongs to a player:

```csharp
var player = playerScene.Instantiate<Node3D>();
player.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = (int)peerId;
level.AddChild(player);
```

  The [Instantiate Scene](statescript/nodes/scene-nodes.md) nodes do the same from a graph, and what an entity spawns belongs to that entity's owner. On a client they instantiate a networked scene only for a graph of the client's [own player](#its-own-player), ahead of the server: every other one the server spawns for everyone.
- **Despawning one.** Free it on the server. Every client frees its copy.
- **One to a scene.** A spawned scene holds one networked entity, and hosting again after leaving needs a fresh level: whatever is in the tree as hosting starts counts as placed.
- **Owners.** `NetworkOwner` is the multiplayer peer id whose player the entity is: 1 for the server's own player, 0 for the world's. A placed entity can only be the server's or the world's, since it's registered before any client has a peer id, and a client's copy of it keeps 0. A [`ForgeInputCollector`](nodes.md#forgeinputcollector) reads the devices only on the machine of the entity's owner, and the server hands each client's input to the entities that client owns.

## What a client sees

A client's copy of a networked entity is a **mirror** (`ForgeEntity.IsMirror`). It simulates nothing: it doesn't advance, starts none of its own effects or abilities, and holds what the server sends. Only its copies of the server's graphs run. `Join` makes mirrors of the level's placed entities at once and for good, even if the connection then fails, so reload the level on `Disconnected` before playing it again.

- **Attributes, tags and cues** are the server's: health bars, tag checks and cue handlers work on a client as they do on the server. Persistent cues start and stop as the server's do, and executed cues, such as a hit flash, play once, unless they're more than 0.2 s old by the time they arrive. On the entity a client owns, an attribute's base value is the server's too; everywhere else a mirror's base value is its current value.
- **Effects** are the server's too, as far as [each one's visibility](#effects-on-a-client) allows: the entity's `EffectsManager` answers queries, a handle tells its stacks and time left, and the `OnActiveEffect` events follow them. They run nothing: no modifiers, periodic executions, components or cues.
- **Graphs** show what the server's show, as far as [clients run them](#graphs-on-a-client): a remote player rolls and its dash whooshes, a brazier's flame lights up.
- **Bodies** are shown between the states the server sent, a delay behind the newest one, which is itself about half a round trip old: `Interpolation Delay Ms` (70 ms) with `Interpolation Mode` Fixed, or worked out from how the packets arrive with Adaptive, one send interval on a steady link and more for jitter and loss, between `Adaptive Delay Min Ms` and `Adaptive Delay Max Ms`, whether a movement component or a graph moves them on the server. Two states further apart than `Interpolation Snap Distance` (2 units), as a respawn makes, aren't eased between: the body shows where it went at once. A body stays exactly where it stands while the server's state, rounded for the wire, can't tell it apart, so a placed body nothing moved keeps the place and turn its scene gives it.
- **Everything shows at the body's moment.** What the server sent of a mirror, its spawn, attributes, tags, cues, effects, graphs and despawn, waits until its body is shown at the tick it's of, so an animation starts as the body moves and a burst plays where it fell. The moment shown runs with the client's own time, a little faster or slower as the estimates of the link move, so bodies don't hitch when they do.
- **Its own player** isn't a mirror: the client [predicts](#its-own-player) it. The session sets `Local Player` to the networked entity with an input that this machine's peer owns as it appears, and raises `LocalPlayerChanged`, so a camera can follow it.
- **Late joiners** get the world as it is, and **relevancy** is everything by default; set `Relevancy Radius` for a client to hear only about entities within that distance of one it owns.
- **Where spawns go.** A client adds what the server spawns under `Spawn Parent`, or the current scene.

## Its own player

The networked entity the server spawns for this machine's peer is predicted (`ForgeEntity.IsPredicted`) rather than mirrored. It's made as its scene makes it, where the server's body was as the server registered it, and its setup runs once the session predicts it, so an ability the setup activates that the client can't predict is refused there as later. It runs live: the session advances it through each tick its clock simulates, ahead of the server, from this machine's input, so it answers at once. Each state packet checks a tick of it against the server's, and where they differ the session rolls it back, takes the server's word and runs the ticks since again. Until the clock knows the round trip, a moment after joining, the player follows the server instead.

- **What stays the server's.** Effects from elsewhere, an area's or another entity's, arrive from the server and go in at the tick they landed after: their duration, modifiers, tags and cues run here, their periodic executions don't, and damage arrives as health. Effects the player applies to other entities are refused, though what they show plays at once (see [Hits](#hits)). A run of an ability started from elsewhere, by another entity's event or an effect from elsewhere, goes in at the tick it started after and runs here from there.
- **Activation data.** Such a run starts here with the data the server's started with when both ends say how its type travels, with `RegisterActivationData<TData>` on the session, before hosting or joining. It works as `RegisterEffectContext` does for [an effect's custom data](#effects-on-a-client): a client that registers other keys is refused, and data of a type neither end says anything about stays on the server. The built-in aim data travels without it, and what GDScript passes once both ends turn on **Replicate Script Context Data** (see [GDScript](gdscript.md#networking)). Every run of a type that travels takes its data along, so keep it small.
- **Server Only abilities.** An ability with `Server Only` on runs on the server alone, and the player's client shows its graph as everyone else does. Use it for an ability whose graph reads other entities, such as an overlap that spreads fire to whoever is near: this client shows them where they were a moment ago, so it would find something else, and correct the player at every packet while the ability runs.
- **GDScript abilities.** A [GDScript ability](gdscript.md#prediction-and-rewind) is predicted only when its script's `_is_predicted` returns `true`. Any other runs on the server alone, as a Server Only one does, and isn't shown on clients the way a graph is: what it did arrives as the entity's state.
- **What only the server sets off.** A one-shot presentation node a predicted graph runs from something only the server has, such as an Event Listener hearing the damage an enemy dealt, shows once on this client too: the server sends it, since this client's own run never gets there. What that branch changes, such as a cost paid per hit, arrives as the player's state.
- **Authority nodes** don't run on a client, in a predicted graph either, and the graph goes on as if they had.
- **Shown once.** A correction runs ticks again without showing them again: executed cues and the one-shot presentation nodes, such as Play Audio One Shot, don't repeat, and what the graphs and persistent cues show changes only by the net change.
- **Smoothing.** A correction can move the body. Give the [movement component](nodes.md#forgecharactermovement2d--forgecharactermovement3d) a `Visual`, the child that shows the body, and the visual eases from where it was shown over `Correction Easing`, unless the body moved further than `Correction Snap Distance`. A custom mover eases its own by implementing `ICorrectionReceiver`; without it, a correction shows at once.
- **Contacts.** The predicted body moves against the other entities where this client shows them, behind the server, so pushing into another player or an enemy is put right a little at a time, eased by the visual.
- **From the same tick.** The player starts here at the tick the server's began from, so what its setup starts, such as a regeneration that ticks every second, ticks on the server's ticks.
- **Rolls.** A networked entity's random rolls from the session's seed and its id, so the player rolls here what it rolls on the server.
- **What it spawns.** A networked scene the player's graphs instantiate is predicted with it: the client makes it as the graph runs, ahead of the server, so a shot leaves the moment it's fired, and the server's spawn of it, arriving later, binds that one instead of making another. It rolls from its spawn's key, the same on both machines, and runs with the player from then on, put right with it. One the client frees, as its graph's Queue Free does, waits hidden and out of the physics until the server's despawn of it, and comes back if a correction goes back to while it was there. One the client made where the server's tick didn't, as when a press arrived too late, waits the same way and goes once nothing can bring it back. See [Spawning](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/spawning.md).
- **What only this machine shows.** A cosmetic scene the player's graphs instantiate stays across a correction: running its tick again finds the instance it made instead of making another, and a Scene node holds it again. So does a node that executes in another tick than it first did. One that the client hears of late, in a run the server started, is made by the correction, and one no tick that runs again makes is freed.
- **A listen host's own player** runs on the server, and isn't predicted.

## Effects on a client

A mirror holds the effects active on the server's entity, so a client can show what's on anyone: read them from `EffectsManager` as you would offline.

```csharp
foreach (ActiveEffectHandle effect in entity.EffectsManager.GetActiveEffects())
{
    label.Text += $"{effect.Effect!.EffectData.Name} x{effect.StackCount}, {effect.RemainingDuration:0.0}s\n";
}
```

A [`ForgeEffectData`](resources.md#forgeeffectdata)'s `Visibility` says who hears about it while it's active:

- **Public**: every client that has the entity.
- **Owner Only**: only the client that owns the entity, which suits a cooldown only its player reads.
- **Server Only**: no client, which suits an effect that only grants abilities.
- **Default**, for a new effect: what `forge/networking/default_effect_visibility` says in Project Settings, which is Public.

This decides who gets the effect. What it did is the entity's state, and reaches every client that has the entity whatever this says: attribute values, tags and cues.

- **Listing them.** An effect travels as its index in the manifest, which lists every effect saved as a resource of its own. One saved inside a scene or another resource can't be listed, so it stays on the server, and the session warns once unless it's Server Only. An instant effect never travels: what it did arrives as attribute values and cues.
- **Custom data.** An effect applied with custom data, through `ApplyEffect<TData>`, takes it along when both ends say how the type travels, before hosting or joining. A client that registers other keys is refused; only the keys are compared, so keep what's behind each key the same on both ends. Data of a type neither says anything about stays on the server. Data applied from GDScript, and C# data of the same types, travels once both ends turn on **Replicate Script Context Data** (see [GDScript](gdscript.md#networking)).

```csharp
session.RegisterEffectContext<HitData>(
    "hit",
    static (writer, hit) => writer.WriteVarInt(hit.Damage),
    static reader => new HitData((int)reader.ReadVarInt()));

// Later, on a client too.
if (handle.TryGetContextData(out HitData? hit))
{
    ShowDamage(hit.Damage);
}
```

## Graphs on a client

A mirror runs a copy of every graph its server entity's abilities run, as far as clients run it, with nothing to set up: presentation nodes show what the server's show, and no link is followed. Presentation state nodes, such as Play Animation, Play Audio and Node Property Override, start and end as the server's do, and presentation actions, such as Play Audio One Shot and Instantiate Scene, run when the server's ran. Simulation and authority nodes don't run: what they did arrives as the entity's state.

- **Scene nodes** are presentation, so a cosmetic scene shows on every client, made by each machine itself. A networked scene is the server's alone to make: a client's graph makes none, and gets the server's entity instead.
- **Nodes acting on what presentation made** are presentation in their graph, such as a Move To flying the ember a Scene node spawned. The node's badge in the editor shows its kind in the graph, and says so.
- **Variables** a graph keeps as values travel as they change, before the states that read them. Object variables stay on each machine, and so do shared variables, and no mirror has the activation data: copy what clients need into a graph variable.
- **Joining late**, a client sees what runs as it is: a lit brazier is lit, and an animation already playing starts part way through.
- **A death burst** a graph makes as its entity dies still shows: the entity's last events go with its despawn.
- **Listing them.** An ability's graph travels as the ability's index in the manifest. An ability saved inside another resource can't be listed, and the session warns once when its graph has something clients would show.
- **The client's own player** runs its graphs whole, following links, as the server does: see [Its own player](#its-own-player).

### Regions

In the Statescript editor, select nodes and pick **Region, Client Only** or **Region, Server Only** to frame them in a region, blue or purple. Drop a node on a frame to add it, pick **Region, Leave Region** to take selected nodes out, and delete a frame to delete its region. The regions are saved in the graph.

- **Client only**: never sent. Every machine runs the region by itself, the server as part of the graph, and a client from the presentation state, or the entry, that leads into it, for as long as that state runs. For presentation with logic of its own, such as a flame's flicker.
- **Server only**: never runs on a client, and nothing of it is sent. For work that's the server's alone, such as spawning a networked enemy.

## Bandwidth

Two settings trade bytes for precision or cost nothing at all:

- **Body precision.** The session node's `Body Position Steps`, `Body Velocity Steps` and `Body Rotation Bits` say how finely bodies are rounded as they travel: 1000 steps is a thousandth of a unit. A 2D game whose unit is a pixel can do with far fewer. Both ends must use the same values, or the client is refused.
- **Commonly replicated tags.** A tag travels in one byte while its index is under 128, and two from there. A project with more tags than that lists the ones it sends most in `forge/networking/commonly_replicated_tags` in Project Settings, most common first, and they keep the lowest indices. Every machine must list the same ones. The overlay's **F5** prints the tags a machine sent, most sent first, to copy from.

The Networked Statescript sample, with four players and six enemies fighting, sends each client about 6 KB a second and takes about as much input from each, not counting packet headers.

## Dedicated servers

A dedicated server simulates the game with nothing to show. Host with `dedicated` set and the presentation passes are skipped: cues, ability presentation and everything else that only shows the game. Cues still reach every client.

```csharp
if (ForgeNetworkSession.DedicatedRequested)
{
    session.Host(dedicated: true);
}
```

`DedicatedRequested` is true when the game was started with the user argument `--dedicated`, after Godot's own `--`:

```bash
godot --headless --path . -- --dedicated
```

That opens the project's main scene. Godot's editor binary also takes a scene's path before the `--`, but an exported game refuses one: Godot's export templates are built without path overrides. A game with more than one scene a server could run reads an argument of its own for it, and changes to that scene. The samples' `Main.tscn` reads `--demo=` and a demo's number:

```powershell
& ".\Forge Godot Plugin.exe" --headless -- --demo=6 --dedicated
```

To run two servers on one machine, give each its own `Port`. The networked samples listen on 7777, 7778 and 7779, and read `--port=` to change it.

## Trying it on one machine

Godot's **Debug, Customize Run Instances** runs the project several times at once. Enable multiple instances, give one instance an argument your menu reads to host, and have the others join `127.0.0.1`. The Networked Statescript sample reads `--host`, `--join` and `--dedicated`, and `--port=` and `--max-players=` for the menu's fields.

Localhost has no latency, so the game feels nothing like a real connection. The session node's **Network Conditioner** group adds one: `Latency Ms`, `Jitter Ms` and `Loss Percent` are applied to this machine's outgoing packets, and can be changed while playing. Set them on the client instance, or on both, to try the game at 100 or 200 ms with some loss. `NetworkConditions.Poor` in the core is 200 ms with 50 ms of jitter and 5% loss. A release export ignores all three, so what you set for a test never reaches your players.

## The overlay

Add a [`ForgeNetworkOverlay`](nodes.md#forgenetworkoverlay) anywhere in the scene. **F3** shows and hides it, **F4** cycles the conditioner through a perfect, a good, a far and a poor link, and **F5** prints the tags this machine sent, most sent first. If your game uses one of these keys, pick another one on the node.

The overlay is for development. In a release export, one made with **Export With Debug** off, it shows nothing and takes no key, unless you turn on `Keep In Release` for a playtest.

It shows the tick and tick rate, the mode and state, and:

- On a client: the round trip, the server's estimated tick, how many ticks ahead this client runs, how many of its input ticks the server holds in hand, how many entities it mirrors, the tick of the newest state it has, and how many state packets came late; and for the entities it predicts, how many checked ticks agreed with the server, how many were corrected, and how many ticks the last correction ran again.
- On a server: how many entities it replicates, and each client's input depth and how many of its ticks were received, lost or late.
- On both: bytes up and down per second, and the conditioner's settings.

<img src="images/networking/overlay.png" alt="The overlay on a client over a far link: a 165 ms round trip, one entity predicted, 509 ticks confirmed and 8 corrected" width="640">

## Hits

A client shows the entities it mirrors behind the server, so what its player does, a shot, a swing or a blast, meets them where they were a moment ago. Two things make the hit feel right anyway. See [Hits on the network](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/lag-compensation.md) for how they work.

- **The server tests the action as its instigator saw it.** Set `Compensate Queries` on the [`ForgeEntity`](nodes.md#forgeentity) that tests the world, as a shot, a blast or a hitbox does. On the server, every tick of a networked entity of a client's player runs against the other entities' bodies where that client was shown them, its Move Body included. Each body is stood in for by a copy in the physics server, of its shapes and scale as they are, and a hit on one reports the entity's own body. Queries see the copies: rays, shape casts and shape overlaps, and a query that leaves an entity out leaves its copy out too. A layer set on a body meanwhile, as by what a hit set off, reaches its copy before the next of Forge's queries; a query made straight on the physics server in between finds the live body on it. An Area's overlap lists, and a body's collision exceptions, are kept by the physics step and don't, so an overlap node that reads an Area isn't compensated. A [`ForgeProjectile3D` or 2D](nodes.md#forgeprojectile2d--forgeprojectile3d) the entity lives on sweeps there too. The compensation fades out from the entity's first tick, over `Compensation Fade Ms` (250 by default; 0 compensates its first tick alone, a negative value as long as it runs, as an entity that lives on needs), so a target that dodged a slow projectile on its own screen isn't hit where it was. It's capped by the session's `Max Rewind Ms` (500 by default, which covers a round trip of about 250 ms): a client shown the world further behind leads the rest. An entity whose `Lag Compensation` is Never is met where it is. Tags, attributes and effects are read as they are, unless a [`ForgeEffectData`](resources.md#forgeeffectdata)'s `Lag Compensation` is Rewound: its tags and immunity then count as they were, for whether the hit lands.
- **The instigator sees the hit at once.** The graph that applies the effect, a shot's or an ability's, runs on the instigator's client too and applies it there, which the target's mirror refuses, and the effect's executed cues play there at once: the flash, the sound, the hit animation. The server's cue for the same hit doesn't play again. A [`ForgeCue`](resources.md#forgecue)'s `Predict On Others` decides it per cue: Default shows an executed cue early, Always a persistent one too, and Never waits for the server, as a damage number should. The project setting `forge/networking/predict_cues_on_others` turns Default off for every cue. Keep the graph's Apply Effect out of a Server Only region for this, and keep in one what only the server should work out.

[Shots](shots.md) do both for hitscans, lightweight projectiles and blasts, and rewind an entity's [hitboxes](shots.md#hitboxes) with its body.

Code that tests a hit itself, such as a ray, opens the same compensation on the server. It opens nothing for the server's own player or on a client, where the query runs against the world as it is:

```csharp
bool compensated = session.BeginLagCompensation(instigatorPeer);

try
{
    // Query here: the other entities stand where the instigator saw them.
}
finally
{
    if (compensated)
    {
        session.EndLagCompensation();
    }
}
```

## What a client sends

Each physics step, a client sends the server the input frame its tick reads: the held, pressed and released actions, the analog vectors, the aim, and any discrete input events, for the tick its clock named, and how far behind that tick it was showing the entities it mirrors, which the server [tests what its actions hit against](#hits). It sends the last eight ticks every time, so a lost packet costs nothing. The server keeps each client's commands by tick and, as it simulates a tick, hands that tick's command to every entity the client owns that has an input. The session node then raises `InputTaken` with it.

An input event is a discrete choice that isn't an input action, such as a menu pick, raised as a Forge event with the player as source and target, so abilities triggered by its tag activate. Like the rest of the input, it reaches everything the player owns that has an input, such as a pet, each as its own source and target. List the tags players may raise under **Input Event Tags** on the session, on both ends, and raise one with `RaiseInputEvent`:

```csharp
session.RaiseInputEvent("input.emote.wave");
```

A client sends it with its next tick's input, and its player raises it in that tick's input stage, as the server's copy does, so the predicted ability starts on the same tick on both. A correction that runs the tick again raises it again. The server raises only tags under Input Event Tags, so a client can't trigger an ability meant for a server event. The server, and a game offline, raise one in `LocalPlayer`'s next tick.

A game that decides for itself which events to raise leaves Input Event Tags empty on the server, keeping it on the client for `RaiseInputEvent` to send them, and submits the ones it allows in `InputTaken`, for the next tick to raise. Submit them to everything the player owns, as the client raises them on all of it:

```csharp
// The tags a client may raise as input events, children included.
var inputEvents = new TagContainer(
    ForgeManagers.Instance.TagsManager,
    [Tag.RequestTag(ForgeManagers.Instance.TagsManager, "input")]);

session.InputTaken += (peer, command, delivery) =>
{
    foreach (ReplicatedEntity owned in session.Session!.Replication!.Entities)
    {
        if (owned.Owner == peer.Id && owned.DespawnedAtTick is null)
        {
            command.SubmitEvents(owned.Entity, inputEvents);
        }
    }
};
```

## Packets of your own

Forge leaves one channel to the game, `Protocol.FirstGameChannel`, for traffic it doesn't carry, such as a swarm of simple enemies the game replicates itself. C# sends and receives on it through the core session, `ForgeNetworkSession.Session`, which exists once `Host` or `Join` returns `Ok`. A client waits for `Connected` before it sends, since a packet sent before there's a connection is dropped:

```csharp
session.Session.GamePacketReceived += (peer, channel, payload) => swarm.Read(peer, payload.Span);

session.Session.Transport.Send(PeerId.Server, Protocol.FirstGameChannel, reliable: true, bytes);
```

See the core's [Transport](https://github.com/gamesmiths-guild/forge/blob/main/docs/networking/README.md#transport) for when a packet arrives and how to refuse one that makes no sense.

## The clock

Every entity simulates the tick `ForgeManagers.Instance.Clock` names, counted at the physics tick rate. On a server it's the session's time. A client keeps a clock of its own for the session (`ForgeNetworkSession.Clock`), which the entities it predicts run on: it's set to the server's tick when the client is welcomed and kept about a round trip plus `Lead Margin Ticks` ahead of it, so its input arrives before the server needs it. Once it drifts more than `Lead Tolerance Ticks` from its target, a physics step simulates two ticks to catch up or none to wait, so the client runs a little faster or slower. The clock jumps to its target as it first learns the round trip, and when it's far behind, as after a stall; far ahead, it waits until the server catches up. The client's other entities, its own local ones, run on `ForgeManagers.Instance.Clock` meanwhile, a tick to each physics step. Offline, the clock simply counts from zero when the game starts, and a [`ForgeWorldHistory`](nodes.md#forgeworldhistory) that rolls back takes the clock back with it.
