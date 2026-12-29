// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Gamesmiths.Forge.Abilities;
using Gamesmiths.Forge.Core;
using Gamesmiths.Forge.Effects;
using Gamesmiths.Forge.Godot.Core;
using Gamesmiths.Forge.Godot.Core.Statescript.Providers;
using Gamesmiths.Forge.Godot.Networking;
using Gamesmiths.Forge.Godot.Resources;
using Gamesmiths.Forge.Godot.Scripting;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Networking.Replication;
using Gamesmiths.Forge.Statescript;
using Gamesmiths.Forge.Tags;
using Godot;
using Node = Godot.Node;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector3 = System.Numerics.Vector3;

namespace Gamesmiths.Forge.Godot.Nodes;

/// <summary>
/// What this machine is in a session.
/// </summary>
public enum NetworkMode
{
	/// <summary>
	/// Not in a session: the game runs as a listen server with nobody connected, which is ordinary single player.
	/// </summary>
	Offline = 0,

	/// <summary>
	/// The server, with a player on it.
	/// </summary>
	ListenServer = 1,

	/// <summary>
	/// The server, with nothing to show: no presentation runs.
	/// </summary>
	DedicatedServer = 2,

	/// <summary>
	/// A client of a server elsewhere.
	/// </summary>
	Client = 3,
}

/// <summary>
/// Hosts or joins a networked session over Godot's high-level multiplayer, on ENet, and runs the Forge
/// <see cref="NetworkSession"/> on top of it every physics step: the handshake, the clock, the players' input up to the
/// server, and the world's state down to every client. One per scene that plays online.
/// </summary>
/// <remarks>
/// <para>On a server its physics step runs with the input collectors', before <see cref="ForgeBootstrap"/> begins the
/// entities' ticks: it sends the state the last step left, then hands each client's command to the entities the client
/// owns, so the command is the one their tick reads. On a client it runs after every tick has begun, a world history's
/// included, and before any entity's, so it sends the input frame its tick reads before simulating the tick.</para>
/// <para>The server replicates every <see cref="ForgeEntity.Networked"/> entity under the same multiplayer branch: the
/// ones in the tree as it starts hosting as placed, which every client's level has too, and the ones that enter later
/// as spawned, from their scene, which the network manifest lists. A client binds its placed ones as it joins, makes
/// the spawned ones under <see cref="SpawnParent"/>, and shows them <see cref="InterpolationDelayMs"/> behind the
/// server: their bodies, and everything else the server sent of them at the same moment, so an animation starts as its
/// body moves.</para>
/// <para>A client keeps a clock of its own about a round trip ahead of the server's, from the session's clock sync, so
/// its input arrives before the server needs it. A <see cref="ClockDilation"/> steers it a tick at a time: a physics
/// step simulates two ticks to catch up or none to wait, and the clock jumps only when it's far behind. The clock every
/// other entity on the client runs on, <see cref="ForgeManagers.Clock"/>, counts a tick per physics step meanwhile.
/// </para>
/// <para>A client predicts its own player, the networked entity the server spawns for its peer: the entity is made live
/// rather than a mirror, and the session advances it through each tick the clock simulates, ahead of the server, so it
/// answers this machine's input at once. Each state packet puts it right where the server's word for its tick differs,
/// and its movement component eases what a correction moved. The networked scenes the player's graphs spawn are
/// predicted with it: made as the graph runs, ahead of the server, and bound by the server's spawn as it arrives. One
/// the client freed, or made where the server didn't, waits hidden in limbo until the server's word settles it.</para>
/// <para>The <see cref="LatencyMs"/>, <see cref="JitterMs"/> and <see cref="LossPercent"/> exports condition this
/// machine's outgoing packets, to try the game under a poor link without leaving the desk. A release build ignores
/// them, so what was set for a test never reaches the players.</para>
/// </remarks>
[GlobalClass]
public partial class ForgeNetworkSession : Node
{
	/// <summary>
	/// The group every <see cref="ForgeNetworkSession"/> joins, so the overlay can find one.
	/// </summary>
	public const string Group = "forge_network_session";

	private const int DefaultPort = 7777;

	// A server hands commands to entities before their ticks begin, with the input collectors; a client sends after
	// every tick has begun, a world history's at int.MinValue + 2 included.
	private const int ServerPriority = int.MinValue;
	private const int ClientPriority = int.MinValue + 3;

	private static readonly List<ForgeNetworkSession> _active = [];

	private readonly Dictionary<ForgeEntity, Node> _spawnedRoots = [];
	private readonly Dictionary<CosmeticKey, Cosmetic> _cosmetics = [];
	private readonly Dictionary<IForgeEntity, LimboState> _limbo = [];
	private readonly Dictionary<string, EffectContextCodec> _effectContexts = [];
	private readonly Dictionary<string, Type> _effectContextTypes = [];
	private readonly Dictionary<string, ActivationDataCodec> _activationData = [];
	private readonly Dictionary<string, Type> _activationDataTypes = [];
	private readonly List<Tag> _queuedInputEvents = [];
	private readonly ReplicationHost _host;
	private readonly ClockDilation _dilation = new();
	private readonly Dictionary<IForgeEntity, BodyState> _shownBefore = [];
	private readonly LagCompensationProxies _proxies = new();
	private readonly List<RewoundBody> _rewound = [];
	private readonly Dictionary<ForgeEntity, long> _firstCompensatedTicks = [];
	private GodotTransport? _transport;
	private ConditionedTransport? _conditioned;
	private InterpolationClock? _shown;
	private bool _compensating;
	private TagContainer? _inputEvents;
	private double _shownDelayTicks;
	private double _lastStatsAt;
	private long _lastBytesSent;
	private long _lastBytesReceived;
	private bool _exiting;

	/// <summary>
	/// Raised on the server when a client joins, after its handshake.
	/// </summary>
	/// <param name="peerId">The client's peer id.</param>
	[Signal]
	public delegate void PeerJoinedEventHandler(long peerId);

	/// <summary>
	/// Raised on the server when a client that had joined leaves.
	/// </summary>
	/// <param name="peerId">The client's peer id.</param>
	[Signal]
	public delegate void PeerLeftEventHandler(long peerId);

	/// <summary>
	/// Raised on a client when the server accepts it.
	/// </summary>
	[Signal]
	public delegate void ConnectedEventHandler();

	/// <summary>
	/// Raised on a client when the server refuses it, with the <see cref="Forge.Networking.Messages.RefusalReason"/>.
	/// </summary>
	/// <param name="reason">Why, as a <see cref="Forge.Networking.Messages.RefusalReason"/>.</param>
	[Signal]
	public delegate void RefusedEventHandler(int reason);

	/// <summary>
	/// Raised on a client when its connection ends, by either side, unless the session node is leaving the tree. The
	/// placed entities it bound can't simulate again (see <see cref="Join"/>), so a game reloads its level here.
	/// </summary>
	[Signal]
	public delegate void DisconnectedEventHandler();

	/// <summary>
	/// Raised when <see cref="LocalPlayer"/> changes: when the entity this machine's player owns is spawned, on the
	/// server or as a client's mirror, and when it goes.
	/// </summary>
	/// <param name="player">The <see cref="ForgeEntity"/>, or <see langword="null"/>.</param>
	[Signal]
	public delegate void LocalPlayerChangedEventHandler(Node? player);

	/// <summary>
	/// Raised on the server every physics step for every joined client, with the command the tick runs for it and how
	/// it arrived, after the command was handed to the entities the client owns.
	/// </summary>
	public event Action<NetworkPeer, InputCommand, InputDelivery>? InputTaken;

	/// <summary>
	/// Gets a value indicating whether the game was started with <c>-- --dedicated</c>, asking for a dedicated server.
	/// The game decides what to do with it, usually <see cref="Host"/> with <c>dedicated</c> set.
	/// </summary>
	public static bool DedicatedRequested =>
		Array.Exists(OS.GetCmdlineUserArgs(), x => string.Equals(x, "--dedicated", StringComparison.Ordinal));

	/// <summary>
	/// Gets or sets the port to host on or join.
	/// </summary>
	[Export]
	public int Port { get; set; } = DefaultPort;

	/// <summary>
	/// Gets or sets how many clients a server accepts, or 0 for as many as ENet allows.
	/// </summary>
	[Export]
	public int MaxClients { get; set; } = 4;

