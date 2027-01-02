// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Effects.Duration;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Core.Shots;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes.Action;
using Gamesmiths.Forge.Godot.Core.Statescript.Nodes.State;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Networking;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Resources.Abilities;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Godot.Tests.Helpers;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Networking.Messages;
using Gamesmiths.Forge.Networking.Replication;
using Gamesmiths.Forge.Shots;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Statescript.Nodes;
using Gamesmiths.Forge.Statescript.Nodes.State;
using Gamesmiths.Forge.Statescript.Ports;
using Gamesmiths.Forge.Statescript.Properties;
using Gamesmiths.Forge.Tags;
using GdUnit4;
using Godot;
using ForgeGraph = Gamesmiths.Forge.Statescript.Graph;
using ForgeNode = Gamesmiths.Forge.Statescript.Node;
using Node = Godot.Node;

namespace Gamesmiths.Forge.Godot.Tests.Nodes;

/// <summary>
/// A <see cref="ForgeNetworkSession"/> hosting and another joining it over ENet on this machine, in one process through
/// two multiplayer branches: the handshake accepts a matching client and refuses a mismatched one, the client's input
/// reaches the server's playout buffer, networked entities reach the client and follow the server, and leaving is seen
/// on both ends.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class ForgeNetworkSessionTests
{
	private const string Burning = "res://forge_samples/demos/04_rewind/effects/burning.tres";

	private const string Fallen = "res://forge_samples/demos/03_statescript/effects/fallen.tres";

	private const string OwnerOnlyCooldown =
		"res://forge_samples/demos/05_networked_statescript/abilities/dash_cooldown.tres";

	private const string ServerOnlyGrants = "res://tests/Nodes/server_only_effect.tres";

	private const string Body = "res://tests/Nodes/networked_body.tscn";

	private const string Ball = "res://tests/Nodes/test_ball.tres";

	private const string HideAbility = "res://tests/Nodes/hide_ability.tres";

	private const string PredictedScript = "res://tests/Scripting/predicted_ability.gd";

	// How many ticks the test's client runs ahead of the test's server: enough to cover the bursts of physics steps a
	// process frame can hold, since ENet only moves packets between process frames.
	private const long Lead = 12;

	// Godot aborts when its cache hands out a resource whose C# wrapper was collected but not yet finalized
	// (godotengine/godot#83762). These tests load the same few files over and over, so they stay alive for the run.
	private static readonly List<Resource> _held = [];

	private static Window Root => ((SceneTree)Engine.GetMainLoop()).Root;

	private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

	[Before]
	public void Detach_this_machine_s_devices_and_hold_what_the_tests_load()
	{
		TestInput.DetachDevices();

		string[] paths = [Burning, Fallen, OwnerOnlyCooldown, ServerOnlyGrants, Body, Ball, HideAbility];
		_held.AddRange(paths.Select(path => ResourceLoader.Load(path)));
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_joins_a_host_and_its_input_reaches_the_server()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));
		var deliveries = new List<(InputDelivery Delivery, ulong Held)>();
		var joined = new List<long>();
		bool connected = false;
		pair.Server.PeerJoined += joined.Add;
		pair.Client.Connected += () => connected = true;
		pair.Server.InputTaken += (_, command, delivery) => deliveries.Add((delivery, command.Frame.Held));

		pair.Server.Host().Should().Be(Error.Ok);
		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);
		pair.Server.Mode.Should().Be(NetworkMode.ListenServer);
		pair.Client.Mode.Should().Be(NetworkMode.Client);
		pair.Server.ProcessPhysicsPriority.Should().BeLessThan(
			int.MinValue + 1,
			"the server hands commands over before the bootstrap begins the ticks that read them");
		pair.Client.ProcessPhysicsPriority.Should().BeGreaterThan(
			int.MinValue + 2,
			"a client sends the frame its tick read, after every tick, a world history's included, has begun");

		await Pair.RunUntil(() => connected, frames: 600);

		connected.Should().BeTrue("the handshake should complete over the local link");
		joined.Should().ContainSingle();
		pair.Server.Session!.Peers.Should().ContainSingle();
		pair.Client.Session!.SessionSeed.Should().Be(pair.Server.Session.SessionSeed);

		// A second of play: the client sends a held action every tick, and the server takes it tick by tick.
		int before = deliveries.Count;
		await Pair.RunUntil(
			() => deliveries.Count >= before + 60,
			frames: 1200,
			eachFrame: () => pair.Player.Input!.Submit(new InputFrame { Held = 1 }));

		string summary =
			string.Join(" ", deliveries.TakeLast(30).Select(x => $"{x.Delivery}/{x.Held}")) + pair.Diagnostics();
		deliveries.Should().HaveCountGreaterThan(30);
		deliveries.TakeLast(30).Should().OnlyContain(
			x => x.Held == 1,
			"the held action should reach the server; the last 30 were {0}",
			summary);

		// Both ends share one process, so a hitch stalls the client's sends and the server's steps together, and the
		// physics steps that catch up afterwards run before the next frame moves any packet. Most ticks still find
		// their command waiting; on two machines, every one would.
		deliveries.Skip(before).Count(x => x.Delivery == InputDelivery.Received).Should().BeGreaterThanOrEqualTo(
			(deliveries.Count - before) * 8 / 10,
			"most ticks' commands should be there when the server needs them; the last 30 were {0}",
			summary);
		pair.Client.TicksAhead
			.Should().BeInRange(Lead - 3, Lead + 3, "the client sees the server's clock behind its own");
		pair.Client.RoundTripTime
			.Should().BeLessThan(0.1);
		pair.Server.Session.Peers[0].MalformedPackets
			.Should().Be(0);

		bool left = false;
		pair.Server.PeerLeft += _ => left = true;
		pair.Client.Leave();

		await Pair.RunUntil(() => left, frames: 120);

		left.Should().BeTrue();
		pair.Client.Mode.Should().Be(NetworkMode.Offline);
		pair.Client.BytesSentPerSecond.Should().Be(0, "the next session counts its own traffic");
		pair.Server.Session.Peers.Should().BeEmpty();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_release_build_ignores_the_conditioner()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));

		foreach (ForgeNetworkSession session in new[] { pair.Server, pair.Client })
		{
			session.HasConditioner = false;
			session.LatencyMs = 1000;
			session.LossPercent = 100;
		}

		await pair.Connect();
		await Pair.RunUntil(() => pair.Client.Session!.ClockSync.HasEstimate, frames: 300);

		pair.Client.Session!.ClockSync.HasEstimate
			.Should().BeTrue("a ping and its answer are unreliable, so the conditioner would lose them all");
		pair.Client.RoundTripTime
			.Should().BeLessThan(0.5);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Raw_transports_carry_unreliable_packets_both_ways_every_frame()
	{
		string suffix = Guid.NewGuid().ToString("N");
		var serverBranch = new Node { Name = $"RawServer {suffix}" };
		var clientBranch = new Node { Name = $"RawClient {suffix}" };
		Root.AddChild(serverBranch);
		Root.AddChild(clientBranch);
		var serverApi = new SceneMultiplayer();
		var clientApi = new SceneMultiplayer();
		Tree.SetMultiplayer(serverApi, serverBranch.GetPath());
		Tree.SetMultiplayer(clientApi, clientBranch.GetPath());
		int port = TestPort();

		GodotTransport.CreateServerPeer(port, 2, out ENetMultiplayerPeer serverPeer).Should().Be(Error.Ok);
		serverApi.MultiplayerPeer = serverPeer;
		GodotTransport.CreateClientPeer("127.0.0.1", port, out ENetMultiplayerPeer clientPeer).Should().Be(Error.Ok);
		clientApi.MultiplayerPeer = clientPeer;

		using var server = new GodotTransport(serverApi, isServer: true);
		using var client = new GodotTransport(clientApi, isServer: false);

		// [channel, reliable]
		int[,] toServer = new int[3, 2];
		int[,] toClient = new int[3, 2];
		int sentFrames = 0;
		PeerId clientId = PeerId.None;
		var unreliableArrivals = new List<int>();

		try
		{
			for (int frame = 0; frame < 240; frame++)
			{
				await Root.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);

				while (server.TryReceive(out TransportEvent received))
				{
					if (received.Kind == TransportEventKind.PeerConnected)
					{
						clientId = received.Peer;
					}
					else if (received.Kind == TransportEventKind.Packet)
					{
						toServer[received.Channel, received.Payload.Span[0]]++;

						if (received.Payload.Span[0] == 0 && received.Channel == 0)
						{
							unreliableArrivals.Add(frame);
						}
					}
				}

				while (client.TryReceive(out TransportEvent received))
				{
					if (received.Kind == TransportEventKind.Packet)
					{
						toClient[received.Channel, received.Payload.Span[0]]++;
					}
				}

				if (!clientId.IsValid || !client.Peers.Contains(PeerId.Server))
				{
					continue;
				}

				sentFrames++;

				for (byte channel = 0; channel < 3; channel++)
				{
					client.Send(PeerId.Server, channel, reliable: true, [1, channel, 2, 3]);
					client.Send(PeerId.Server, channel, reliable: false, [0, channel, 2, 3]);
					server.Send(clientId, channel, reliable: true, [1, channel, 5, 6]);
					server.Send(clientId, channel, reliable: false, [0, channel, 5, 6]);
				}
			}
		}
		finally
		{
			Tree.SetMultiplayer(null, serverBranch.GetPath());
			Tree.SetMultiplayer(null, clientBranch.GetPath());
			serverBranch.Free();
			clientBranch.Free();
		}

		static string Table(int[,] counts)
		{
			return $"ch0 r{counts[0, 1]} u{counts[0, 0]}, ch1 r{counts[1, 1]} u{counts[1, 0]}, ch2 r{counts[2, 1]} " +
				$"u{counts[2, 0]}";
		}

		string buckets = string.Join(
			"/",
			Enumerable.Range(0, 5).Select(bucket => unreliableArrivals.Count(x => x / 50 == bucket)));
		ENetPacketPeer? clientSide = clientPeer.GetPeer(1);
		string throttle = clientSide is null
			? "no peer"
			: $"throttle {clientSide.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottle)}, " +
				$"limit {clientSide.GetStatistic(ENetPacketPeer.PeerStatistic.PacketThrottleLimit)}, " +
				$"loss {clientSide.GetStatistic(ENetPacketPeer.PeerStatistic.PacketLoss)}, " +
				$"rtt {clientSide.GetStatistic(ENetPacketPeer.PeerStatistic.RoundTripTime)}";
		string hosts = $"client host sent {clientPeer.Host.PopStatistic(ENetConnection.HostStatistic.SentPackets)} " +
			$"datagrams, received {clientPeer.Host.PopStatistic(ENetConnection.HostStatistic.ReceivedPackets)}; " +
			$"server host sent {serverPeer.Host.PopStatistic(ENetConnection.HostStatistic.SentPackets)}, " +
			$"received {serverPeer.Host.PopStatistic(ENetConnection.HostStatistic.ReceivedPackets)}";
		string counts = $"{hosts}; sent {sentFrames} frames; to server {Table(toServer)}; to client " +
			$"{Table(toClient)}; client sent {client.PacketsSent} with {client.SendErrors} errors, " +
			$"server sent {server.PacketsSent} with {server.SendErrors} errors; " +
			$"unreliable ch0 arrivals per 50 frames {buckets}; client peer {throttle}";
		sentFrames.Should().BeGreaterThan(100, counts);

		for (int channel = 0; channel < 3; channel++)
		{
			for (int reliable = 0; reliable < 2; reliable++)
			{
				toServer[channel, reliable].Should().BeGreaterThanOrEqualTo((sentFrames * 9 / 10) - 1, counts);
				toClient[channel, reliable].Should().BeGreaterThanOrEqualTo((sentFrames * 9 / 10) - 1, counts);
			}
		}

		serverPeer.Close();
		clientPeer.Close();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_server_sends_at_its_rate_and_an_adaptive_client_shows_the_world_a_send_behind_at_least()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));
		pair.Server.SendRate = NetworkSendRate.EveryFourthTick;
		pair.Client.InterpolationMode = InterpolationDelayMode.Adaptive;
		bool connected = false;
		pair.Client.Connected += () => connected = true;

		pair.Server.Host().Should().Be(Error.Ok);
		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);
		await Pair.RunUntil(() => connected, frames: 600);
		await Pair.RunUntil(() => pair.Client.Session!.Mirror!.InterpolationDelay.SendInterval == 4, frames: 600);

		pair.Server.Session!.Replication!.SendInterval.Should().Be(4);
		pair.Client.Session!.Mirror!.InterpolationDelay.SendInterval.Should().Be(4, "the client measures the rate");
		pair.Client.CurrentInterpolationDelayMs.Should().BeGreaterThanOrEqualTo(
			4000.0 / Engine.PhysicsTicksPerSecond,
			"it needs the next state before it gets there");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_with_other_assets_is_refused()
	{
		using var pair = new Pair(Manifest(Burning), new ForgeNetworkManifest());
		int? refusal = null;
		pair.Client.Refused += reason => refusal = reason;

		pair.Server.Host().Should().Be(Error.Ok);
		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);

		await Pair.RunUntil(() => refusal is not null, frames: 600);

		refusal.Should().Be((int)RefusalReason.AssetRegistry);
		pair.Client.Mode.Should().Be(NetworkMode.Offline, "a refused client leaves");
		pair.Server.Session!.Peers.Should().BeEmpty();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_that_rounds_bodies_otherwise_is_refused()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));
		pair.Server.BodyPositionSteps = 100;
		int? refusal = null;
		pair.Client.Refused += reason => refusal = reason;

		pair.Server.Host().Should().Be(Error.Ok);
		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);

		await Pair.RunUntil(() => refusal is not null, frames: 600);

		pair.Server.Session!.BodyPrecision.Should().Be(BodyPrecision.Default with { PositionSteps = 100 });
		refusal.Should().Be((int)RefusalReason.BodyPrecision);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_dedicated_host_presents_nothing_until_it_leaves()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));

		pair.Server.Host(dedicated: true).Should().Be(Error.Ok);

		pair.Server.Mode.Should().Be(NetworkMode.DedicatedServer);
		ForgeManagers.Instance.HasViewer.Should().BeFalse();

		pair.Server.Leave();

		pair.Server.Mode.Should().Be(NetworkMode.Offline);
		ForgeManagers.Instance.HasViewer.Should().BeTrue();
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_manifest_builds_a_registry_the_handshake_can_compare()
	{
		NetworkAssetRegistry registry = Manifest(Burning).BuildRegistry();
		string uid = Uid(Burning);

		registry.IsSealed.Should().BeTrue();
		registry.Count(AssetKind.Effect).Should().Be(1);
		registry.IndexOf(AssetKind.Effect, uid).Should().Be(0);
		registry.Get<EffectData>(AssetKind.Effect, 0).Name.Should().NotBeEmpty();
		registry.Hash.Should().Be(Manifest(Burning).BuildRegistry().Hash, "the same manifest hashes the same");
		registry.Hash.Should().NotBe(new ForgeNetworkManifest().BuildRegistry().Hash);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_networked_scene_the_server_spawns_for_a_client_is_predicted_there_and_walks_by_its_input()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();

		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		entity.NetworkOwner = pair.Client.LocalPeer;
		DeterministicRandom? readied = null;

		void OnAdded(Node node)
		{
			if (node is ForgeEntity { IsPredicted: true } added)
			{
				added.Ready += () =>
				{
					readied = added.Random;
					added.AddChild(new ForgeEffect
					{
						EffectData = new ForgeEffectData { DurationType = DurationType.Infinite },
					});
				};
			}
		}

		Tree.NodeAdded += OnAdded;

		try
		{
			pair.ServerBranch.AddChild(body);

			entity.NetworkId.IsValid.Should().BeTrue("the server registers a networked entity as it gets ready");
			pair.Server.Session!.Replication!.Find(entity)!.Owner.Value.Should().Be(pair.Client.LocalPeer);

			await Pair.RunUntil(() => pair.Client.LocalPlayer is not null, frames: 300);
		}
		finally
		{
			Tree.NodeAdded -= OnAdded;
		}

		ForgeEntity predicted = pair.Client.LocalPlayer!;
		var predictedBody = (CharacterBody3D)predicted.GetParent();
		predicted.Should().NotBeSameAs(entity);
		predicted.IsMirror.Should().BeFalse();
		predicted.IsPredicted.Should().BeTrue("a client predicts the entity it owns");
		predicted.NetworkId.Should().Be(entity.NetworkId);
		predicted.Random.Seed.Should().Be(entity.Random.Seed, "both roll from the session's seed and the id");
		predicted.Random.Should().BeSameAs(
			readied,
			"it's seeded before its setup, so a graph the setup starts rolls with the entity's random");
		predicted.EffectsManager.GetActiveEffects().Should().ContainSingle(
			"its setup runs once it's bound as predicted, after it got ready");
		predictedBody.GetParent().Should().BeSameAs(pair.ClientBranch, "a client spawns under its spawn parent");
		pair.Client.Session!.Mirror!.Predicted.Should().Equal(predicted);
		pair.Server.LocalPlayer.Should().BeNull("the server's own peer owns nothing here");

		Vector3 start = body.GlobalPosition;
		Input.ActionPress("move_right");

		try
		{
			await Pair.RunUntil(() => body.GlobalPosition.X > start.X + 0.5f, frames: 600);
		}
		finally
		{
			Input.ActionRelease("move_right");
		}

		body.GlobalPosition.X.Should().BeGreaterThan(start.X + 0.5f, "the client's input walks the server's copy");
		predictedBody.GlobalPosition.X.Should().BeGreaterThanOrEqualTo(
			body.GlobalPosition.X - 0.01f,
			"the client walks its own copy ahead of the server");
		pair.Client.Confirmations.Should().BeGreaterThan(
			pair.Client.Corrections,
			"what the client predicted is mostly what the server ran");

		body.QueueFree();
		await Pair.RunUntil(() => pair.Client.LocalPlayer is null, frames: 300);

		pair.Client.LocalPlayer.Should().BeNull("freed on the server, it goes from the client");
		pair.Client.Session.Mirror.Entities.Should().BeEmpty();
		GodotObject.IsInstanceValid(predictedBody).Should().BeFalse();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_spawned_mirror_is_where_its_body_is_shown_before_what_its_spawn_sets_off_runs()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();

		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		body.Position = new Vector3(5, 0, 0);
		Vector3? boundAt = null;
		pair.Client.Session!.Mirror!.Spawned += x => boundAt ??= ((ForgeEntity)x).GetParent<Node3D>().GlobalPosition;
		pair.ServerBranch.AddChild(body);

		await Pair.RunUntil(() => boundAt is not null, frames: 300);

		boundAt.Should().NotBeNull();
		boundAt.Value.X
			.Should().BeApproximately(5, 0.01f, "it's placed as it's bound, not left where its scene has it");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_networked_entity_placed_on_both_ends_is_bound_by_its_place_and_follows_the_server()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		CharacterBody3D serverBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		CharacterBody3D clientBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		pair.ServerBranch.AddChild(serverBody);
		pair.ClientBranch.AddChild(clientBody);
		pair.ClientBranch.AddChild(new ForgeWorldHistory());
		ForgeEntity entity = serverBody.GetNode<ForgeEntity>("Forge Entity");
		ForgeEntity mirror = clientBody.GetNode<ForgeEntity>("Forge Entity");
		await Pair.RunUntil(() => mirror.WorldHistory is not null, frames: 10);
		mirror.WorldHistory.Should().NotBeNull("the client's level history took it in before the session joined");
		await pair.Connect();

		mirror.IsMirror.Should().BeTrue("the client bound it as it joined");
		mirror.WorldHistory.Should().BeNull("a mirror leaves the world history it was in, which would advance it");
		clientBody.PhysicsInterpolationMode.Should().Be(Node.PhysicsInterpolationModeEnum.Off);
		mirror.NetworkId.Should().Be(entity.NetworkId).And.Be(new NetworkEntityId(1));
		pair.Server.Session!.Replication!.Find(entity)!.IsPlaced.Should().BeTrue();

		var target = new Vector3(3, 0, -2);
		serverBody.GlobalPosition = target;
		await Pair.RunUntil(() => clientBody.GlobalPosition.DistanceTo(target) < 0.01f, frames: 300);

		clientBody.GlobalPosition.DistanceTo(target).Should().BeLessThan(0.01f);
		mirror.Input!.Current.Held.Should().Be(0, "the world owns it, so no machine reads its devices");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_projectile_s_launch_and_end_reach_a_mirror_which_flies_it_along_the_same_path()
	{
		ForgeNetworkManifest manifest = SceneManifest(Body);
		manifest.Projectiles.Add(Uid(Ball));
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		CharacterBody3D serverBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		CharacterBody3D clientBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		pair.ServerBranch.AddChild(serverBody);
		pair.ClientBranch.AddChild(clientBody);
		ForgeEntity entity = serverBody.GetNode<ForgeEntity>("Forge Entity");
		ForgeEntity mirror = clientBody.GetNode<ForgeEntity>("Forge Entity");
		await pair.Connect();
		await Pair.RunUntil(() => false, frames: 5);

		ForgeProjectileData ball = ResourceLoader.Load<ForgeProjectileData>(Ball);
		ProjectileFlight launched = ForgeShots3D.Launch(entity, ball, new Vector3(1, 2, 3), Vector3.Forward);
		await Pair.RunUntil(() => mirror.Shots.Flights.Count > 0, frames: 120);

		ProjectileFlight shown = mirror.Shots.Flights.Should().ContainSingle().Subject;
		shown.Id.Should().Be(launched.Id);
		shown.Origin.Should().Be(launched.Origin);
		shown.Velocity.Should().Be(launched.Velocity);
		shown.Projectile.Should().BeSameAs(ball.GetProjectileData());
		shown.Instigator.Should().BeSameAs(mirror);

		entity.Shots.End(launched.Id, FlightEnd.Impact, new System.Numerics.Vector3(1, 2, 2)).Should().BeTrue();
		await Pair.RunUntil(() => !mirror.Shots.Flights[0].IsFlying, frames: 120);

		mirror.Shots.Flights[0].End.Should().Be(FlightEnd.Impact);
		mirror.Shots.Flights[0].EndPoint.Should().Be(new System.Numerics.Vector3(1, 2, 2));
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_shows_its_player_s_launch_where_its_own_clock_has_it_not_the_game_s()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		body.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = pair.Client.LocalPeer;
		pair.ServerBranch.AddChild(body);
		await Pair.RunUntil(() => pair.Client.LocalPlayer is not null, frames: 300);
		await Pair.RunUntil(() => false, frames: 5);
		ForgeEntity player = pair.Client.LocalPlayer!;

		var scene = new PackedScene();
		var template = new Node3D();
		scene.Pack(template);
		template.Free();
		var ball = new ForgeProjectileData { Speed = 10, Scene = scene };
		var origin = new Vector3(1, 2, 3);
		long launchTick = 0;
		long launchedAt = 0;

		// Fired in one of the player's predicted ticks, and again when a correction runs that tick again, as an ability
		// fires it.
		player.Mover = new LaunchingMover(player.Mover!, () =>
		{
			if (launchTick == 0 || EntitySimulation.TickOf(player) == launchTick)
			{
				launchTick = ForgeShots3D.Launch(player, ball, origin, Vector3.Forward).Tick;
				launchedAt = ForgeManagers.Instance.Clock.Tick;
			}
		});
		await Pair.RunUntil(() => launchTick != 0, frames: 60);
		await Pair.RunUntil(() => false, frames: 3);

		launchTick.Should().BeGreaterThan(launchedAt, "the client's player runs ahead of the game's clock");

		ShotVisuals visuals = ShotVisuals.Of(player)!;
		visuals._Process(0);
		Node3D shown = visuals.GetChildren().OfType<Node3D>().Last(x => !x.IsQueuedForDeletion());
		double ticks = EntitySimulation.TickOf(player) - 1 + Engine.GetPhysicsInterpolationFraction() - launchTick;

		shown.GlobalPosition.DistanceTo(origin).Should().BeApproximately(
			(float)(ticks * 10 * ForgeManagers.Instance.Clock.FixedDeltaTime),
			0.001f,
			"the shot flies on the clock its player runs on");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_placed_entity_nothing_moved_stays_exactly_where_its_scene_has_it()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var placed = new Transform3D(
			new Basis(new Vector3(1, 1, 0).Normalized(), 0.3f),
			new Vector3(4.0722361f, 0.0004f, -3.1852062f));
		CharacterBody3D serverBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		CharacterBody3D clientBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		serverBody.Transform = placed;
		clientBody.Transform = placed;
		pair.ServerBranch.AddChild(serverBody);
		pair.ClientBranch.AddChild(clientBody);
		await pair.Connect();
		await Pair.RunUntil(() => false, frames: 30);

		clientBody.GlobalTransform.Should().Be(placed, "the server's rounding can't tell it from where it stands");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_networked_scene_is_the_server_s_to_spawn_and_belongs_to_whoever_spawned_it()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		PackedScene scene = ResourceLoader.Load<PackedScene>(Body);

		SceneInstantiationUtilities.Instantiate3D(
			new GraphContext(),
			0,
			scene,
			InstantiateParentMode.Node,
			pair.ClientBranch,
			null,
			null,
			null,
			passOwnership: false).Should().BeNull("a client gets networked scenes from the server");

		CharacterBody3D spawner = scene.Instantiate<CharacterBody3D>();
		spawner.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = pair.Client.LocalPeer;
		pair.ServerBranch.AddChild(spawner);

		Node? spawned = SceneInstantiationUtilities.Instantiate3D(
			new GraphContext(),
			0,
			scene,
			InstantiateParentMode.Node,
			pair.ServerBranch,
			spawner.GetNode<ForgeEntity>("Forge Entity"),
			null,
			null,
			passOwnership: false);

		spawned.Should().NotBeNull();
		spawned.GetNode<ForgeEntity>("Forge Entity").NetworkOwner.Should().Be(pair.Client.LocalPeer);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_Server_Only_ability_resource_makes_ability_data_its_owner_doesn_t_predict()
	{
		var ability = new ForgeAbilityData { Name = "Smite", ServerOnly = true };

		ability.GetAbilityData().ServerOnly.Should().BeTrue();
		new ForgeAbilityData { Name = "Dash" }.GetAbilityData().ServerOnly.Should().BeFalse();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_predicted_GDScript_ability_runs_on_the_client_ahead_of_the_server_with_the_input_s_aim()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, GrantScripted);

		await Press("skill_1", () => Logged(player, "started"));

		Logged(player, "started").Should().BeTrue("the client predicts its player's ability");
		Logged(served, "started").Should().BeFalse("the client runs its player ahead of the server");

		await Pair.RunUntil(() => Logged(served, "ended") && Logged(player, "ended"), frames: 300);

		Log(served).Should().Equal("started", "ended");
		Log(player).Should().Equal("started", "ended");
		Vector3 aimed = player.GetMeta("data").AsGodotDictionary()["direction"].AsVector3();
		aimed.Should().Be(Vector3.Forward, "with no aim source, the input aims along the body's forward");
		served.GetMeta("data").AsGodotDictionary()["direction"].AsVector3().Should().Be(aimed);
		pair.Client.Confirmations.Should().BeGreaterThan(pair.Client.Corrections);

		await Press("skill_2", () => served.HasMeta("unpredicted"));

		served.HasMeta("unpredicted").Should().BeTrue();
		player.HasMeta("unpredicted").Should().BeFalse("a script that isn't predicted runs on the server alone");
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_session_leaves_entities_of_another_multiplayer_branch_alone()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		pair.ServerBranch.AddChild(body);
		var session = new ForgeNetworkSession
		{
			Port = TestPort(),
			Manifest = SceneManifest(Body),
		};
		Root.AddChild(session);

		session.Host().Should().Be(Error.Ok);

		body.GetNode<ForgeEntity>("Forge Entity").NetworkId.IsValid
			.Should().BeFalse("a session on the tree's multiplayer sees the whole tree, and this is another's");
		session.Leave();
		session.Free();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Leaving_clears_the_local_player_and_only_a_session_in_the_tree_reports_it()
	{
		using var pair = new Pair(Manifest(Burning), Manifest(Burning));
		await pair.Connect();
		int disconnected = 0;
		pair.Client.Disconnected += () => disconnected++;

		pair.ClientBranch.RemoveChild(pair.Client);
		pair.ClientBranch.AddChild(pair.Client);
		disconnected.Should().Be(0, "a level on its way out has nothing to do about it");
		pair.Client.Mode.Should().Be(NetworkMode.Offline);

		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);
		pair.Client.Leave();

		disconnected.Should().Be(1);
		pair.Client.LocalPlayer.Should().BeNull();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_entity_that_stops_being_this_machine_s_lets_go_of_its_input()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		pair.ServerBranch.AddChild(body);
		Input.ActionPress("move_right");

		try
		{
			await Pair.RunUntil(() => body.GlobalPosition.X > 0.5f, frames: 300);
			body.GlobalPosition.X.Should().BeGreaterThan(0.5f, "offline, this machine reads its devices");

			pair.Server.Host().Should().Be(Error.Ok);
			await Pair.RunUntil(() => false, frames: 60);
			float stopped = body.GlobalPosition.X;
			await Pair.RunUntil(() => false, frames: 30);

			body.GlobalPosition.X.Should().BeApproximately(stopped, 0.01f, "the world owns it now, and nobody's input");
		}
		finally
		{
			Input.ActionRelease("move_right");
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_mirror_that_freed_itself_is_nothing_to_despawn()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		pair.ServerBranch.AddChild(body);
		await Pair.RunUntil(() => pair.Client.Session!.Mirror!.Entities.Count > 0, frames: 300);

		((ForgeEntity)pair.Client.Session!.Mirror!.Entities[0]).GetParent().Free();

		pair.Client.Invoking(x => x.Leave()).Should().NotThrow();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Despawning_part_of_a_level_leaves_the_level()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		(Node3D serverGone, Node3D _) = PlaceTwoInALevel(pair.ServerBranch);
		(Node3D clientGone, Node3D clientKept) = PlaceTwoInALevel(pair.ClientBranch);
		await pair.Connect();

		serverGone.QueueFree();
		await Pair.RunUntil(() => !GodotObject.IsInstanceValid(clientGone), frames: 300);

		GodotObject.IsInstanceValid(clientGone).Should().BeFalse("the server despawned it");
		GodotObject.IsInstanceValid(clientKept).Should().BeTrue("the level it was part of stays");
		clientKept.GetParent().IsInsideTree().Should().BeTrue();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_mirror_holds_the_effects_of_the_server_s_entity_and_runs_none_of_them()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);
		await pair.Connect();
		pair.Server.Session!.Replication!.DefaultEffectVisibility.Should().Be(EffectVisibility.Public);

		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		entity.BaseTags = new ForgeTagContainer { ContainerTags = ["trait.flammable"] };
		pair.ServerBranch.AddChild(body);
		ActiveEffectHandle handle = Apply(entity, Burning)!;

		await Pair.RunUntil(() => Mirrored(pair, entity)?.EffectsManager.GetActiveEffects().Any() == true, frames: 300);

		ForgeEntity mirror = Mirrored(pair, entity)!;
		ActiveEffectHandle mirrored = mirror.EffectsManager.GetActiveEffects().Should().ContainSingle().Subject;
		mirrored.Effect!.EffectData.Should().Be(ResourceLoader.Load<ForgeEffectData>(Burning).GetEffectData());
		mirrored.Effect.Ownership.Source.Should().BeSameAs(mirror, "the server's entity gave it to itself");
		mirrored.TotalDuration.Should().Be(handle.TotalDuration);
		mirrored.RemainingDuration.Should().BeInRange(0.1, handle.TotalDuration);

		double before = mirrored.RemainingDuration;
		await Pair.RunUntil(() => mirrored.RemainingDuration < before - 0.2, frames: 300);

		mirrored.RemainingDuration.Should().BeLessThan(before - 0.2, "what's left follows the server");
		mirrored.ComponentInstances.Should().BeEmpty();

		entity.EffectsManager.RemoveEffect(handle);
		await Pair.RunUntil(() => !mirrored.IsValid, frames: 300);

		mirrored.IsValid.Should().BeFalse("it ends when the server says");
		mirror.EffectsManager.GetActiveEffects().Should().BeEmpty();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_effect_s_visibility_decides_which_mirrors_hold_it()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);
		await pair.Connect();
		CharacterBody3D mineBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		CharacterBody3D theirsBody = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity mine = mineBody.GetNode<ForgeEntity>("Forge Entity");
		ForgeEntity theirs = theirsBody.GetNode<ForgeEntity>("Forge Entity");
		mine.NetworkOwner = pair.Client.LocalPeer;
		pair.ServerBranch.AddChild(mineBody);
		pair.ServerBranch.AddChild(theirsBody);

		Apply(mine, OwnerOnlyCooldown);
		Apply(theirs, OwnerOnlyCooldown);
		Apply(mine, ServerOnlyGrants);
		Apply(theirs, ServerOnlyGrants);

		// A public effect travels in the same entry as anything that leaked, so once it's here, a leak would be too.
		Apply(mine, Fallen);
		Apply(theirs, Fallen);

		await Pair.RunUntil(
			() => Mirrored(pair, mine)?.EffectsManager.GetActiveEffects().Any() == true
				&& Mirrored(pair, theirs)?.EffectsManager.GetActiveEffects().Any() == true,
			frames: 300);

		EffectNames(Mirrored(pair, mine)!).Should().Equal("Dash Cooldown", "Fallen");
		EffectNames(Mirrored(pair, theirs)!).Should().Equal(["Fallen"], "the cooldown is another's and owner-only");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Custom_data_reaches_a_mirror_by_the_codec_both_ends_registered()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);
		pair.Server.RegisterEffectContext("count", WriteCount, ReadCount);
		pair.Client.RegisterEffectContext("count", WriteCount, ReadCount);
		await pair.Connect();

		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		pair.ServerBranch.AddChild(body);
		EffectData data = ResourceLoader.Load<ForgeEffectData>(Fallen).GetEffectData();
		entity.EffectsManager.ApplyEffect(new Effect(data, new EffectOwnership(entity, entity)), 7);

		await Pair.RunUntil(() => Mirrored(pair, entity)?.EffectsManager.GetActiveEffects().Any() == true, frames: 300);

		ActiveEffectHandle mirrored =
			Mirrored(pair, entity)!.EffectsManager.GetActiveEffects().Should().ContainSingle().Subject;
		mirrored.TryGetContextData(out int count).Should().BeTrue();
		count.Should().Be(7);

		static void WriteCount(BitWriter writer, int value)
		{
			writer.WriteVarInt(value);
		}

		static int ReadCount(BitReader reader)
		{
			return (int)reader.ReadVarInt();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Context_data_from_gdscript_reaches_a_mirror_when_both_ends_replicate_it()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);
		pair.Server.ReplicateScriptContextData = true;
		pair.Client.ReplicateScriptContextData = true;
		await pair.Connect();

		ForgeEntity Spawn(Variant contextData)
		{
			CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
			ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
			pair.ServerBranch.AddChild(body);
			ResourceLoader.Load<ForgeEffectData>(Fallen).CreateEffect(entity, entity, 1).ApplyTo(entity, contextData);
			return entity;
		}

		ForgeEntity scaled = Spawn(2.5);
		ForgeEntity tagged = Spawn(new global::Godot.Collections.Dictionary { ["kind"] = "fire" });

		await Pair.RunUntil(
			() => Mirrored(pair, scaled)?.EffectsManager.GetActiveEffects().Any() == true
				&& Mirrored(pair, tagged)?.EffectsManager.GetActiveEffects().Any() == true,
			frames: 300);

		Mirrored(pair, scaled)!.EffectsManager.GetActiveEffects().Single()
			.TryGetContextData(out float amount).Should().BeTrue();
		amount.Should().Be(2.5f);
		Mirrored(pair, tagged)!.EffectsManager.GetActiveEffects().Single()
			.TryGetContextData(out Variant data).Should().BeTrue();
		data.AsGodotDictionary()["kind"].AsString().Should().Be("fire");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Activation_data_reaches_the_player_s_client_by_the_codec_both_ends_registered()
	{
		object? received = await DataOfARunTheServerStarts(
			x => x.TryActivate(7, out _),
			x => x.RegisterActivationData(
				"count",
				static (writer, value) => writer.WriteVarInt(value),
				static reader => (int)reader.ReadVarInt()));

		received.Should().Be(7);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task The_aim_an_ability_is_activated_with_reaches_the_player_s_client()
	{
		var aim = new AimActivationData(new Vector3(1, 2, 3), Vector3.Forward, new Vector3(4, 5, 6));
		var aim2D = new AimActivationData2D(new Vector2(1, 2), Vector2.Up, new Vector2(3, 4));

		(await DataOfARunTheServerStarts(x => x.TryActivate(aim, out _))).Should().Be(aim);
		(await DataOfARunTheServerStarts(x => x.TryActivate(aim2D, out _))).Should().Be(aim2D);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Activation_data_from_gdscript_reaches_the_player_s_client_when_both_ends_replicate_it()
	{
		object? amount = await DataOfARunTheServerStarts(
			x => new ForgeAbilityHandle { Handle = x }.TryActivate(null, 2.5),
			x => x.ReplicateScriptContextData = true);
		object? data = await DataOfARunTheServerStarts(
			x => new ForgeAbilityHandle { Handle = x }.TryActivate(
				null,
				new global::Godot.Collections.Dictionary { ["kind"] = "fire" }),
			x => x.ReplicateScriptContextData = true);

		amount.Should().Be(2.5f);
		((Variant)data!).AsGodotDictionary()["kind"].AsString().Should().Be("fire");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_input_event_a_client_raises_reaches_its_player_on_both_ends_when_it_s_allowed()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var allowed = new ForgeTagContainer { ContainerTags = ["event.arena"] };
		pair.Server.InputEventTags = allowed;
		pair.Client.InputEventTags = allowed;
		await pair.Connect();
		(ForgeEntity served, ForgeEntity predicted) = await JoinPlayer(pair, _ => { });
		TagsManager tags = ForgeManagers.Instance.TagsManager;
		int servedHeard = 0;
		int predictedHeard = 0;
		served.Events.Subscribe(Tag.RequestTag(tags, "event.arena.frag"), _ => servedHeard++);
		predicted.Events.Subscribe(Tag.RequestTag(tags, "event.arena.frag"), _ => predictedHeard++);
		served.Events.Subscribe(Tag.RequestTag(tags, "event.death"), _ => servedHeard += 100);
		predicted.Events.Subscribe(Tag.RequestTag(tags, "event.death"), _ => predictedHeard += 100);

		pair.Client.RaiseInputEvent("event.arena.frag");
		pair.Client.RaiseInputEvent("event.death");
		await Pair.RunUntil(() => servedHeard > 0, frames: 300);
		await Pair.RunUntil(() => false, frames: 10);

		servedHeard.Should().Be(1, "the server raises the allowed event once, and never the other");
		predictedHeard.Should().BeGreaterThanOrEqualTo(1, "the client raises it as the tick begins")
			.And.BeLessThan(100, "a tag outside Input Event Tags isn't raised");
	}

	// A pet with an input of its own, say, beside the player.
	[TestCase(true)]
	[TestCase(false)]
	[RequireGodotRuntime]
	public async Task An_input_event_reaches_everything_its_player_owns(bool isClientS)
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var allowed = new ForgeTagContainer { ContainerTags = ["event.arena"] };
		pair.Server.InputEventTags = allowed;
		pair.Client.InputEventTags = allowed;
		await pair.Connect();
		ForgeNetworkSession session = isClientS ? pair.Client : pair.Server;
		var tag = Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.arena.frag");
		int[] heard = new int[3];
		int[] predicted = new int[3];
		var entities = new List<ForgeEntity>();

		for (int i = 0; i < heard.Length; i++)
		{
			int number = i;
			CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
			ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
			entity.NetworkOwner = i < 2 ? session.LocalPeer : 0;
			pair.ServerBranch.AddChild(body);
			entity.Events.Subscribe(tag, _ => heard[number]++);
			entities.Add(entity);
		}

		await Pair.RunUntil(() => pair.Client.Session!.Mirror!.Entities.Count == heard.Length, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		for (int i = 0; i < heard.Length; i++)
		{
			int number = i;
			Mirrored(pair, entities[i])!.Events.Subscribe(tag, _ => predicted[number]++);
		}

		session.RaiseInputEvent("event.arena.frag");
		await Pair.RunUntil(() => heard[0] > 0, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		heard.Should().Equal(1, 1, 0);
		predicted.Should().Equal(isClientS ? heard : [0, 0, 0], "a client raises its own on the same ones");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task Replacing_a_codec_leaves_its_old_type_to_the_script_context_data()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);

		foreach (ForgeNetworkSession session in new[] { pair.Server, pair.Client })
		{
			session.ReplicateScriptContextData = true;
			session.RegisterEffectContext("custom", (w, x) => w.WriteFloat(x), reader => reader.ReadFloat());
			session.RegisterEffectContext("custom", (w, x) => w.WriteVarInt(x), reader => reader.ReadVarInt());
		}

		await pair.Connect();
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		pair.ServerBranch.AddChild(body);
		ResourceLoader.Load<ForgeEffectData>(Fallen).CreateEffect(entity, entity, 1).ApplyTo(entity, 2.5);

		await Pair.RunUntil(() => Mirrored(pair, entity)?.EffectsManager.GetActiveEffects().Any() == true, frames: 300);

		Mirrored(pair, entity)!.EffectsManager.GetActiveEffects().Single()
			.TryGetContextData(out float amount).Should().BeTrue();
		amount.Should().Be(2.5f);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void A_codec_cannot_take_a_key_of_the_script_context_data()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);

		Action register = () => pair.Server.RegisterEffectContext(
			"forge.script.int",
			(w, x) => w.WriteFloat(x),
			reader => reader.ReadFloat());

		register.Should().Throw<ArgumentException>();
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_long_string_from_gdscript_reaches_a_mirror()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest(), withPlayer: false);
		pair.Server.ReplicateScriptContextData = true;
		pair.Client.ReplicateScriptContextData = true;
		await pair.Connect();
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		pair.ServerBranch.AddChild(body);
		string text = new('x', 5000);
		ResourceLoader.Load<ForgeEffectData>(Fallen).CreateEffect(entity, entity, 1).ApplyTo(entity, text);

		await Pair.RunUntil(() => Mirrored(pair, entity)?.EffectsManager.GetActiveEffects().Any() == true, frames: 300);

		Mirrored(pair, entity).Should().NotBeNull("the packet that carries it isn't malformed");
		Mirrored(pair, entity)!.EffectsManager.GetActiveEffects().Single()
			.TryGetContextData(out string? data).Should().BeTrue();
		data.Should().Be(text);
	}

	[TestCase]
	[RequireGodotRuntime]
	public void Variant_context_data_longer_than_its_packet_is_malformed()
	{
		var writer = new BitWriter();
		writer.WriteVarUInt(1UL << 40);

		Action read = () => ScriptContextCodecs.ReadVariant(new BitReader(writer.WrittenBytes.ToArray()));

		read.Should().Throw<MalformedPacketException>("the length is checked before the bytes are allocated");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task More_input_events_than_a_command_carries_go_out_over_the_next_ticks()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var allowed = new ForgeTagContainer { ContainerTags = ["event.arena"] };
		pair.Server.InputEventTags = allowed;
		pair.Client.InputEventTags = allowed;
		await pair.Connect();
		(ForgeEntity served, _) = await JoinPlayer(pair, _ => { });
		int heard = 0;
		served.Events.Subscribe(
			Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.arena.frag"),
			_ => heard++);
		const int raised = InputCodec.MaxEventsPerCommand + 4;

		for (int i = 0; i < raised; i++)
		{
			pair.Client.RaiseInputEvent("event.arena.frag");
		}

		await Pair.RunUntil(() => heard >= raised, frames: 300);
		await Pair.RunUntil(() => false, frames: 10);

		heard.Should().Be(raised);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_input_event_raised_as_the_player_appears_reaches_the_server_s_copy()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var allowed = new ForgeTagContainer { ContainerTags = ["event.arena"] };
		pair.Server.InputEventTags = allowed;
		pair.Client.InputEventTags = allowed;
		pair.Client.LatencyMs = 100;

		// Its own clock, which starts behind the server's until the first clock estimate places it ahead, with room for
		// the test runner's bursts.
		pair.Client.ClockOverride = null;
		pair.Client.LeadMarginTicks = 20;
		pair.Client.LocalPlayerChanged += player =>
		{
			if (player is not null)
			{
				pair.Client.RaiseInputEvent("event.arena.frag");
			}
		};
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity served = body.GetNode<ForgeEntity>("Forge Entity");
		int heard = 0;
		pair.Server.PeerJoined += peer =>
		{
			served.NetworkOwner = (int)peer;
			pair.ServerBranch.AddChild(body);
			served.Events.Subscribe(
				Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.arena.frag"),
				_ => heard++);
		};

		await pair.Connect();
		await Pair.RunUntil(() => heard > 0, frames: 300);
		await Pair.RunUntil(() => false, frames: 10);

		heard.Should().Be(1);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task An_input_event_does_not_wait_for_another_player()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		var allowed = new ForgeTagContainer { ContainerTags = ["event.arena"] };
		pair.Server.InputEventTags = allowed;
		pair.Client.InputEventTags = allowed;
		await pair.Connect();
		int heard = 0;

		pair.Client.RaiseInputEvent("event.arena.frag");
		await JoinPlayer(pair, entity => entity.Events.Subscribe(
			Tag.RequestTag(ForgeManagers.Instance.TagsManager, "event.arena.frag"),
			_ => heard++));
		await Pair.RunUntil(() => heard > 0, frames: 60);

		heard.Should().Be(0, "it was raised before this player was there");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_with_other_effect_codecs_is_refused()
	{
		using var pair = new Pair(EffectsManifest(), EffectsManifest());
		pair.Server.RegisterEffectContext("count", static (writer, value) => writer.WriteVarInt(value), Read);
		int? refusal = null;
		pair.Client.Refused += reason => refusal = reason;

		pair.Server.Host().Should().Be(Error.Ok);
		pair.Client.Join("127.0.0.1").Should().Be(Error.Ok);

		await Pair.RunUntil(() => refusal is not null, frames: 600);

		refusal.Should().Be((int)RefusalReason.AssetRegistry);

		static int Read(BitReader reader)
		{
			return (int)reader.ReadVarInt();
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public void An_effect_s_visibility_comes_from_its_resource()
	{
		new ForgeEffectData { DurationType = DurationType.Infinite, Visibility = EffectVisibility.ServerOnly }
			.GetEffectData().Visibility.Should().Be(EffectVisibility.ServerOnly);
		new ForgeEffectData { DurationType = DurationType.Infinite }
			.GetEffectData().Visibility.Should().Be(EffectVisibility.Default);
		ForgeSettings.DefaultEffectVisibility.Should().Be(EffectVisibility.Public);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_mirror_shows_what_the_server_s_graph_shows_until_the_server_s_run_ends()
	{
		ForgeNetworkManifest manifest = Manifest();
		manifest.Abilities.Add(Uid(HideAbility));
		manifest.Scenes.Add(Uid(Body));
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();

		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity entity = body.GetNode<ForgeEntity>("Forge Entity");
		pair.ServerBranch.AddChild(body);
		AbilityHandle hide = entity.Abilities.GrantAbilityPermanently(
			ResourceLoader.Load<ForgeAbilityData>(HideAbility).GetAbilityData(),
			1,
			LevelComparison.Higher,
			null);
		hide.TryActivate(out _).Should().BeTrue();

		await Pair.RunUntil(() => Mirrored(pair, entity)?.GetParent<Node3D>().Visible == false, frames: 300);

		Node3D mirror = Mirrored(pair, entity)!.GetParent<Node3D>();
		mirror.Visible.Should().BeFalse("the mirror's copy of the graph holds the override the server's holds");

		hide.Cancel();
		await Pair.RunUntil(() => mirror.Visible, frames: 300);

		mirror.Visible.Should().BeTrue("the override ends when the server's run does");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_networked_scene_the_client_s_player_spawns_shows_at_once_and_the_server_s_spawn_binds_it()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		PackedScene scene = ResourceLoader.Load<PackedScene>(Body);
		(_, ForgeEntity player) = await JoinShooter(pair, scene);
		ReplicationClient mirror = pair.Client.Session!.Mirror!;

		await Press("skill_1", () => mirror.Predicted.Count > 1);

		var shot = (ForgeEntity)mirror.Predicted[^1];
		shot.Should().NotBeSameAs(player);
		shot.IsPredicted.Should().BeTrue();
		shot.NetworkId.IsValid.Should().BeFalse("the client made it ahead of the server");

		await Pair.RunUntil(() => shot.NetworkId.IsValid, frames: 300);

		shot.NetworkId.IsValid.Should().BeTrue("the server's spawn bound it");
		mirror.Find(shot.NetworkId).Should().BeSameAs(shot);
		pair.Server.Session!.Replication!.Find(shot.NetworkId)!.SpawnKey.Should().NotBeNull();
		Bodies(player).Should().ContainSingle("the client made the shot once, and the server's spawn made no other");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_predicted_spawn_freed_outright_leaves_the_client_s_timeline()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		(_, ForgeEntity player) = await JoinShooter(pair, ResourceLoader.Load<PackedScene>(Body));
		ReplicationClient mirror = pair.Client.Session!.Mirror!;

		await Press("skill_1", () => mirror.Predicted.Count > 1);
		var shot = (ForgeEntity)mirror.Predicted[^1];
		shot.GetParent().QueueFree();

		await Pair.RunUntil(() => !mirror.Predicted.Contains(shot), frames: 30);

		mirror.Predicted
			.Should().NotContain(shot, "something freed it outright, so the timeline no longer advances it");
		mirror.Predicted
			.Should().Contain(player);

		await Pair.RunUntil(() => mirror.Predicted.Count > 1 && mirror.Predicted[^1].NetworkId.IsValid, frames: 300);

		mirror.Predicted.Should().HaveCount(2, "the server's spawn found nothing to bind, and made its own");
		IForgeEntity made = mirror.Predicted[^1];
		made.Should().NotBeSameAs(shot);
		made.NetworkId.IsValid.Should().BeTrue("the server's spawn made it");
		mirror.Find(made.NetworkId).Should().BeSameAs(made);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_correction_holds_again_what_only_this_machine_shows_that_the_tick_it_runs_again_made()
	{
		ForgeNetworkManifest manifest = EffectsManifest();
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinShooter(pair, Cosmetic());
		long beforePress = pair.Client.Clock.Tick;

		Apply(served, Fallen);
		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D shown = Bodies(player).Single();
		long? replayedFrom = null;
		pair.Client.Session!.Mirror!.Replayed += x => replayedFrom = Math.Min(replayedFrom ?? x, x);

		await Pair.RunUntil(() => replayedFrom < beforePress, frames: 300);

		replayedFrom
			.Should().BeLessThan(beforePress, "what landed before the press puts the player right from before it");
		Bodies(player)
			.Should().Equal([shown], "running the tick it was made in found it again");
		GodotObject.IsInstanceValid(shown)
			.Should().BeTrue();
		shown.IsQueuedForDeletion()
			.Should().BeFalse();
	}

	// A level history doesn't keep it, since it was never there.
	[TestCase(false)]
	[TestCase(true)]
	[RequireGodotRuntime]
	public async Task A_correction_frees_what_only_this_machine_shows_that_no_tick_it_runs_again_makes(bool hasHistory)
	{
		ForgeNetworkManifest manifest = EffectsManifest();
		using var pair = new Pair(manifest, manifest, withPlayer: false);

		if (hasHistory)
		{
			pair.ClientBranch.AddChild(new ForgeWorldHistory());
		}

		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) =
			await JoinShooter(pair, Cosmetic(isEntity: hasHistory), blockedBy: "state.fallen");
		long corrections = pair.Client.Corrections;

		Apply(served, Fallen);
		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D shown = Bodies(player).Single();

		await Pair.RunUntil(
			() => !GodotObject.IsInstanceValid(shown) || shown.IsQueuedForDeletion(),
			frames: 300);

		pair.Client.Corrections.Should().BeGreaterThan(corrections);
		(!GodotObject.IsInstanceValid(shown) || shown.IsQueuedForDeletion())
			.Should().BeTrue("the press was blocked once the server's word reached the tick before it");
	}

	// An ability the server starts by itself, whose ticks so far the client runs in a correction.
	[TestCase]
	[RequireGodotRuntime]
	public async Task A_correction_makes_what_only_this_machine_shows_in_a_run_the_client_hears_of_later()
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing();
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));

		served.Abilities.GrantedAbilities.Single().TryActivate(out _).Should().BeTrue();
		await Pair.RunUntil(() => Bodies(player).Count > 0, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		Bodies(player).Should().HaveCount(2, "one is the action's, the other the state's");
	}

	// The wind-up is longer for one who has fallen, as the server's has by the tick of the press. The client hears of
	// that once even the longer one is over there.
	[TestCase]
	[RequireGodotRuntime]
	public async Task A_correction_keeps_what_only_this_machine_shows_that_another_tick_makes()
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing();
		using var pair = new Pair(manifest, manifest, withPlayer: false);

		(ForgeEntity player, List<Node3D> shown) = await CorrectShown(pair, ability);

		shown.Should().HaveCount(2);
		Bodies(player).Should().BeEquivalentTo(shown);
	}

	// One who has fallen shows the scenes under another parent, after the same wind-up or a longer one.
	[TestCase(0.05)]
	[TestCase(0.1)]
	[RequireGodotRuntime]
	public async Task A_correction_makes_what_only_this_machine_shows_again_under_another_parent(double windUp)
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(fallenWindUp: windUp, movesParent: true);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		(ForgeEntity player, List<Node3D> shown) = await CorrectShown(pair, ability);

		shown.Should().HaveCount(2);
		Bodies(player).Should().BeEmpty("no tick that ran again made them there");
		player.GetChildren().OfType<Node3D>().Should().HaveCount(2);
	}

	// One who has fallen shows another scene, after the same wind-up or a longer one.
	[TestCase(0.05)]
	[TestCase(0.1)]
	[RequireGodotRuntime]
	public async Task A_correction_replaces_what_only_this_machine_shows_with_another_scene(double windUp)
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(fallenWindUp: windUp, swapsScene: true);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		(ForgeEntity player, List<Node3D> shown) = await CorrectShown(pair, ability);

		shown.Should().HaveCount(2);
		Bodies(player).Should().HaveCount(2);
		Bodies(player).Should().OnlyContain(x => x.HasMeta("other"));
	}

	// The player falls on the server and gets up again, both before the tick of the press, and the client hears of the
	// first alone and then of the second.
	[TestCase]
	[RequireGodotRuntime]
	public async Task A_correction_makes_again_what_only_this_machine_shows_that_one_before_it_took_away()
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(fallenWindUp: 0.05, swapsScene: true);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));

		bool AreOthers()
		{
			return Bodies(player).Count > 0 && Bodies(player).TrueForAll(x => x.HasMeta("other"));
		}

		await Press("skill_1", () => Bodies(player).Count > 0);
		ActiveEffectHandle fallen = Apply(served, Fallen)!;
		await Pair.RunUntil(AreOthers, frames: 60);
		AreOthers().Should().BeTrue();
		served.EffectsManager.RemoveEffect(fallen);
		await Pair.RunUntil(() => !AreOthers(), frames: 60);
		await Pair.RunUntil(() => false, frames: 30);

		Bodies(player).Should().HaveCount(2);
		Bodies(player).Should().OnlyContain(x => !x.HasMeta("other"));
	}

	// Two timers run the same node. For one who has fallen one never ends, and the other ends a little later: the
	// second, with the first's scene gone, or the first, nearer to the tick the second ended in, which is still to run.
	[TestCase(60, 0.12, false)]
	[TestCase(0.08, 60, true)]
	[RequireGodotRuntime]
	public async Task A_correction_keeps_what_only_this_machine_shows_that_the_nearest_tick_run_again_made(
		double firstWhenFallen,
		double secondWhenFallen,
		bool keepsFirst)
	{
		var graph = new ForgeGraph();
		graph.VariableDefinitions.DefineObjectVariable("scene", Cosmetic());
		var show = new InstantiateScene3DNode(InstantiateParentMode.Entity, passOwnership: false);
		show.BindInput(InstantiateSceneNodeBase.SceneInput, "scene");
		graph.AddNode(show);
		After(graph, "first", graph.EntryNode.OutputPorts[EntryNode.OutputPort], show, 0.05, firstWhenFallen);
		After(graph, "second", graph.EntryNode.OutputPorts[EntryNode.OutputPort], show, 0.1, secondWhenFallen);
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(graph);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));
		long corrections = pair.Client.Corrections;

		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D first = Bodies(player).Single();
		await Pair.RunUntil(() => Bodies(player).Count > 1, frames: 60);
		Node3D second = Bodies(player).Except([first]).Single();

		if (!keepsFirst)
		{
			first.Free();
		}

		long longer = pair.Client.Clock.Tick + 2;
		await Pair.RunUntil(() => pair.Client.Clock.Tick >= longer, frames: 60);
		Apply(served, Fallen);
		await Pair.RunUntil(() => pair.Client.Corrections > corrections, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		pair.Client.Corrections.Should().BeGreaterThan(corrections);
		Bodies(player).Should().Equal(keepsFirst ? first : second);
	}

	// The scene lives longer for one who has fallen, as the server's has by the tick of the press. The client hears of
	// it once it has freed the scene, which can have left the session's branch by then.
	[TestCase(false)]
	[TestCase(true)]
	[RequireGodotRuntime]
	public async Task A_correction_makes_again_what_only_this_machine_shows_that_its_node_freed_too_early(bool leaves)
	{
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(lifetime: 0.05);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));
		long corrections = pair.Client.Corrections;

		await Press("skill_1", () => Bodies(player).Count == 2);
		List<Node3D> shown = Bodies(player);

		if (leaves)
		{
			foreach (Node3D scene in shown)
			{
				scene.Reparent(Tree.Root);
			}
		}

		await Pair.RunUntil(() => !shown.TrueForAll(GodotObject.IsInstanceValid), frames: 300);
		shown.RemoveAll(x => !GodotObject.IsInstanceValid(x));
		shown.Should().ContainSingle("the other's lifetime ended");
		Apply(served, Fallen);
		await Pair.RunUntil(() => pair.Client.Corrections > corrections, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		Bodies(player).Except(shown).Should().ContainSingle();
		shown.Single().Free();
	}

	// A graph frees what it shows later for one who has fallen, as the server's has by the tick of the press. The
	// client hears of it once it has freed the scene, which a level history doesn't keep either.
	[TestCase(false)]
	[TestCase(true)]
	[RequireGodotRuntime]
	public async Task A_correction_makes_again_what_only_this_machine_shows_that_its_graph_freed_too_early(
		bool hasHistory)
	{
		var graph = new ForgeGraph();
		graph.VariableDefinitions.DefineObjectVariable("scene", Cosmetic(isEntity: hasHistory));
		graph.VariableDefinitions.DefineObjectVariable<Node?>("instance", null);
		var show = new InstantiateScene3DNode(InstantiateParentMode.Entity, passOwnership: false);
		show.BindInput(InstantiateSceneNodeBase.SceneInput, "scene");
		show.BindOutput(InstantiateSceneNodeBase.InstanceOutput, "instance");
		graph.AddNode(show);
		graph.AddConnection(new Connection(graph.EntryNode.OutputPorts[EntryNode.OutputPort], show.InputPorts[0]));
		var free = new QueueFreeNode();
		free.BindInput(QueueFreeNode.NodeInput, "instance");
		graph.AddNode(free);
		After(graph, "shown for", show.OutputPorts[ActionNode.OutputPort], free, 0.05, whenFallen: 60);
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(graph);
		using var pair = new Pair(manifest, manifest, withPlayer: false);

		if (hasHistory)
		{
			pair.ClientBranch.AddChild(new ForgeWorldHistory());
		}

		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));
		long corrections = pair.Client.Corrections;

		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D shown = Bodies(player).Single();
		await Pair.RunUntil(() => !GodotObject.IsInstanceValid(shown), frames: 60);
		GodotObject.IsInstanceValid(shown).Should().BeFalse("the graph freed it");
		Apply(served, Fallen);
		await Pair.RunUntil(() => pair.Client.Corrections > corrections, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		Bodies(player).Should().ContainSingle();
	}

	// A graph shows a second scene and moves the first under it, both later for one who has fallen, as the server's has
	// by the tick the wait for them begins. The first is made in a tick the correction runs again, in one before those,
	// or longer ago than a correction can reach.
	[TestCase(0.02)]
	[TestCase(0.5)]
	[TestCase(2.5)]
	[RequireGodotRuntime]
	public async Task A_correction_keeps_what_only_this_machine_shows_that_a_graph_moved_under_what_it_frees(
		double seconds)
	{
		var graph = new ForgeGraph();
		graph.VariableDefinitions.DefineObjectVariable("scene", Cosmetic());
		graph.VariableDefinitions.DefineObjectVariable("holder scene", Cosmetic(isOther: true));
		graph.VariableDefinitions.DefineObjectVariable<Node?>("instance", null);
		graph.VariableDefinitions.DefineObjectVariable<Node?>("holder", null);
		InstantiateScene3DNode show = Instantiate("scene", "instance");
		InstantiateScene3DNode hold = Instantiate("holder scene", "holder");
		var move = new ReparentNode();
		move.BindInput(ReparentNode.NodeInput, "instance");
		move.BindInput(ReparentNode.NewParentInput, "holder");
		graph.AddNode(move);
		graph.AddConnection(new Connection(graph.EntryNode.OutputPorts[EntryNode.OutputPort], show.InputPorts[0]));
		var wait = new TimerNode();
		graph.VariableDefinitions.DefineVariable("wait", seconds);
		wait.BindInput(TimerNode.DurationInput, "wait");
		graph.AddNode(wait);
		graph.AddConnection(new Connection(show.OutputPorts[ActionNode.OutputPort], wait.InputPorts[0]));
		After(graph, "alone for", wait.OutputPorts[TimerNode.OnTimerEndPort], hold, 0.05, whenFallen: 60);
		graph.AddConnection(new Connection(hold.OutputPorts[ActionNode.OutputPort], move.InputPorts[0]));
		(ForgeNetworkManifest manifest, ForgeAbilityData ability) = Showing(graph);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));

		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D shown = Bodies(player).Single();
		await Pair.RunUntil(() => shown.GetParent() != player.GetParent(), frames: 1200);
		Node holder = shown.GetParent();
		holder.HasMeta("other").Should().BeTrue("the graph moved it");
		Apply(served, Fallen);
		await Pair.RunUntil(() => !GodotObject.IsInstanceValid(holder), frames: 300);

		GodotObject.IsInstanceValid(holder).Should().BeFalse("the correction doesn't make it");
		Bodies(player).Should().Equal(shown);

		InstantiateScene3DNode Instantiate(string scene, string output)
		{
			var node = new InstantiateScene3DNode(InstantiateParentMode.Entity, passOwnership: false);
			node.BindInput(InstantiateSceneNodeBase.SceneInput, scene);
			node.BindOutput(InstantiateSceneNodeBase.InstanceOutput, output);
			graph.AddNode(node);
			return node;
		}
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_level_history_leaves_out_every_entity_in_what_only_this_machine_shows()
	{
		ForgeNetworkManifest manifest = EffectsManifest();
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		pair.ClientBranch.AddChild(new ForgeWorldHistory());
		await pair.Connect();
		(_, ForgeEntity player) = await JoinShooter(pair, Cosmetic(isEntity: true), blockedBy: null);

		await Press("skill_1", () => Bodies(player).Count > 0);
		Node3D shown = Bodies(player).Single();
		var part = new Node3D();
		var added = new ForgeEntity();
		part.AddChild(added);
		shown.AddChild(part);

		shown.GetChildren().OfType<ForgeEntity>().Single().WorldHistory.Should().BeNull();
		added.WorldHistory.Should().BeNull("it was added to the scene later");
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_correction_tells_a_mover_of_the_games_own_how_far_it_moved_the_body()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body), withPlayer: false);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, _ => { });
		var mover = new EasingMover(player.Mover!);
		player.Mover = mover;

		served.GetParent<Node3D>().Position += new Vector3(3, 0, -1);
		await Pair.RunUntil(() => mover.Moved.Count > 0, frames: 300);

		mover.Moved.Should().ContainSingle("the server put the body somewhere else once");
		mover.Moved[0].X.Should().BeApproximately(-3f, 0.01f, "it was shown where it stood before the correction");
		mover.Moved[0].Z.Should().BeApproximately(1f, 0.01f);
	}

	[TestCase]
	[RequireGodotRuntime]
	public async Task A_client_keeps_a_clock_of_its_own_and_the_clock_every_entity_runs_on_counts_its_steps()
	{
		using var pair = new Pair(SceneManifest(Body), SceneManifest(Body));
		pair.Client.ClockOverride = null;
		await pair.Connect();

		pair.Client.Clock.Should().NotBeSameAs(ForgeManagers.Instance.Clock);
		int steps = 0;

		void Count()
		{
			steps++;
		}

		long start = ForgeManagers.Instance.Clock.Tick;
		Tree.PhysicsFrame += Count;

		try
		{
			await Pair.RunUntil(() => false, frames: 120);
		}
		finally
		{
			Tree.PhysicsFrame -= Count;
		}

		ForgeManagers.Instance.Clock.Tick.Should().Be(start + steps, "steering the client's clock leaves it alone");
	}

	// The client's player, spawned by the server for its peer, both copies granted an ability that instantiates the
	// scene under the player's body as skill_1 is pressed.
	private static Task<(ForgeEntity Served, ForgeEntity Predicted)> JoinShooter(
		Pair pair,
		PackedScene shot,
		string? blockedBy = null)
	{
		return JoinPlayer(pair, x => Grant(x, shot, blockedBy));
	}

	// Spawns a networked body for the client's peer, granting abilities to the server's copy and to the client's as it
	// gets ready.
	private static async Task<(ForgeEntity Served, ForgeEntity Predicted)> JoinPlayer(
		Pair pair,
		Action<ForgeEntity> grant)
	{
		CharacterBody3D body = ResourceLoader.Load<PackedScene>(Body).Instantiate<CharacterBody3D>();
		ForgeEntity served = body.GetNode<ForgeEntity>("Forge Entity");
		served.NetworkOwner = pair.Client.LocalPeer;

		void OnAdded(Node node)
		{
			if (node is ForgeEntity { IsPredicted: true } added)
			{
				added.Ready += () => grant(added);
			}
		}

		Tree.NodeAdded += OnAdded;

		try
		{
			pair.ServerBranch.AddChild(body);
			grant(served);
			await Pair.RunUntil(() => pair.Client.LocalPlayer is not null, frames: 300);
		}
		finally
		{
			Tree.NodeAdded -= OnAdded;
		}

		pair.Client.LocalPlayer.Should().NotBeNull();
		await Pair.RunUntil(() => false, frames: 30);
		return (served, pair.Client.LocalPlayer);
	}

	// Presses skill_1 on a client whose player has fallen on the server by that tick, and gives what it showed before
	// it heard so.
	private static async Task<(ForgeEntity Player, List<Node3D> Shown)> CorrectShown(
		Pair pair,
		ForgeAbilityData ability)
	{
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, x => Grant(x, ability));
		long corrections = pair.Client.Corrections;

		await Press("skill_1", () => Bodies(player).Count > 0);
		List<Node3D> shown = Bodies(player);
		long longer = pair.Client.Clock.Tick + 5;
		await Pair.RunUntil(() => pair.Client.Clock.Tick >= longer, frames: 60);
		Apply(served, Fallen);
		await Pair.RunUntil(() => pair.Client.Corrections > corrections, frames: 300);
		await Pair.RunUntil(() => false, frames: 30);

		pair.Client.Corrections.Should().BeGreaterThan(corrections);
		return (player, shown);
	}

	// An ability both ends know that shows a scene from an action and another for as long as it runs, after a wind-up
	// that's longer for one who has fallen. The second can have a lifetime, except for one who has fallen, and both can
	// show another scene for one, or show it under another parent.
	private static (ForgeNetworkManifest Manifest, ForgeAbilityData Ability) Showing(
		double lifetime = 0,
		double fallenWindUp = 0.1,
		bool movesParent = false,
		bool swapsScene = false)
	{
		var graph = new ForgeGraph();
		graph.VariableDefinitions.DefineObjectVariable("scene", Cosmetic());
		graph.VariableDefinitions.DefineObjectVariable("other scene", Cosmetic(isOther: true));
		var action = new InstantiateScene3DNode(InstantiateParentMode.Node, passOwnership: false);
		action.BindInput(InstantiateSceneNodeBase.SceneInput, "shown");
		action.BindInput(InstantiateSceneNodeBase.ParentNodeInput, "parent");
		var state = new Scene3DNode(InstantiateParentMode.Node, passOwnership: false);
		state.BindInput(SceneNodeBase.SceneInput, "shown");
		state.BindInput(SceneNodeBase.ParentNodeInput, "parent");

		var windUp = new TimerNode();
		windUp.BindInput(TimerNode.DurationInput, "wind-up");
		state.BindInput(SceneNodeBase.LifetimeInput, "lifetime");
		var hasFallen = new TagQueryResolver(Tag.RequestTag(ForgeManagers.Instance.TagsManager, "state.fallen"));
		graph.VariableDefinitions.DefineObjectProperty("shown", new ConditionalObjectResolver<PackedScene>(
			hasFallen,
			new ObjectVariableResolver<PackedScene>(swapsScene ? "other scene" : "scene"),
			new ObjectVariableResolver<PackedScene>("scene")));
		graph.VariableDefinitions.DefineObjectProperty("parent", new ConditionalObjectResolver<Node>(
			hasFallen,
			new OwnerNodeResolver(isBody: !movesParent),
			new OwnerNodeResolver(isBody: true)));
		graph.VariableDefinitions.DefineProperty("wind-up", new ConditionalResolver(
			hasFallen,
			new VariantResolver(new Variant128(fallenWindUp), typeof(double)),
			new VariantResolver(new Variant128(0.05), typeof(double))));
		graph.VariableDefinitions.DefineProperty("lifetime", new ConditionalResolver(
			hasFallen,
			new VariantResolver(new Variant128(0.0), typeof(double)),
			new VariantResolver(new Variant128(lifetime), typeof(double))));
		graph.AddNode(windUp);
		graph.AddConnection(new Connection(graph.EntryNode.OutputPorts[EntryNode.OutputPort], windUp.InputPorts[0]));

		foreach (ForgeNode node in new ForgeNode[] { action, state })
		{
			graph.AddNode(node);
			graph.AddConnection(new Connection(windUp.OutputPorts[TimerNode.OnTimerEndPort], node.InputPorts[0]));
		}

		return Showing(graph);
	}

	// An ability both ends know that runs the graph as skill_1 is pressed.
	private static (ForgeNetworkManifest Manifest, ForgeAbilityData Ability) Showing(ForgeGraph graph)
	{
		var ability = new ForgeAbilityData
		{
			Name = "Show",
			InputAction = "skill_1",
			AbilityBehavior = new GraphBehavior { Graph = graph },
		};
		ability.TakeOverPath("res://tests/show_for_the_test.tres");
		ForgeNetworkManifest manifest = EffectsManifest();
		manifest.Abilities.Add(ability.ResourcePath);
		return (manifest, ability);
	}

	// Runs a node from a port after a time of its own for one who has fallen.
	private static void After(
		ForgeGraph graph,
		string name,
		OutputPort from,
		ForgeNode node,
		double seconds,
		double whenFallen)
	{
		var timer = new TimerNode();
		timer.BindInput(TimerNode.DurationInput, name);
		graph.VariableDefinitions.DefineProperty(name, new ConditionalResolver(
			new TagQueryResolver(Tag.RequestTag(ForgeManagers.Instance.TagsManager, "state.fallen")),
			new VariantResolver(new Variant128(whenFallen), typeof(double)),
			new VariantResolver(new Variant128(seconds), typeof(double))));
		graph.AddNode(timer);
		graph.AddConnection(new Connection(from, timer.InputPorts[0]));
		graph.AddConnection(new Connection(timer.OutputPorts[TimerNode.OnTimerEndPort], node.InputPorts[0]));
	}

	private static void Grant(ForgeEntity entity, ForgeAbilityData ability)
	{
		entity.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, entity);
	}

	private static void Grant(ForgeEntity entity, PackedScene shot, string? blockedBy)
	{
		var graph = new ForgeGraph();
		graph.VariableDefinitions.DefineObjectVariable("shot", shot);
		var instantiate = new InstantiateScene3DNode(InstantiateParentMode.Entity, passOwnership: false);
		instantiate.BindInput(InstantiateSceneNodeBase.SceneInput, "shot");
		graph.AddNode(instantiate);
		graph.AddConnection(new Connection(
			graph.EntryNode.OutputPorts[EntryNode.OutputPort],
			instantiate.InputPorts[ActionNode.InputPort]));

		TagsManager tags = ForgeManagers.Instance.TagsManager;
		var shoot = new AbilityData(
			"Shoot",
			activationBlockedTags: blockedBy is null ? null : new TagContainer(tags, [Tag.RequestTag(tags, blockedBy)]),
			behaviorFactory: () => new GraphAbilityBehavior(graph),
			inputBinding: AbilityInputBinding.ForAction("skill_1"));
		entity.Abilities.GrantAbilityPermanently(shoot, 1, LevelComparison.None, entity);
	}

	// A predicted GDScript ability on skill_1, aimed by the input, and one that isn't predicted on skill_2.
	private static void GrantScripted(ForgeEntity entity)
	{
		var predicted = (Resource)GD.Load<GDScript>(PredictedScript).New().AsGodotObject();
		var unpredicted = new GDScript
		{
			SourceCode = """
				extends ForgeAbilityScript

				func _on_started(context: ForgeAbilityContext) -> void:
					var owner: ForgeEntity = context.Owner
					owner.set_meta("unpredicted", true)
					context.End()
				""",
		};
		unpredicted.Reload();

		ForgeAbilityData[] abilities =
		[
			new ForgeAbilityData
			{
				Name = "Predicted",
				InputAction = "skill_1",
				InputActivationData = new AimInputActivationData(),
				AbilityBehavior = new GDScriptAbilityBehavior { Behavior = predicted },
			},
			new ForgeAbilityData
			{
				Name = "Unpredicted",
				InputAction = "skill_2",
				AbilityBehavior =
					new GDScriptAbilityBehavior { Behavior = (Resource)unpredicted.New().AsGodotObject() },
			},
		];

		foreach (ForgeAbilityData ability in abilities)
		{
			entity.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, entity);
		}
	}

	private static string[] Log(ForgeEntity entity)
	{
		return
		[
			..
			entity.GetMeta("log", new global::Godot.Collections.Array()).AsGodotArray().Select(x => x.AsString()),
		];
	}

	private static bool Logged(ForgeEntity entity, string entry)
	{
		return Log(entity).Contains(entry);
	}

	// A scene only this machine shows: a bare node, which nothing networks.
	private static PackedScene Cosmetic(bool isOther = false, bool isEntity = false)
	{
		var template = new Node3D { Name = "Shown" };

		if (isEntity)
		{
			var entity = new ForgeEntity { Name = "Forge Entity" };
			template.AddChild(entity);
			entity.Owner = template;
		}

		if (isOther)
		{
			template.SetMeta("other", true);
		}

		var scene = new PackedScene();
		scene.Pack(template);
		template.Free();
		return scene;
	}

	// The instances the player's ability made under its body, but for the ones in limbo.
	private static List<Node3D> Bodies(ForgeEntity player)
	{
		return
		[
			.. player.GetParent().GetChildren().OfType<Node3D>().Where(x => x is not CollisionShape3D && x.Visible),
		];
	}

	// Presses the action as a key would, through an input event the collector latches the press from.
	private static async Task Press(string action, Func<bool> until)
	{
		Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = true });

		try
		{
			await Pair.RunUntil(until, frames: 120);
		}
		finally
		{
			Input.ParseInputEvent(new InputEventAction { Action = action, Pressed = false });
		}
	}

	private static ActiveEffectHandle? Apply(ForgeEntity entity, string effectPath)
	{
		EffectData data = ResourceLoader.Load<ForgeEffectData>(effectPath).GetEffectData();
		return entity.EffectsManager.ApplyEffect(new Effect(data, new EffectOwnership(entity, entity)));
	}

	private static ForgeEntity? Mirrored(Pair pair, ForgeEntity entity)
	{
		return pair.Client.Session?.Mirror?.Find(entity.NetworkId) as ForgeEntity;
	}

	// What a run the server starts for the client's player is activated with on the client.
	private static async Task<object?> DataOfARunTheServerStarts(
		Action<AbilityHandle> activate,
		Action<ForgeNetworkSession>? setUp = null)
	{
		var behavior = new RecordingDataBehavior();
		var ability = new ForgeAbilityData { Name = "Recorded", AbilityBehavior = behavior };
		ability.TakeOverPath("res://tests/recorded_for_the_test.tres");
		ForgeNetworkManifest manifest = SceneManifest(Body);
		manifest.Abilities.Add(ability.ResourcePath);
		using var pair = new Pair(manifest, manifest, withPlayer: false);
		setUp?.Invoke(pair.Server);
		setUp?.Invoke(pair.Client);
		await pair.Connect();
		(ForgeEntity served, ForgeEntity player) = await JoinPlayer(pair, static _ => { });

		activate(served.Abilities.GrantAbilityPermanently(ability.GetAbilityData(), 1, LevelComparison.None, served));
		await Pair.RunUntil(() => behavior.Received.ContainsKey(player), frames: 300);

		behavior.Received.Should().ContainKeys(served, player);
		return behavior.Received[player];
	}

	private static string[] EffectNames(ForgeEntity entity)
	{
		return [.. entity.EffectsManager.GetActiveEffects().Select(x => x.Effect!.EffectData.Name)];
	}

	private static ForgeNetworkManifest EffectsManifest()
	{
		ForgeNetworkManifest manifest = Manifest(Burning, OwnerOnlyCooldown, ServerOnlyGrants, Fallen);
		manifest.Scenes.Add(Uid(Body));
		return manifest;
	}

	// Two networked entities written into one scene instance, as a level holds them.
	private static (Node3D A, Node3D B) PlaceTwoInALevel(Node branch)
	{
		var level = new Node3D { SceneFilePath = "res://tests/level_for_the_test.tscn" };
		var a = new Node3D { Name = "A" };
		var b = new Node3D { Name = "B" };
		a.AddChild(new ForgeEntity { Networked = true });
		b.AddChild(new ForgeEntity { Networked = true });
		level.AddChild(a);
		level.AddChild(b);
		branch.AddChild(level);
		return (a, b);
	}

	// Below the ranges the system sets aside for itself, where a port may not bind: from 32768 on Linux, and from 49152
	// on Windows, which excludes whole blocks of it.
	private static int TestPort()
	{
		return 20000 + (int)(GD.Randi() % 12000);
	}

	private static string Uid(string path)
	{
		return ResourceUid.IdToText(ResourceLoader.GetResourceUid(path));
	}

	private static ForgeNetworkManifest SceneManifest(string scenePath)
	{
		var manifest = new ForgeNetworkManifest();
		manifest.Scenes.Add(Uid(scenePath));
		return manifest;
	}

	private static ForgeNetworkManifest Manifest(params string[] effectPaths)
	{
		var manifest = new ForgeNetworkManifest();

		foreach (string path in effectPaths)
		{
			manifest.Effects.Add(Uid(path));
		}

		return manifest;
	}

	// The body the graph's owner lives on, or the entity's own node.
	private sealed class OwnerNodeResolver(bool isBody) : ObjectResolver<Node>
	{
		public override Node? Resolve(GraphContext graphContext)
		{
			graphContext.TryGetActivationContext(out AbilityBehaviorContext? context);
			var owner = (ForgeEntity)context!.Owner;
			return isBody ? owner.GetParent() : owner;
		}
	}

	// Moves as the body's own mover does, and keeps what each correction moved.
	private sealed class EasingMover(IEntityMover inner) : IEntityMover, ICorrectionReceiver
	{
		public List<System.Numerics.Vector3> Moved { get; } = [];

		public void Move(double fixedDeltaTime)
		{
			inner.Move(fixedDeltaTime);
		}

		public BodyState CaptureState()
		{
			return inner.CaptureState();
		}

		public void RestoreState(in BodyState state)
		{
			inner.RestoreState(state);
		}

		public void EaseCorrection(System.Numerics.Vector3 moved)
		{
			Moved.Add(moved);
		}
	}

	// Moves as the body's own mover does, then runs an action.
	private sealed class LaunchingMover(IEntityMover inner, Action launch) : IEntityMover
	{
		public void Move(double fixedDeltaTime)
		{
			inner.Move(fixedDeltaTime);
			launch();
		}

		public BodyState CaptureState()
		{
			return inner.CaptureState();
		}

		public void RestoreState(in BodyState state)
		{
			inner.RestoreState(state);
		}
	}

	// A server and a client in one tree, each on its own multiplayer branch, on a port of their own.
	private sealed class Pair : IDisposable
	{
		public ForgeNetworkSession Server { get; }

		public ForgeNetworkSession Client { get; }

		public ForgeEntity Player { get; }

		public SimulationClock ClientClock { get; }

		public Node ServerBranch { get; }

		public Node ClientBranch { get; }

		public Pair(ForgeNetworkManifest serverManifest, ForgeNetworkManifest clientManifest, bool withPlayer = true)
		{
			int port = TestPort();
			string suffix = Guid.NewGuid().ToString("N");

			ServerBranch = new Node { Name = $"Server {suffix}" };
			ClientBranch = new Node { Name = $"Client {suffix}" };
			Root.AddChild(ServerBranch);
			Root.AddChild(ClientBranch);
			Tree.SetMultiplayer(new SceneMultiplayer(), ServerBranch.GetPath());
			Tree.SetMultiplayer(new SceneMultiplayer(), ClientBranch.GetPath());

			Player = new ForgeEntity();
			ClientBranch.AddChild(Player);
			Player.Input = new EntityInput(ForgeSettings.GetInputActionSet());

			// Both ends share the process's session clock, on which a client can't run ahead. The server runs on it, as
			// every entity's tick begins at it, and the client keeps a clock of its own that the test holds a few ticks
			// ahead: what a real client's lead looks like from here. A client with a clock of its own doesn't steer:
			// steering would chase the gap between physics time and wall time that a test runner's bursts open up.
			ClientClock = new SimulationClock(
				ForgeManagers.Instance.Clock.TickRate,
				ForgeManagers.Instance.Clock.Tick + Lead);

			Server = new ForgeNetworkSession
			{
				Port = port,
				Manifest = serverManifest,
				MaxClients = 2,
			};

			Client = new ForgeNetworkSession
			{
				Port = port,
				Manifest = clientManifest,
				LocalPlayer = withPlayer ? Player : null,
				SpawnParent = ClientBranch,
				ClockOverride = ClientClock,
			};
			ServerBranch.AddChild(Server);
			ClientBranch.AddChild(Client);
			Tree.PhysicsFrame += OnPhysicsFrame;
		}

		// Lets the game run until the condition holds or the frames run out.
		public static async Task RunUntil(Func<bool> condition, int frames, Action? eachFrame = null)
		{
			for (int frame = 0; frame < frames && !condition(); frame++)
			{
				eachFrame?.Invoke();
				await Root.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
			}
		}

		// Hosts, joins and waits for the handshake.
		public async Task Connect()
		{
			bool connected = false;
			Client.Connected += () => connected = true;
			Server.Host().Should().Be(Error.Ok);
			Client.Join("127.0.0.1").Should().Be(Error.Ok);

			await RunUntil(() => connected, frames: 600);

			connected.Should().BeTrue("the handshake should complete over the local link");
		}

		public string Diagnostics()
		{
			NetworkPeer? peer = Server.Session?.Peers.Count > 0
				? Server.Session.Peers[0]
				: null;

			InputPlayoutBuffer? input = peer?.Input;

			return $"\n[clock {ForgeManagers.Instance.Clock.Tick}, client clock {ClientClock.Tick}, client " +
				$"{Client.State} window newest {Client.Session?.Input.NewestTick} acked " +
				$"{Client.Session?.AckedInputTick} ahead {Client.TicksAhead:0.0} rtt {Client.RoundTripTime * 1000:0} " +
				$"ms; server newest {input?.NewestTick} last taken {input?.LastTakenTick} depth {input?.Depth} " +
				$"received {input?.ReceivedTicks} lost {input?.LostTicks} late {input?.LateTicks} " +
				$"malformed {peer?.MalformedPackets} session malformed {Server.Session?.MalformedPackets} " +
				$"pings {peer?.Pings} heard {peer?.LastHeardAt:0.00}]";
		}

		public void Dispose()
		{
			Tree.PhysicsFrame -= OnPhysicsFrame;
			Client.Leave();
			Server.Leave();
			Tree.SetMultiplayer(null, ServerBranch.GetPath());
			Tree.SetMultiplayer(null, ClientBranch.GetPath());
			ServerBranch.Free();
			ClientBranch.Free();
		}

		// At the start of every physics step, before any node runs it, the client's clock is put the lead ahead of the
		// session clock's tick, the one the step is about to simulate.
		private void OnPhysicsFrame()
		{
			ClientClock.Set(ForgeManagers.Instance.Clock.Tick + Lead);
		}
	}
}