	/// <summary>
	/// Gets or sets the asset manifest both ends build their registry from. Left empty, the project's
	/// (<see cref="ForgeSettings.NetworkManifestSetting"/>) is used.
	/// </summary>
	[Export]
	public ForgeNetworkManifest? Manifest { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the data GDScript applies effects and activates abilities with travels
	/// to clients, as C# data does once it's registered with <see cref="RegisterEffectContext"/> or
	/// <see cref="RegisterActivationData"/>. Set it alike on both ends. Data of the same types from C# travels too. A
	/// type C# registers itself keeps its own registration.
	/// </summary>
	[Export]
	public bool ReplicateScriptContextData { get; set; }

	/// <summary>
	/// Gets or sets the tags a player may raise as input events with <see cref="RaiseInputEvent"/>, children included.
	/// The server raises only these from what a client sends, so a client can't trigger an ability meant for a server
	/// event. Set it alike on both ends. Left empty on the server alone, the server raises none, and
	/// <see cref="InputTaken"/> is the place to raise them.
	/// </summary>
	[Export]
	public ForgeTagContainer? InputEventTags { get; set; }

	/// <summary>
	/// Gets or sets the entity this machine's player controls, whose input a client sends up each tick. The session
	/// sets it to the networked entity with an input that this machine's peer owns, as it's spawned, and clears it on
	/// leaving.
	/// </summary>
	[Export]
	public ForgeEntity? LocalPlayer
	{
		get;
		set
		{
			if (field != value)
			{
				_queuedInputEvents.Clear();
			}

			field = value;
		}
	}

	/// <summary>
	/// Gets or sets the node a client adds the entities the server spawns to. Left empty, the current scene.
	/// </summary>
	[Export]
	public Node? SpawnParent { get; set; }

	/// <summary>
	/// Gets or sets how far from every entity a client owns another entity can be and still reach that client, in
	/// units, or 0 for every entity everywhere. Read as the server starts hosting.
	/// </summary>
	[Export(PropertyHint.Range, "0,1000,0.5,or_greater")]
	public float RelevancyRadius { get; set; }

	/// <summary>
	/// Gets or sets how often the server sends each client the world: every tick, every second or every fourth. At a
	/// 64 Hz tick, that's 64, 32 or 16 sends a second. Read as the server starts hosting.
	/// </summary>
	[Export]
	public NetworkSendRate SendRate { get; set; } = NetworkSendRate.EverySecondTick;

	/// <summary>
	/// Gets or sets how a client picks how far behind the newest state it holds it shows the server's entities: a
	/// fixed <see cref="InterpolationDelayMs"/>, or adapted to how the state packets arrive, between
	/// <see cref="AdaptiveDelayMinMs"/> and <see cref="AdaptiveDelayMaxMs"/>.
	/// </summary>
	[ExportGroup("Interpolation")]
	[Export]
	public InterpolationDelayMode InterpolationMode { get; set; }

	/// <summary>
	/// Gets or sets how far behind the newest state it holds a client shows the server's entities, in milliseconds,
	/// so it has the states on either side of the moment it shows, when <see cref="InterpolationMode"/> is Fixed, and
	/// until an adaptive one has measured the link. The newest state is itself about half a round trip behind the
	/// server. Everything else the server sent of them waits to be shown at the same moment. The default, 70, is a
	/// little over two sends at 32 a second.
	/// </summary>
	[Export(PropertyHint.Range, "0,500,1")]
	public int InterpolationDelayMs { get; set; } = 70;

	/// <summary>
	/// Gets or sets the shortest an adaptive interpolation delay gets, in milliseconds. One send interval is the
	/// shortest whatever this says. Read as the client joins.
	/// </summary>
	[Export(PropertyHint.Range, "0,500,1")]
	public int AdaptiveDelayMinMs { get; set; }

	/// <summary>
	/// Gets or sets the longest an adaptive interpolation delay gets, in milliseconds. Read as the client joins.
	/// </summary>
	[Export(PropertyHint.Range, "0,1000,1")]
	public int AdaptiveDelayMaxMs { get; set; } = 250;

	/// <summary>
	/// Gets or sets how far apart two states the server sent of a body may be, in units, for a client to ease between
	/// them: one further, as a respawn makes, shows the body where it went at once. At 0, every move shows at once.
	/// </summary>
	[Export(PropertyHint.Range, "0,10,0.1,or_greater")]
	public float InterpolationSnapDistance { get; set; } = 2f;

	/// <summary>
	/// Gets or sets how far back the server tests a client's shots, in milliseconds: a client shown the world further
	/// behind is compensated this far and leads the rest. Read as the server starts hosting.
	/// </summary>
	[ExportGroup("Lag Compensation")]
	[Export(PropertyHint.Range, "0,1000,1")]
	public int MaxRewindMs { get; set; } = 500;

	/// <summary>
	/// Gets or sets how many ticks beyond a round trip a client runs ahead of the server, to absorb jitter.
	/// </summary>
	[Export]
	public int LeadMarginTicks { get; set; } = 2;

	/// <summary>
	/// Gets or sets how far a client's clock may drift from its target, in ticks, before it's steered toward it.
	/// </summary>
	[Export]
	public int LeadToleranceTicks { get; set; } = 1;

	/// <summary>
	/// Gets or sets how many steps a body's position is rounded to in a unit as it travels: 1000 is a thousandth of a
	/// unit. Fewer steps cost fewer bytes and show bodies less exactly. Read as the session hosts or joins, and a
	/// client whose body precision differs from the server's is refused.
	/// </summary>
	[ExportGroup("Body Precision")]
	[Export(PropertyHint.Range, "1,100000,1")]
	public int BodyPositionSteps { get; set; } = BodyPrecision.Default.PositionSteps;

	/// <summary>
	/// Gets or sets how many steps a body's velocity is rounded to in a unit per second as it travels.
	/// </summary>
	[Export(PropertyHint.Range, "1,100000,1")]
	public int BodyVelocitySteps { get; set; } = BodyPrecision.Default.VelocitySteps;

	/// <summary>
	/// Gets or sets how many bits each of the three components a body's rotation travels as takes.
	/// </summary>
	[Export(PropertyHint.Range, "2,16,1")]
	public int BodyRotationBits { get; set; } = BodyPrecision.Default.RotationBits;

	/// <summary>
	/// Gets or sets the latency the conditioner adds to this machine's outgoing packets, one way, in milliseconds.
	/// </summary>
	[ExportGroup("Network Conditioner")]
	[Export(PropertyHint.Range, "0,1000,1")]
	public int LatencyMs { get; set; }

	/// <summary>
	/// Gets or sets how much the added latency varies, in milliseconds.
	/// </summary>
	[Export(PropertyHint.Range, "0,500,1")]
	public int JitterMs { get; set; }

	/// <summary>
	/// Gets or sets the share of this machine's outgoing unreliable packets the conditioner loses, in percent.
	/// </summary>
	[Export(PropertyHint.Range, "0,100,0.5")]
	public float LossPercent { get; set; }

	/// <summary>
	/// Gets what this machine is in the session.
	/// </summary>
	public NetworkMode Mode { get; private set; }

	/// <summary>
	/// Gets the Forge session, while hosting or joined.
	/// </summary>
	public NetworkSession? Session { get; private set; }

	/// <summary>
	/// Gets the session clock: a client's own, which runs ahead of the server's, or the clock every entity runs on.
	/// </summary>
	[AllowNull]
	public SimulationClock Clock { get => ClockOverride ?? field ?? ForgeManagers.Instance.Clock; private set; }

	/// <summary>
	/// Gets a value indicating whether this machine is the server, listen or dedicated.
	/// </summary>
	public bool IsServer => Mode is NetworkMode.ListenServer or NetworkMode.DedicatedServer;

	/// <summary>
	/// Gets this machine's multiplayer peer id in the session: 1 on the server, 0 offline.
	/// </summary>
	public int LocalPeer => Session?.LocalPeer.Value ?? 0;

	/// <summary>
	/// Gets where a client stands with the server; <see cref="SessionState.Ready"/> on a server.
	/// </summary>
	public SessionState State => Session?.State ?? SessionState.Disconnected;

	/// <summary>
	/// Gets a client's round trip to the server, in seconds, or zero.
	/// </summary>
	public double RoundTripTime => Session?.ClockSync.RoundTripTime ?? 0;

	/// <summary>
	/// Gets how far behind the newest state it holds a client shows the server's entities now, in milliseconds: the
	/// fixed delay, or the adaptive one as it stands. 0 on a server.
	/// </summary>
	public double CurrentInterpolationDelayMs => _shownDelayTicks * Clock.FixedDeltaTime * 1000;

	/// <summary>
	/// Gets a client's estimate of the server's tick right now, or the clock's tick on a server.
	/// </summary>
	public double ServerTick => IsServer || Session is null ? Clock.Tick : Session.ClockSync.EstimateServerTick(Now());

	/// <summary>
	/// Gets how many ticks a client's clock runs ahead of its estimate of the server's.
	/// </summary>
	public double TicksAhead => IsServer || Session?.ClockSync.HasEstimate != true ? 0 : Clock.Tick - ServerTick;

	/// <summary>
	/// Gets how many of a client's input ticks the server held ahead of the one it last ran, as of the last pong.
	/// </summary>
	public int ServerInputDepth => Session?.ServerInputDepth ?? 0;

	/// <summary>
	/// Gets how many unreliable packets the conditioner has lost on this machine.
	/// </summary>
	public long PacketsLost => _conditioned?.LostPackets ?? 0;

	/// <summary>
	/// Gets how many state packets agreed with what a client predicted of its player.
	/// </summary>
	public long Confirmations => Session?.Mirror?.Confirmations ?? 0;

	/// <summary>
	/// Gets how many times a state packet put a client's player right.
	/// </summary>
	public long Corrections => Session?.Mirror?.Corrections ?? 0;

	/// <summary>
	/// Gets how many ticks the last correction rolled back and ran again.
	/// </summary>
	public int LastCorrectionTicks => Session?.Mirror?.LastCorrectionTicks ?? 0;

	/// <summary>
	/// Gets the bytes sent per second over the last second, payloads only.
	/// </summary>
	public double BytesSentPerSecond { get; private set; }

	/// <summary>
	/// Gets the bytes received per second over the last second, payloads only.
	/// </summary>
	public double BytesReceivedPerSecond { get; private set; }

	// A clock for this node to read instead of the session clock, for tests that run a server and a client in one
	// process: on one clock a client can never run ahead of the server. Set before hosting or joining. A node with one
	// doesn't steer the session clock either, which the same clock also stands in the way of.
	internal SimulationClock? ClockOverride { get; set; }

	// Whether the conditioner works, which it only does in a debug build. Tests set it, since they always run in one.
	internal bool HasConditioner { get; set; } = OS.IsDebugBuild();

	/// <summary>
	/// Initializes a new instance of the <see cref="ForgeNetworkSession"/> class.
	/// </summary>
	public ForgeNetworkSession()
	{
		ProcessPhysicsPriority = ClientPriority;

		// Bodies are placed before anything reads them in the frame, a camera following the player among them.
		ProcessPriority = int.MinValue;
		ProcessMode = ProcessModeEnum.Always;
		_host = new ReplicationHost(this);
	}

	/// <summary>
	/// Finds the session a node plays in: the one hosting or joined in the node's multiplayer branch.
	/// </summary>
	/// <param name="node">A node in the tree.</param>
	/// <returns>The session, or <see langword="null"/> offline.</returns>
	public static ForgeNetworkSession? Of(Node node)
	{
		if (_active.Count == 0 || !node.IsInsideTree())
		{
			return null;
		}

		MultiplayerApi multiplayer = node.Multiplayer;

		foreach (ForgeNetworkSession session in _active)
		{
			if (session.Multiplayer == multiplayer)
			{
				return session;
			}
		}

		return null;
	}

	/// <summary>
	/// Says how the custom data of a type that effects are applied with travels, so a client's copy of the effect holds
	/// it too. Both ends register the same ones, before hosting or joining. A client with other keys is refused, and
	/// only the keys are compared.
	/// </summary>
	/// <typeparam name="TData">The type effects are applied with.</typeparam>
	/// <param name="key">What it's known by on both ends. Keys starting with <c>forge.script.</c> are the
	/// plugin's own.</param>
	/// <param name="write">Writes the data.</param>
	/// <param name="read">Reads the data, following the same sequence of calls as <paramref name="write"/>.</param>
	/// <exception cref="ArgumentException">Thrown when <paramref name="key"/> starts with the plugin's reserved
	/// prefix.</exception>
	public void RegisterEffectContext<TData>(string key, Action<BitWriter, TData> write, Func<BitReader, TData> read)
	{
		if (key.StartsWith(ScriptContextCodecs.KeyPrefix, StringComparison.Ordinal))
		{
			throw new ArgumentException(
				$"Forge: the effect context key '{key}' can't start with '{ScriptContextCodecs.KeyPrefix}', which is " +
				"the plugin's own.",
				nameof(key));
		}

		if (Session is not null)
		{
			GD.PushWarning(
				$"Forge: {Name} is in a session already, so the effect context '{key}' only counts from the next " +
				"one. Register it before hosting or joining.");
		}

		_effectContexts[key] = EffectContextCodec.For(write, read);
		_effectContextTypes[key] = typeof(TData);
	}

	/// <summary>
	/// Says how the data of a type that abilities are activated with travels, so a run the server starts for a player's
	/// entity reaches that player's client with it. Both ends register the same ones, before hosting or joining. A
	/// client with other keys is refused, and only the keys are compared. <see cref="AimActivationData"/> and
	/// <see cref="AimActivationData2D"/> travel without it, unless they're registered here.
	/// </summary>
	/// <typeparam name="TData">The type abilities are activated with.</typeparam>
	/// <param name="key">What it's known by on both ends. Keys starting with <c>forge.</c> are the plugin's
	/// own.</param>
	/// <param name="write">Writes the data.</param>
	/// <param name="read">Reads the data, following the same sequence of calls as <paramref name="write"/>.</param>
	/// <exception cref="ArgumentException">Thrown when <paramref name="key"/> starts with the plugin's reserved
	/// prefix.</exception>
	public void RegisterActivationData<TData>(string key, Action<BitWriter, TData> write, Func<BitReader, TData> read)
	{
		if (key.StartsWith("forge.", StringComparison.Ordinal))
		{
			throw new ArgumentException(
				$"Forge: the activation data key '{key}' can't start with 'forge.', which is the plugin's own.",
				nameof(key));
		}

		if (Session is not null)
		{
			GD.PushWarning(
				$"Forge: {Name} is in a session already, so the activation data '{key}' only counts from the next " +
				"one. Register it before hosting or joining.");
		}

		_activationData[key] = ActivationDataCodec.For(write, read);
		_activationDataTypes[key] = typeof(TData);
	}

	/// <summary>
	/// Raises an input event of this machine's player, such as a menu choice: an event with the tag and the player as
	/// source and target, which abilities triggered by the tag activate from, raised in the input stage of the player's
	/// next tick. In a session, everything else the player owns that has an input raises it too, with itself as source
	/// and target. A client sends it with that tick's input and predicts it, so the ability starts in the same tick on
	/// both ends, and a correction that runs the tick again raises it again. The server, and a game offline, raise it
	/// in <see cref="LocalPlayer"/>'s next tick. A tag that isn't under <see cref="InputEventTags"/> is not raised, nor
	/// is an event with no player to raise it: it doesn't wait for the next one.
	/// </summary>
	/// <param name="tag">The event's tag.</param>
	public void RaiseInputEvent(string tag)
	{
		TagsManager tagsManager = ForgeManagers.Instance.TagsManager;
		var eventTag = Tag.RequestTag(tagsManager, tag);

		if ((_inputEvents ?? InputEventTags?.GetTagContainer()) is not TagContainer allowed
			|| !eventTag.MatchesAny(allowed))
		{
			GD.PushWarning($"Forge: {Name} didn't raise the input event '{tag}': it isn't under Input Event Tags.");
			return;
		}

		if (Mode == NetworkMode.Client)
		{
			_queuedInputEvents.Add(eventTag);
			return;
		}

		SubmitEvent(eventTag);
	}

	/// <summary>
	/// Hosts a session on <see cref="Port"/>.
	/// </summary>
	/// <param name="dedicated">Whether this machine shows nothing, so the presentation passes are skipped.</param>
	/// <returns><see cref="Error.Ok"/>, or why the server couldn't be created.</returns>
	public Error Host(bool dedicated = false)
	{
		Leave();

		Error error = GodotTransport.CreateServerPeer(Port, MaxClients, out ENetMultiplayerPeer peer);

		if (error != Error.Ok)
		{
			GD.PushError($"Forge: {Name} couldn't host on port {Port}: {error}.");
			return error;
		}

		SceneMultiplayer multiplayer = SceneMultiplayerOf(this);
		multiplayer.MultiplayerPeer = peer;
		_transport = new GodotTransport(multiplayer, isServer: true);
		ulong seed = ((ulong)GD.Randi() << 32) | GD.Randi();
		Session = new NetworkSession(
			Conditioned(_transport),
			Clock,
			BuildRegistry(),
			ForgeManagers.Instance.TagsManager,
			ForgeSettings.GetInputActionSet(),
			seed,
			MaxClients)
		{
			BodyPrecision = new BodyPrecision(BodyPositionSteps, BodyVelocitySteps, BodyRotationBits),
		};
		Session.PeerJoined += OnPeerJoined;
		Session.PeerLeft += OnPeerLeft;
		Session.InputTaken += OnInputTaken;
		Session.Replication!.BodySource = CaptureBody;
		_inputEvents = InputEventTags?.GetTagContainer();
		Session.Replication.DefaultEffectVisibility = ForgeSettings.DefaultEffectVisibility;
		Session.Replication.LagCompensation.MaxRewindSeconds = MaxRewindMs / 1000.0;
		Session.Replication.SendInterval = (int)SendRate;
		Session.Replication.EffectNotListed += OnEffectNotListed;
		Session.Replication.AbilityNotListed += OnAbilityNotListed;

		if (RelevancyRadius > 0)
		{
			Session.Replication.Relevancy = new DistanceRelevancy(RelevancyRadius);
		}

		ProcessPhysicsPriority = ServerPriority;
		Mode = dedicated ? NetworkMode.DedicatedServer : NetworkMode.ListenServer;
		ForgeManagers.Instance.HasViewer = !dedicated;
		_active.Add(this);

		List<ForgeEntity> placed = PlacedEntities();

		for (int i = 0; i < placed.Count; i++)
		{
			if (placed[i].IsMirror)
			{
				GD.PushWarning(
					$"Forge: {placed[i].GetPath()} was a client's mirror and can't simulate again, so it won't on " +
					"this server. Reload the level after a client session before hosting.");
			}

			placed[i].NetworkId = new NetworkEntityId((uint)i + 1);
			placed[i].SeedFor(Session.SessionSeed);
			Register(placed[i], -1);
		}

		return Error.Ok;
	}

	/// <summary>
	/// Joins a session at an address, on <see cref="Port"/>. The level's placed networked entities become mirrors right
	/// away, for good: what they ran is torn down, even if the connection then fails.
	/// </summary>
	/// <param name="address">The server's address.</param>
	/// <returns><see cref="Error.Ok"/>, or why the client couldn't be created. Whether the connection and the
	/// handshake succeed comes later, through <see cref="Connected"/>, <see cref="Refused"/> or
	/// <see cref="Disconnected"/>.</returns>
	public Error Join(string address)
	{
		Leave();

		Error error = GodotTransport.CreateClientPeer(address, Port, out ENetMultiplayerPeer peer);

		if (error != Error.Ok)
		{
			GD.PushError($"Forge: {Name} couldn't connect to {address}:{Port}: {error}.");
			return error;
		}

		SceneMultiplayer multiplayer = SceneMultiplayerOf(this);
		multiplayer.MultiplayerPeer = peer;
		_transport = new GodotTransport(multiplayer, isServer: false);
		Clock = new SimulationClock(ForgeManagers.Instance.Clock.TickRate);
		Session = new NetworkSession(
			Conditioned(_transport),
			Clock,
			BuildRegistry(),
			ForgeManagers.Instance.TagsManager,
			ForgeSettings.GetInputActionSet())
		{
			BodyPrecision = new BodyPrecision(BodyPositionSteps, BodyVelocitySteps, BodyRotationBits),
		};
		Session.Mirror!.Host = _host;
		Session.Mirror.HoldsUntilShown = true;
		Session.Mirror.DefaultEffectVisibility = ForgeSettings.DefaultEffectVisibility;
		Session.Mirror.PredictCuesOnOthers = ForgeSettings.PredictCuesOnOthers;
		Session.Mirror.InterpolationDelay.MinSeconds = AdaptiveDelayMinMs / 1000.0;
		Session.Mirror.InterpolationDelay.MaxSeconds = AdaptiveDelayMaxMs / 1000.0;
		Session.Mirror.Spawned += OnMirrorSpawned;
		Session.Mirror.Corrected += OnCorrected;
		Session.Mirror.Replayed += OnReplayed;
		_inputEvents = InputEventTags?.GetTagContainer();
		Session.Mirror.EnteredLimbo += OnEnteredLimbo;
		Session.Mirror.LeftLimbo += OnLeftLimbo;
		_shown = new InterpolationClock(Clock);
		ProcessPhysicsPriority = ClientPriority;
		Mode = NetworkMode.Client;
		_active.Add(this);

		// Bound before the session is ready, so the first state the server sends of them finds them.
		List<ForgeEntity> placed = PlacedEntities();

		for (int i = 0; i < placed.Count; i++)
		{
			ForgeEntity entity = placed[i];
			entity.NetworkId = new NetworkEntityId((uint)i + 1);
			entity.IsMirror = true;
			entity.WorldHistory?.Leave(entity);
			entity.Replicator = this;
			Session.Mirror.BindPlaced(entity);
			ShowOnFrames(entity);
		}

		return Error.Ok;
	}

	/// <summary>
	/// Leaves the session: a client disconnects, a server disconnects everyone and stops listening. Offline after.
	/// </summary>
	public void Leave()
	{
		if (Session is null)
		{
			return;
		}

		Session.PeerJoined -= OnPeerJoined;
		Session.PeerLeft -= OnPeerLeft;
		Session.InputTaken -= OnInputTaken;
		_active.Remove(this);

		// The entities the server spawned go; the placed ones stay as the server last had them.
		if (Session.Mirror is ReplicationClient mirror)
		{
			mirror.Spawned -= OnMirrorSpawned;
			mirror.Corrected -= OnCorrected;
			mirror.Replayed -= OnReplayed;
			mirror.Clear();
			mirror.EnteredLimbo -= OnEnteredLimbo;
			mirror.LeftLimbo -= OnLeftLimbo;
		}

		EndLagCompensation();
		_proxies.Clear();
		Session.Disconnect();
		_transport?.Dispose();

		SceneMultiplayer multiplayer = SceneMultiplayerOf(this);
		multiplayer.MultiplayerPeer?.Close();
		multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();

		bool wasClient = Mode == NetworkMode.Client;
		Session = null;
		_transport = null;
		_conditioned = null;
		_shown = null;
		Clock = null;
		_cosmetics.Clear();
		_firstCompensatedTicks.Clear();
		_queuedInputEvents.Clear();
		_inputEvents = null;
		_limbo.Clear();
		_lastStatsAt = 0;
		_lastBytesSent = 0;
		_lastBytesReceived = 0;
		BytesSentPerSecond = 0;
		BytesReceivedPerSecond = 0;
		Mode = NetworkMode.Offline;
		ForgeManagers.Instance.HasViewer = true;

		if (LocalPlayer is not null)
		{
			SetLocalPlayer(null);
		}

		if (wasClient && !_exiting)
		{
			EmitSignal(SignalName.Disconnected);
		}
	}

	/// <summary>
	/// On the server, puts the bodies of every entity a client's player doesn't own where that client was shown them,
	/// a moment behind, so a hit tested now is tested against the world the player saw: lag compensation. A query, a
	/// sweep or a Move Body run until <see cref="EndLagCompensation"/> meets them there, and an effect applied to them
	/// counts its <see cref="EffectLagCompensation.Rewound"/> effects as they were then. A hit on one reports the
	/// entity's own body. Nothing happens for the server's own player, which is shown the world as it is, or on a
	/// client.
	/// </summary>
	/// <param name="peer">The multiplayer peer whose player's action it is.</param>
	/// <param name="remaining">How much of the compensation applies, from 0 to 1, as it fades out over a lasting
	/// action.</param>
	/// <returns><see langword="true"/> if the bodies were put back, and <see cref="EndLagCompensation"/> must follow;
	/// <see langword="false"/> if nothing changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a compensation is in place already.</exception>
	public bool BeginLagCompensation(int peer, double remaining = 1)
	{
		return BeginLagCompensation(peer, Clock.Tick, remaining);
	}

	/// <summary>
	/// Puts the bodies <see cref="BeginLagCompensation(int, double)"/> put back where they are. Does nothing when none
	/// were.
	/// </summary>
	public void EndLagCompensation()
	{
		if (!_compensating)
		{
			return;
		}

		_compensating = false;
		_proxies.Restore();
		Session?.Replication?.LagCompensation.End();
	}

	/// <inheritdoc/>
	public override void _Ready()
	{
		base._Ready();
		AddToGroup(Group);
	}

	/// <inheritdoc/>
	public override void _ExitTree()
	{
		base._ExitTree();
		_exiting = true;
		Leave();
		_exiting = false;
	}

	/// <inheritdoc/>
	public override void _Process(double delta)
	{
		base._Process(delta);

		if (Mode != NetworkMode.Client || Session?.State != SessionState.Ready)
		{
			return;
		}

		// The newest state a client holds is about half a round trip older than the server's tick now, so the server's
		// entities are shown the delay behind that: their bodies, and with them everything else the server sent.
		ReplicationClient mirror = Session.Mirror!;
		double newest = Session.ClockSync.HasEstimate
			? ServerTick - Clock.TicksIn(Session.ClockSync.RoundTripTime / 2)
			: mirror.LastServerTick;
		_shownDelayTicks = InterpolationDelayTicks(mirror);
		_shown!.Advance(delta, newest - _shownDelayTicks);

		// The bodies first, so what the shown packets set off, a burst where an enemy fell, happens where its body is
		// shown. One spawned in them is placed as it's bound.
		foreach (IForgeEntity entity in mirror.Entities)
		{
			PlaceShownBody(entity);
		}

		mirror.Show(_shown.Tick);
	}

	/// <inheritdoc/>
	public override void _PhysicsProcess(double delta)
	{
		base._PhysicsProcess(delta);

		if (Session is null)
		{
			return;
		}

		double now = Now();
		SessionState before = Session.State;

		if (_conditioned is not null)
		{
			_conditioned.Conditions = new NetworkConditions(LatencyMs / 1000.0, JitterMs / 1000.0, LossPercent / 100f);
			_conditioned.Update(now);
		}

		NoteShownBodies();
		Session.Update(now);
		_shownBefore.Clear();
		UpdateStats(now);

		if (IsServer)
		{
			// The tree is as the last step left it, so this is that tick's state.
			Session.Replication!.Send(Clock.Tick - 1);
			Session.TakeInput(Clock.Tick, _inputEvents);
			return;
		}

		if (!ReportClientState(before))
		{
			return;
		}

		PredictStep(now);
	}

	// Takes an entity this client predicts that's freed, or that a Scene node lets go of, to limbo instead, where the
	// server's despawn finds it and a correction to a tick it was in brings it back.
	internal static bool TryDespawnPredicted(Node node)
	{
		return ForgeWorldHistory.FindEntityLivingOn(node) is ForgeEntity { IsPredicted: true } entity
			&& entity.Replicator?.Session?.Mirror is ReplicationClient mirror
			&& ForgeEntityBridge.TryGetOwningNode(entity, null, out Node? owningNode)
			&& owningNode == node
			&& mirror.PredictDespawn(entity);
	}

	// Forgets an instance a graph frees, so a correction that frees it later or never makes it again. A graph can have
	// moved it out of its session's branch, so every session looks for it.
	internal static void ForgetCosmetic(Node instance)
	{
		foreach (ForgeNetworkSession session in _active)
		{
			foreach (KeyValuePair<CosmeticKey, Cosmetic> kept in session._cosmetics)
			{
				if (kept.Value.Instance == instance)
				{
					session._cosmetics.Remove(kept.Key);
				}
			}
		}
	}

	// A networked entity entering the game while hosting gets its id and seed before its setup, so the setup and the
	// graphs it starts roll as on the client that predicts the entity.
	internal void OnEntityEntering(ForgeEntity entity)
	{
		if (!IsServer || entity.Replicator is not null)
		{
			return;
		}

		if (SceneIndexOf(InstanceRoot(entity)) < 0)
		{
			GD.PushWarning(
				$"Forge: {entity.GetPath()} is networked and entered the game while hosting, from a scene the " +
				"network manifest doesn't list, so it isn't replicated. Regenerate the manifest (Project, Tools, " +
				"Forge).");
			return;
		}

		entity.NetworkId = Session!.Replication!.AllocateId();
		SeedSpawn(entity, entity.NetworkId);
	}

	internal void OnEntityReady(ForgeEntity entity)
	{
		if (!IsServer || entity.Replicator is not null || !entity.NetworkId.IsValid)
		{
			return;
		}

		Register(entity, SceneIndexOf(InstanceRoot(entity)));
	}

	// The tick of an entity that compensates its queries: its player's view, faded out by how long it has run.
	internal bool BeginCompensatedTick(ForgeEntity entity, long? simulated = null)
	{
		if (!IsServer || entity.NetworkOwner == LocalPeer || entity.NetworkOwner == 0)
		{
			return false;
		}

		long tick = simulated ?? Clock.Tick;

		if (!_firstCompensatedTicks.TryGetValue(entity, out long first))
		{
			first = tick;
			_firstCompensatedTicks[entity] = first;
		}

		double fade = entity.CompensationFadeMs < 0 ? double.PositiveInfinity : entity.CompensationFadeMs / 1000.0;
		double remaining = LagCompensation.Remaining((tick - first) * Clock.FixedDeltaTime, fade);
		return BeginLagCompensation(entity.NetworkOwner, tick, remaining);
	}

	// The tick a shot being tested now was fired seeing the other entities at: where the server put them back to, or
	// the tick a client shows them at. Its own entity's projectiles are where its last tick left them.
	internal double ShownTick()
	{
		if (_compensating)
		{
			return Session!.Replication!.LagCompensation.ShownTick;
		}

		return !IsServer && _shown is not null ? _shown.Tick : Clock.Tick - 1;
	}

	// Opens the compensation for what an entity does in its tick, unless one is open already, or none applies: true
	// when this opened one, and EndLagCompensation must follow.
	internal bool BeginActionOf(ForgeEntity instigator, double remaining = 1)
	{
		return !_compensating
			&& BeginLagCompensation(instigator.NetworkOwner, EntitySimulation.TickOf(instigator), remaining);
	}

	// Where the open compensation put an entity's body.
	internal bool TryGetShownBody(IForgeEntity entity, out BodyState body)
	{
		body = default;

		if (!_compensating)
		{
			return false;
		}

		for (int i = 0; i < _rewound.Count; i++)
		{
			if (ReferenceEquals(_rewound[i].Entity, entity))
			{
				body = _rewound[i].Body;
				return true;
			}
		}

		return false;
	}

	internal void OnEntityFreed(ForgeEntity entity)
	{
		Session?.Replication?.Unregister(entity);
		_proxies.Forget(entity);
		_firstCompensatedTicks.Remove(entity);

		// One this client predicts that something freed outright, rather than sending it to limbo, leaves the timeline.
		Session?.Mirror?.ForgetPredicted(entity);
		_spawnedRoots.Remove(entity);

		if (LocalPlayer == entity && IsInstanceValid(this))
		{
			SetLocalPlayer(null);
		}
	}

	// Whether a scene is one the session spawns on every machine, which a client leaves to the server.
	internal bool IsNetworkedScene(PackedScene scene)
	{
		return SceneIndexOf(scene.ResourcePath) >= 0;
	}

	// What a networked scene a graph of an entity this client predicts spawns is made ahead of the server under, or
	// what an instance only this machine shows is kept under, so a correction running the tick again finds what it
	// made. Null for a graph this client doesn't predict.
	internal SpawnKey? KeySpawn(GraphContext graphContext, int node)
	{
		return Mode == NetworkMode.Client ? Session?.Mirror?.KeySpawn(graphContext, node) : null;
	}

	// The networked scene this client made under the key, which a correction rolling back to before the tick it was
	// made in brings back as that tick runs again.
	internal Node? FindSpawn(SpawnKey key)
	{
		return Session?.Mirror?.FindSpawn(key) is ForgeEntity entity
			? _spawnedRoots.GetValueOrDefault(entity, entity)
			: null;
	}

	// Readies a networked entity a graph is spawning on this client, ahead of the server, to be added: it's this
	// peer's, predicted, and seeded from its key as the server seeds its own.
	internal void PreparePredictedSpawn(ForgeEntity entity, Node instance, SpawnKey key)
	{
		entity.NetworkOwner = LocalPeer;
		entity.IsPredicted = true;
		entity.Replicator = this;
		entity.SpawnSeed = key.SeedFor(Session!.SessionSeed);
		entity.SpawnTick = 0;
		_spawnedRoots[entity] = instance;
	}

	// Takes the entity, just added, into this client's timeline, then runs its setup as a predicted entity's. False
	// when the server already despawned the entity of the key: the instance is freed.
	internal bool PredictSpawn(ForgeEntity entity, Node instance, SpawnKey key)
	{
		if (!Session!.Mirror!.PredictSpawn(entity, key, id => entity.NetworkId = id))
		{
			_spawnedRoots.Remove(entity);
			instance.QueueFree();
			return false;
		}

		entity.ApplySetup();
		return true;
	}

	// Finds what only this machine shows that the tick a correction runs again made for the spawn, of the same scene
	// and under the same parent. The node can execute in another tick than the first time, as after a wind-up the
	// correction makes longer, and then takes the nearest one of a tick that ran again without making it. A tick still
	// to run may make its own again, so one of those comes last. False when they make it only now, and null when what
	// they made is gone already.
	internal bool TryFindCosmetic(SpawnKey spawn, PackedScene scene, Node parent, out Node? instance)
	{
		var key = new CosmeticKey(spawn, scene, parent);
		instance = null;

		if (Session?.Mirror?.CorrectingFrom is not long from)
		{
			return false;
		}

		if (!_cosmetics.Remove(key, out Cosmetic? cosmetic))
		{
			CosmeticKey? moved = null;

			foreach (KeyValuePair<CosmeticKey, Cosmetic> kept in _cosmetics)
			{
				SpawnKey made = kept.Key.Spawn;

				if (made.Tick > from
					&& !kept.Value.Found
					&& kept.Key with { Spawn = made with { Tick = spawn.Tick, Sequence = spawn.Sequence } } == key
					&& (moved is null || Distance(made).CompareTo(Distance(moved.Value.Spawn)) < 0))
				{
					moved = kept.Key;
				}
			}

			if (moved is not CosmeticKey other || !_cosmetics.Remove(other, out cosmetic))
			{
				return false;
			}
		}

		cosmetic.Found = true;
		_cosmetics[key] = cosmetic;
		instance = cosmetic.IsGone ? null : cosmetic.Instance;
		return true;

		(bool IsStillToRun, long Ticks, int Sequence) Distance(SpawnKey made)
		{
			return (made.Tick > spawn.Tick, Math.Abs(made.Tick - spawn.Tick), made.Sequence);
		}
	}

	internal void KeepCosmetic(SpawnKey spawn, PackedScene scene, Node parent, Node instance)
	{
		ForgetUnreachableCosmetics();
		_cosmetics[new CosmeticKey(spawn, scene, parent)] =
			new Cosmetic(instance) { Found = Session!.Mirror!.CorrectingFrom is not null };
	}

	private static Node LimboNode(IForgeEntity entity)
	{
		return ForgeEntityBridge.TryGetOwningNode(entity, null, out Node? node) ? node : (Node)entity;
	}

	private static SceneMultiplayer SceneMultiplayerOf(Node node)
	{
		return node.Multiplayer as SceneMultiplayer
			?? throw new InvalidOperationException("Forge networking needs Godot's SceneMultiplayer.");
	}

	private static double Now()
	{
		return Time.GetTicksUsec() / 1_000_000.0;
	}

	// The root of the scene instance the entity came from: the first node up from it that a scene file made.
	private static Node? InstanceRoot(ForgeEntity entity)
	{
		Node? node = entity;

		while (node is not null && string.IsNullOrEmpty(node.SceneFilePath))
		{
			node = node.GetParent();
		}

		return node;
	}

	private static void CollectNetworked(Node node, MultiplayerApi multiplayer, List<ForgeEntity> entities)
	{
		if (node is ForgeEntity { Networked: true } entity && entity.IsNodeReady() && entity.Multiplayer == multiplayer)
		{
			entities.Add(entity);
		}

		foreach (Node child in node.GetChildren())
		{
			CollectNetworked(child, multiplayer, entities);
		}
	}

	// A client places its bodies on the frame, so they mustn't also be interpolated against physics ticks.
	private static void ShowOnFrames(IForgeEntity entity)
	{
		if (ForgeEntityBridge.TryGetSpatialNode3D(entity, out Node3D? node3D))
		{
			node3D.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		}
		else if (ForgeEntityBridge.TryGetSpatialNode2D(entity, out Node2D? node2D))
		{
			node2D.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		}
	}

	// A body moved without a mover is read from the node the entity lives on, so the bodies a graph walks replicate
	// too.
	private static BodyState? CaptureBody(IForgeEntity entity)
	{
		if (entity.Mover is IEntityMover mover)
		{
			return mover.CaptureState();
		}

		if (ForgeEntityBridge.TryGetSpatialNode3D(entity, out Node3D? node3D))
		{
			Quaternion rotation = node3D.GlobalBasis.GetRotationQuaternion();
			Vector3 position = node3D.GlobalPosition;
			var body = node3D as CharacterBody3D;
			Vector3 velocity = body?.Velocity ?? Vector3.Zero;

			return new BodyState(
				new NumericsVector3(position.X, position.Y, position.Z),
				new NumericsQuaternion(rotation.X, rotation.Y, rotation.Z, rotation.W),
				new NumericsVector3(velocity.X, velocity.Y, velocity.Z),
				body?.IsOnFloor() == true);
		}

		if (ForgeEntityBridge.TryGetSpatialNode2D(entity, out Node2D? node2D))
		{
			Vector2 position = node2D.GlobalPosition;
			var body = node2D as CharacterBody2D;
			Vector2 velocity = body?.Velocity ?? Vector2.Zero;

			return new BodyState(
				new NumericsVector3(position.X, position.Y, 0f),
				NumericsQuaternion.CreateFromAxisAngle(NumericsVector3.UnitZ, node2D.GlobalRotation),
				new NumericsVector3(velocity.X, velocity.Y, 0f),
				body?.IsOnFloor() == true);
		}

		return null;
	}

	private static void PlaceBody(IForgeEntity entity, in BodyState state, in BodyPrecision precision)
	{
		// A body the server's rounding can't tell from where it already stands, such as one the scene placed and
		// nothing moved, stays exactly there: rounded, it would lean or sit a step off from where the server has it.
		bool stands = CaptureBody(entity) is BodyState shown
			&& BodyCodec.Quantize(shown with { Velocity = state.Velocity, Grounded = state.Grounded }, precision)
				== BodyCodec.Quantize(state, precision);

		if (ForgeEntityBridge.TryGetSpatialNode3D(entity, out Node3D? node3D))
		{
			if (!stands)
			{
				var rotation = new Quaternion(state.Rotation.X, state.Rotation.Y, state.Rotation.Z, state.Rotation.W);
				node3D.GlobalTransform = new Transform3D(
					new Basis(rotation.Normalized()) * Basis.FromScale(node3D.GlobalBasis.Scale),
					new Vector3(state.Position.X, state.Position.Y, state.Position.Z));
			}

			if (node3D is CharacterBody3D body)
			{
				body.Velocity = new Vector3(state.Velocity.X, state.Velocity.Y, state.Velocity.Z);
			}

			return;
		}

		if (ForgeEntityBridge.TryGetSpatialNode2D(entity, out Node2D? node2D))
		{
			if (!stands)
			{
				node2D.GlobalPosition = new Vector2(state.Position.X, state.Position.Y);
				node2D.GlobalRotation = 2f * MathF.Atan2(state.Rotation.Z, state.Rotation.W);
			}

			if (node2D is CharacterBody2D body)
			{
				body.Velocity = new Vector2(state.Velocity.X, state.Velocity.Y);
			}
		}
	}

	private static void OnEffectNotListed(EffectData data)
	{
		GD.PushWarning(
			$"Forge: the effect '{data.Name}' went active on a networked entity, and the network manifest doesn't " +
			"list it, so no client hears of it. Save it as a resource of its own and regenerate the manifest " +
			"(Project, Tools, Forge), or set its Visibility to Server Only.");
	}

	private static void OnAbilityNotListed(AbilityData data)
	{
		GD.PushWarning(
			$"Forge: the ability '{data.Name}' runs a graph clients show something of on a networked entity, and the " +
			"network manifest doesn't list it, so no client shows it. Save it as a resource of its own and " +
			"regenerate the manifest (Project, Tools, Forge).");
	}

	private NetworkAssetRegistry BuildRegistry()
	{
		ForgeNetworkManifest? manifest = Manifest ?? ForgeNetworkManifest.LoadProjectManifest();

		if (manifest is null)
		{
			GD.PushWarning(
				$"Forge: the project has no network manifest at {ForgeSettings.GetNetworkManifestPath()}, so the " +
				"session knows no assets. Generate one from Project, Tools, Forge.");
		}

		Dictionary<string, EffectContextCodec> effectContexts = new(_effectContexts);
		Dictionary<string, ActivationDataCodec> activationData = new(_activationData);

		foreach ((string key, Type type, ActivationDataCodec codec) in AimDataCodecs.All)
		{
			if (!_activationDataTypes.ContainsValue(type))
			{
				activationData.Add(key, codec);
			}
		}

		if (ReplicateScriptContextData)
		{
			foreach ((string key, Type type, EffectContextCodec context, ActivationDataCodec activation)
				in ScriptContextCodecs.All)
			{
				if (!_effectContextTypes.ContainsValue(type))
				{
					effectContexts.Add(key, context);
				}

				if (!_activationDataTypes.ContainsValue(type))
				{
					activationData.Add(key, activation);
				}
			}
		}

		return (manifest ?? new ForgeNetworkManifest()).BuildRegistry(effectContexts, activationData);
	}

	private int SceneIndexOf(Node? root)
	{
		return root is null ? -1 : SceneIndexOf(root.SceneFilePath);
	}

	private int SceneIndexOf(string path)
	{
		if (Session is null || string.IsNullOrEmpty(path))
		{
			return -1;
		}

		long uid = ResourceLoader.GetResourceUid(path);
		return uid == ResourceUid.InvalidId ? -1 : Session.Registry.IndexOf(AssetKind.Scene, ResourceUid.IdToText(uid));
	}

	// Every networked entity in the session's multiplayer branch, in the order of their paths, which is the same on
	// every machine that loaded the same scene: their place in it is their id.
	private List<ForgeEntity> PlacedEntities()
	{
		NodePath rootPath = SceneMultiplayerOf(this).RootPath;
		Node root = rootPath.IsEmpty ? GetTree().Root : GetTree().Root.GetNodeOrNull(rootPath) ?? GetTree().Root;
		var entities = new List<ForgeEntity>();
		CollectNetworked(root, Multiplayer, entities);
		entities.Sort((x, y) => string.CompareOrdinal(root.GetPathTo(x).ToString(), root.GetPathTo(y).ToString()));
		return entities;
	}

	// Seeds an entity about to get ready: from its key, for one a graph its owner's client predicts spawned, which that
	// client made before the server gave it an id. Its setup rolls at tick 0, since each machine makes it at a tick of
	// its own.
	private void SeedSpawn(ForgeEntity entity, NetworkEntityId id)
	{
		entity.SpawnSeed = entity.SpawnKey?.SeedFor(Session!.SessionSeed)
			?? ForgeEntity.NetworkSeed(Session!.SessionSeed, id);
		entity.SpawnTick = 0;
	}

	private void Register(ForgeEntity entity, int sceneIndex)
	{
		entity.Replicator = this;
		ReplicatedEntity replicated =
			Session!.Replication!.Register(entity, sceneIndex, new PeerId(entity.NetworkOwner), entity.SpawnKey);
		replicated.LagCompensated = entity.LagCompensation != EntityLagCompensation.Never;

		if (entity.NetworkOwner == LocalPeer && entity.Input is not null && LocalPlayer is null)
		{
			SetLocalPlayer(entity);
		}
	}

	private void SetLocalPlayer(ForgeEntity? player)
	{
		LocalPlayer = player;

		if (!_exiting)
		{
			EmitSignal(SignalName.LocalPlayerChanged, player!);
		}
	}

	// Puts the bodies where the client was shown them as it simulated a tick, which a world history may run again.
	private bool BeginLagCompensation(int peer, long tick, double remaining)
	{
		if (_compensating)
		{
			throw new InvalidOperationException("A lag compensation is in place already.");
		}

		if (!IsServer || peer == LocalPeer || peer == 0)
		{
			return false;
		}

		LagCompensation compensation = Session!.Replication!.LagCompensation;
		var instigator = new PeerId(peer);
		double shown = compensation.ShownTickOf(instigator, tick, remaining);
		compensation.Begin(instigator, shown);
		compensation.Rewound(instigator, shown, _rewound, InterpolationSnapDistance);
		_proxies.Place(_rewound, shown);
		_compensating = true;
		return true;
	}

	// The delay a client shows the server's entities at: the adaptive one once it has measured the link.
	private double InterpolationDelayTicks(ReplicationClient mirror)
	{
		if (InterpolationMode == InterpolationDelayMode.Adaptive)
		{
			mirror.InterpolationDelay.Update(Now());

			if (mirror.InterpolationDelay.SendInterval > 0)
			{
				return mirror.InterpolationDelay.Ticks;
			}
		}

		return Clock.TicksIn(InterpolationDelayMs / 1000.0);
	}

	private void PlaceShownBody(IForgeEntity entity)
	{
		if (_shown is not null
			&& Session?.Mirror?.BodyOf(entity)?.TrySample(
				_shown.Tick,
				out BodyState body,
				InterpolationSnapDistance) == true)
		{
			PlaceBody(entity, body, Session.BodyPrecision);
		}
	}

	private void OnMirrorSpawned(IForgeEntity entity)
	{
		if (entity is ForgeEntity { IsPredicted: true } predicted)
		{
			predicted.ApplySetup();
		}

		PlaceShownBody(entity);

		if (entity is ForgeEntity { Input: not null } player && player.NetworkOwner == LocalPeer && LocalPlayer is null)
		{
			SetLocalPlayer(player);
		}
	}

	private void OnInputTaken(NetworkPeer peer, InputCommand command, InputDelivery delivery)
	{
		InputTaken?.Invoke(peer, command, delivery);
	}

	private INetworkTransport Conditioned(GodotTransport transport)
	{
		if (!HasConditioner)
		{
			return transport;
		}

		_conditioned = new ConditionedTransport(
			transport,
			new NetworkConditions(LatencyMs / 1000.0, JitterMs / 1000.0, LossPercent / 100f),
			new DeterministicRandom(((ulong)GD.Randi() << 32) | GD.Randi()));

		return _conditioned;
	}

	// Whether the client is still in the session and ready after reporting: reporting a refusal or a disconnection
	// leaves the session, and a Connected handler may leave it too.
	private bool ReportClientState(SessionState before)
	{
		SessionState after = Session!.State;

		if (before == after)
		{
			return after == SessionState.Ready;
		}

		switch (after)
		{
			case SessionState.Ready:
				EmitSignal(SignalName.Connected);
				break;
			case SessionState.Refused:
				EmitSignal(SignalName.Refused, (int)(Session.Refusal ?? 0));
				Leave();
				break;
			case SessionState.Disconnected:
				Leave();
				break;
		}

		return Mode == NetworkMode.Client && Session.State == SessionState.Ready;
	}

	// Simulates the ticks the clock's steering gives this step, predicting this client's own entities through each and
	// sending each tick's input, and moves the session clock past them. A node with a clock override doesn't steer.
	private void PredictStep(double now)
	{
		_dilation.MarginTicks = LeadMarginTicks;
		_dilation.ToleranceTicks = LeadToleranceTicks;
		DilatedStep step = ClockOverride is null
			? _dilation.Steer(Clock.Tick, Session!.ClockSync, now, Session.ServerInputDepth)
			: new DilatedStep(Clock.Tick, 1);

		for (long tick = step.FirstTick; tick < step.NextTick; tick++)
		{
			EntityInput? input = LocalPlayer?.Input;
			ushort[] events = [];

			// Queued events go into the player's inputs for their input stages to raise. They wait for the first clock
			// estimate, as before it input reaches the server after it ran the tick, and is dropped.
			if (input is not null && _queuedInputEvents.Count > 0 && Session!.ClockSync.HasEstimate)
			{
				TagsManager tagsManager = ForgeManagers.Instance.TagsManager;

				// A command carries only so many, so a burst goes out over the ticks that follow.
				events = new ushort[Math.Min(InputCodec.MaxEventsPerCommand, _queuedInputEvents.Count)];

				for (int i = 0; i < events.Length; i++)
				{
					SubmitEvent(_queuedInputEvents[i]);
					events[i] = InputCommand.EventIndex(tagsManager, _queuedInputEvents[i]);
				}

				_queuedInputEvents.RemoveRange(0, events.Length);
			}

			Session!.Mirror!.Predict(tick, Clock.FixedDeltaTime);

			if (input is not null)
			{
				// The server tests this tick's shots against the entities this client mirrors as they're shown now.
				Session.SendInput(
					new InputCommand(tick, input.Current, events)
					{
						ViewDelay = _shown is null ? 0 : tick - _shown.Tick,
					});
			}
		}

		if (ClockOverride is null)
		{
			Clock.Set(step.NextTick);
		}
	}

	// Submits an event of the player to everything it owns, as the server does with a client's. Offline, only the local
	// player is known to be its own.
	private void SubmitEvent(Tag eventTag)
	{
		if (LocalPlayer?.Input is not EntityInput input)
		{
			return;
		}

		input.SubmitEvent(eventTag);

		foreach (IForgeEntity entity in Session?.Mirror?.Predicted ?? [])
		{
			if (entity != LocalPlayer)
			{
				entity.Input?.SubmitEvent(eventTag);
			}
		}

		foreach (ReplicatedEntity entity in Session?.Replication?.Entities ?? [])
		{
			if (entity.Entity != LocalPlayer && entity.DespawnedAtTick is null && entity.Owner == Session!.LocalPeer)
			{
				entity.Entity.Input?.SubmitEvent(eventTag);
			}
		}
	}

	// Where the predicted entities' bodies are before the packets arrive, for a correction to ease from.
	private void NoteShownBodies()
	{
		if (Session?.Mirror is not ReplicationClient mirror)
		{
			return;
		}

		foreach (IForgeEntity entity in mirror.Predicted)
		{
			if (entity.Mover is IEntityMover mover)
			{
				_shownBefore[entity] = mover.CaptureState();
			}
		}
	}

	private void OnCorrected(IForgeEntity entity)
	{
		if (!_shownBefore.TryGetValue(entity, out BodyState shown) || entity.Mover is not IEntityMover mover)
		{
			return;
		}

		// An update can correct the entity once per packet, and each eases from where the one before left it.
		BodyState corrected = mover.CaptureState();
		_shownBefore[entity] = corrected;
		NumericsVector3 moved = shown.Position - corrected.Position;

		switch (mover)
		{
			case ForgeCharacterMovement3D movement:
				movement.EaseCorrection(new Vector3(moved.X, moved.Y, moved.Z));
				break;

			case ForgeCharacterMovement2D movement:
				movement.EaseCorrection(new Vector2(moved.X, moved.Y));
				break;
		}
	}

	// A correction ran the ticks after the one it rolled back to again: what they made that only this machine shows,
	// that it didn't make again, goes for good, as it was never there. The rest stays, back under its own parent if a
	// graph moved it under what goes.
	private void OnReplayed(long from)
	{
		foreach (KeyValuePair<CosmeticKey, Cosmetic> kept in _cosmetics)
		{
			Cosmetic cosmetic = kept.Value;

			if (kept.Key.Spawn.Tick > from && !cosmetic.Found && !cosmetic.IsGone)
			{
				foreach (KeyValuePair<CosmeticKey, Cosmetic> other in _cosmetics)
				{
					if ((other.Value.Found || other.Key.Spawn.Tick <= from)
						&& !other.Value.IsGone
						&& cosmetic.Instance.IsAncestorOf(other.Value.Instance)
						&& IsInstanceValid(other.Key.Parent))
					{
						other.Value.Instance.Reparent(other.Key.Parent);
					}
				}

				cosmetic.Instance.QueueFree();
				_cosmetics.Remove(kept.Key);
			}
		}

		foreach (Cosmetic cosmetic in _cosmetics.Values)
		{
			cosmetic.Found = false;
		}

		ForgetUnreachableCosmetics();
	}

	// Forgets what only this machine showed that's gone by itself, once no correction can run the tick that made it.
	private void ForgetUnreachableCosmetics()
	{
		long oldest = Clock.Tick - (long)Math.Ceiling(Clock.TicksIn(NetworkSession.MaxInputLead));

		foreach (KeyValuePair<CosmeticKey, Cosmetic> kept in _cosmetics)
		{
			if (kept.Key.Spawn.Tick < oldest && kept.Value.IsGone)
			{
				_cosmetics.Remove(kept.Key);
			}
		}
	}

	// A predicted entity in limbo is out of the game: it neither processes, which takes its body out of the physics,
	// nor shows.
	private void OnEnteredLimbo(IForgeEntity entity)
	{
		Node node = LimboNode(entity);
		_limbo[entity] = new LimboState(node.ProcessMode, ForgeWorldHistory.IsVisible(node));
		node.ProcessMode = ProcessModeEnum.Disabled;
		ForgeWorldHistory.SetVisible(node, visible: false);
	}

	private void OnLeftLimbo(IForgeEntity entity)
	{
		if (_limbo.Remove(entity, out LimboState state))
		{
			Node node = LimboNode(entity);
			node.ProcessMode = state.ProcessMode;
			ForgeWorldHistory.SetVisible(node, state.Visible);
		}
	}

	private void UpdateStats(double now)
	{
		if (_transport is null || now - _lastStatsAt < 1)
		{
			return;
		}

		double seconds = Math.Max(now - _lastStatsAt, 1e-3);
		BytesSentPerSecond = (_transport.BytesSent - _lastBytesSent) / seconds;
		BytesReceivedPerSecond = (_transport.BytesReceived - _lastBytesReceived) / seconds;
		_lastBytesSent = _transport.BytesSent;
		_lastBytesReceived = _transport.BytesReceived;
		_lastStatsAt = now;
	}

	private void OnPeerJoined(NetworkPeer peer)
	{
		EmitSignal(SignalName.PeerJoined, (long)peer.Id.Value);
	}

	private void OnPeerLeft(NetworkPeer peer)
	{
		EmitSignal(SignalName.PeerLeft, (long)peer.Id.Value);
	}

	private readonly record struct LimboState(ProcessModeEnum ProcessMode, bool Visible);

	// What an instance only this machine shows is known by: the spawn that made it, its scene and its parent.
	private readonly record struct CosmeticKey(SpawnKey Spawn, PackedScene Scene, Node Parent);

	// An instance only this machine shows, made by a graph this client predicts, and whether the correction running now
	// found it again or made it. It's kept once it's gone by itself, so a correction doesn't show it a second time.
	private sealed class Cosmetic(Node instance)
	{
		public Node Instance { get; } = instance;

		public bool IsGone => !IsInstanceValid(Instance) || Instance.IsQueuedForDeletion();

		public bool Found { get; set; }
	}

	// Makes the entities the server spawns on a client, and takes away the ones it despawns.
	private sealed class ReplicationHost(ForgeNetworkSession session) : IReplicationHost
	{
		public IForgeEntity? Spawn(NetworkEntityId id, int sceneIndex, PeerId owner)
		{
			return Make(id, sceneIndex, owner, predicted: false, body: null, key: null);
		}

		// This client's own entity is made as the scene makes it, where the server's body was as the server registered
		// it, so its setup, which runs once it's bound as predicted, runs where the server's did, and rolls as the
		// server's did: from its key, for one a graph spawned.
		public IForgeEntity? SpawnPredicted(
			NetworkEntityId id,
			int sceneIndex,
			PeerId owner,
			BodyState? body,
			SpawnKey? key)
		{
			return Make(id, sceneIndex, owner, predicted: true, body, key);
		}

		public void Despawn(IForgeEntity entity)
		{
			// A mirror can free itself here, as a projectile that hit something does, with the server's despawn to
			// come.
			if (entity is not ForgeEntity node || !IsInstanceValid(node))
			{
				return;
			}

			// One in limbo let go of everything as it went there.
			if (session._limbo.Remove(node))
			{
				node.Released = true;
			}

			// A placed entity's own scene instance goes, or the node it lives on when it's part of the level itself:
			// the instance holds this session or another networked entity, or is the current scene.
			if (!session._spawnedRoots.Remove(node, out Node? root))
			{
				root = InstanceRoot(node);

				if (root is null
					|| root == session.GetTree().CurrentScene
					|| root.IsAncestorOf(session)
					|| session.PlacedEntities().Exists(x => x != node && root.IsAncestorOf(x)))
				{
					root = node.GetParent() ?? node;
				}
			}

			if (session.LocalPlayer == node)
			{
				session.SetLocalPlayer(null);
			}

			root.QueueFree();
		}

		// A body a scene's root is, placed in global space under the parent it's about to join, with the scale (and
		// skew) it gets there from its scene and the parent.
		private static void PlaceBefore(Node instance, IForgeEntity entity, Node parent, in BodyState state)
		{
			if (ForgeEntityBridge.TryGetSpatialNode3D(entity, out Node3D? node3D) && node3D == instance)
			{
				Transform3D parentGlobal = parent is Node3D parent3D && !node3D.TopLevel
					? parent3D.GlobalTransform
					: Transform3D.Identity;
				var rotation = new Quaternion(state.Rotation.X, state.Rotation.Y, state.Rotation.Z, state.Rotation.W);
				var global = new Transform3D(
					new Basis(rotation.Normalized()) * Basis.FromScale((parentGlobal.Basis * node3D.Basis).Scale),
					new Vector3(state.Position.X, state.Position.Y, state.Position.Z));
				node3D.Transform = parentGlobal.AffineInverse() * global;
			}
			else if (ForgeEntityBridge.TryGetSpatialNode2D(entity, out Node2D? node2D) && node2D == instance)
			{
				Transform2D parentGlobal = parent is Node2D parent2D && !node2D.TopLevel
					? parent2D.GlobalTransform
					: Transform2D.Identity;
				Transform2D authored = parentGlobal * node2D.Transform;
				var global = new Transform2D(
					2f * MathF.Atan2(state.Rotation.Z, state.Rotation.W),
					authored.Scale,
					authored.Skew,
					new Vector2(state.Position.X, state.Position.Y));
				node2D.Transform = parentGlobal.AffineInverse() * global;
			}
		}

		private ForgeEntity? Make(
			NetworkEntityId id,
			int sceneIndex,
			PeerId owner,
			bool predicted,
			BodyState? body,
			SpawnKey? key)
		{
			if (!session.Session!.Registry.TryGet(AssetKind.Scene, sceneIndex, out PackedScene? scene) || scene is null)
			{
				return null;
			}

			Node instance = scene.Instantiate();

			if (!ForgeEntityBridge.TryGetEntity(instance, out IForgeEntity? found) || found is not ForgeEntity entity)
			{
				GD.PushWarning($"Forge: the networked scene {scene.ResourcePath} has no ForgeEntity at its root.");
				instance.Free();
				return null;
			}

			entity.NetworkId = id;
			entity.NetworkOwner = owner.Value;
			entity.IsMirror = !predicted;
			entity.IsPredicted = predicted;
			entity.Replicator = session;
			entity.SpawnKey = key;
			session.SeedSpawn(entity, id);
			session._spawnedRoots[entity] = instance;
			Node parent = session.SpawnParent ?? session.GetTree().CurrentScene ?? session.GetTree().Root;

			if (body is BodyState state)
			{
				PlaceBefore(instance, entity, parent, state);
			}

			parent.AddChild(instance, forceReadableName: true);

			if (!predicted)
			{
				ShowOnFrames(entity);
			}

			return entity;
		}
	}
}
