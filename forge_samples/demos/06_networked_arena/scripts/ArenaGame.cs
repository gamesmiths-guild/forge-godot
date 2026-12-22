// Copyright © Gamesmiths Guild.

using System;
using System.Collections.Generic;
using System.Linq;
using Gamesmiths.Forge.Godot.Editor.Attributes;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Networking.Messages;
using Godot;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// The arena's game: a menu to host, join or run a dedicated server, a numbered player for every peer on the server,
/// and the mouse captured for first-person play.
/// </summary>
/// <remarks>
/// <para>Everything that changes the world happens on the server: it spawns the players as networked scenes, and the
/// session replicates them. A client only picks what to join.</para>
/// <para>Started with <c>-- --host</c>, <c>-- --dedicated</c> or <c>-- --join</c> (or <c>--join=address</c>), it skips
/// the menu, which suits running several instances from the editor, each with its own arguments.
/// <c>--port=7778</c>, <c>--max-players=4</c> and <c>--name=Lex</c> fill in the menu's fields.</para>
/// <para>Names aren't part of the simulation, so they travel apart from Forge, as Godot RPCs on the same
/// multiplayer: each client sends the server its name, and the server sends everyone the names it took.</para>
/// </remarks>
public partial class ArenaGame : Node
{
	/// <summary>
	/// The group of every player's body, on every machine.
	/// </summary>
	public const string PlayersGroup = "arena_players";

	/// <summary>
	/// The group of the spawn points.
	/// </summary>
	public const string SpawnsGroup = "arena_spawns";

	private const int MostPlayers = 20;

	private const int MaxNameLength = 16;

	private const string NumberMeta = "arena_number";

	private const string ReplacedRootMeta = "arena_replaced_root";

	private const string Joining = "Joining...";

	// Below the limbo the dead wait in, so only a player who left the arena, by a rocket jump over a wall, gets there.
	private const float FallLimit = -60;

	// Two bodies' width apart, and clear of the arena's walls, pillars and crates at every spawn point.
	private const float SpotSpacing = 1.2f;

	// A player's capsule from its feet, a little taller than it is.
	private const float BodyWidth = 0.8f;

	private const float BodyHeight = 2f;

	// A spot on each side of a spawn point, so even the most players a game takes spawn apart.
	private static readonly Vector3[] _spawnOffsets =
	[
		new(SpotSpacing, 0, 0),
		new(-SpotSpacing, 0, 0),
		new(0, 0, SpotSpacing),
		new(0, 0, -SpotSpacing),
	];

	// Every player's name by number, as the server last sent it.
	private static readonly Dictionary<int, string> _names = [];

	private readonly Dictionary<long, Node3D> _players = [];

	/// <summary>
	/// Gets or sets the session.
	/// </summary>
	[Export]
	public required ForgeNetworkSession Session { get; set; }

	/// <summary>
	/// Gets or sets the scene a player spawns from.
	/// </summary>
	[Export]
	public required PackedScene PlayerScene { get; set; }

	/// <summary>
	/// Gets or sets the node players are added to, on the server and on every client.
	/// </summary>
	[Export]
	public required Node3D Spawned { get; set; }

	/// <summary>
	/// Gets or sets the menu shown until this machine is in a session.
	/// </summary>
	[Export]
	public required Control Menu { get; set; }

	/// <summary>
	/// Gets or sets the field the server's address is typed in.
	/// </summary>
	[Export]
	public required LineEdit Address { get; set; }

	/// <summary>
	/// Gets or sets the label that says how joining went.
	/// </summary>
	[Export]
	public required Label Status { get; set; }

	/// <summary>
	/// Gets or sets the field the port to host on or join is typed in.
	/// </summary>
	[Export]
	public required SpinBox PortField { get; set; }

	/// <summary>
	/// Gets or sets the field that says how many players a hosted game takes.
	/// </summary>
	[Export]
	public required SpinBox PlayersField { get; set; }

	/// <summary>
	/// Gets or sets the field this machine's player's name is typed in.
	/// </summary>
	[Export]
	public required LineEdit NameField { get; set; }

	private static string? LastAddress { get; set; }

	private static double? LastPort { get; set; }

	private static double? LastPlayers { get; set; }

	private static string? LastName { get; set; }

	private static string LastStatus { get; set; } = string.Empty;

	private static bool ArgumentsRead { get; set; }

	/// <summary>
	/// Gives the free spawn point furthest from everyone. When someone stands on every point, it's the free spot beside
	/// one that's furthest from everyone, and when every spot is taken, on top of someone.
	/// </summary>
	/// <param name="tree">The tree the arena is in.</param>
	/// <param name="others">Where the other players are.</param>
	/// <returns>Where to spawn.</returns>
	public static Vector3 FurthestSpawn(SceneTree tree, IReadOnlyCollection<Vector3> others)
	{
		float Clearance(Vector3 spot)
		{
			return others.Select(x => x.DistanceTo(spot)).DefaultIfEmpty(float.MaxValue).Min();
		}

		// Bodies stand on their origin, so one overlaps another that's near it across and less than a body above or
		// below.
		bool Overlaps(Vector3 spot)
		{
			return others.Any(x => new Vector2(x.X - spot.X, x.Z - spot.Z).Length() < BodyWidth
				&& Mathf.Abs(x.Y - spot.Y) < BodyHeight);
		}

		Vector3[] points = [
			.. tree.GetNodesInGroup(SpawnsGroup)
			.OfType<Node3D>()
			.Select(x => x.GlobalPosition)
			.DefaultIfEmpty(Vector3.Zero),
		];

		Vector3[] beside = [.. points.SelectMany(x => _spawnOffsets.Select(o => x + o))];
		Vector3[] free = [.. points.Where(x => !Overlaps(x))];

		if (free.Length == 0)
		{
			free = [.. beside.Where(x => !Overlaps(x))];
		}

		Vector3 spawn = free.Length > 0 ? free.MaxBy(Clearance) : points.Concat(beside).MaxBy(Clearance);

		// Inside someone, physics would throw both anywhere; on top, the new one only drops off.
		while (Overlaps(spawn))
		{
			spawn += Vector3.Up * BodyHeight;
		}

		return spawn;
	}

	/// <summary>
	/// Gives the name a numbered player goes by.
	/// </summary>
	/// <param name="number">The player's number.</param>
	/// <returns>The name its player typed, or <c>Player</c> and the number when there's none.</returns>
	public static string NameOf(int number)
	{
		return _names.TryGetValue(number, out string? name) ? name : $"Player {number}";
	}

	/// <inheritdoc/>
	public override void _Ready()
	{
		base._Ready();

		Session.PeerJoined += OnPeerJoined;
		Session.PeerLeft += OnPeerLeft;
		Session.Connected += OnConnected;
		Session.Refused += OnRefused;
		Session.Disconnected += OnDisconnected;
		Session.SpawnParent = Spawned;

		// The names' RPCs address this node from the level, which has the same path on every machine whatever the
		// level is called and wherever it was added. The root it replaces comes back when the arena leaves.
		var multiplayer = (SceneMultiplayer)Multiplayer;

		if (!multiplayer.HasMeta(ReplacedRootMeta))
		{
			multiplayer.SetMeta(ReplacedRootMeta, multiplayer.RootPath);
		}

		multiplayer.RootPath = GetParent().GetPath();

		Address.Text = LastAddress ?? Address.Text;
		PortField.ValueChanged += OnPortChanged;
		PortField.Value = LastPort ?? Session.Port;

		Session.Port = (int)PortField.Value;
		PlayersField.Value = LastPlayers ?? PlayersField.Value;
		NameField.Text = LastName ?? NameField.Text;
		NameField.MaxLength = MaxNameLength;
		Status.Text = LastStatus;
		LastStatus = string.Empty;
		_names.Clear();

		if (ArgumentsRead)
		{
			return;
		}

		ArgumentsRead = true;

		if (int.TryParse(UserArguments.Value("--port"), out int port))
		{
			PortField.Value = port;
		}

		if (int.TryParse(UserArguments.Value("--max-players"), out int players))
		{
			PlayersField.Value = players;
		}

		NameField.Text = UserArguments.Value("--name") ?? NameField.Text;

		if (ForgeNetworkSession.DedicatedRequested)
		{
			CallDeferred(MethodName.HostDedicated);
			return;
		}

		foreach (string argument in OS.GetCmdlineUserArgs())
		{
			if (argument == "--host")
			{
				CallDeferred(MethodName.Host);
			}
			else if (argument.StartsWith("--join", StringComparison.Ordinal))
			{
				int equals = argument.IndexOf('=');
				Address.Text = equals < 0 ? Address.Text : argument[(equals + 1)..];
				CallDeferred(MethodName.Join);
			}
		}
	}

	/// <inheritdoc/>
	public override void _ExitTree()
	{
		base._ExitTree();
		Input.MouseMode = Input.MouseModeEnum.Visible;

		// A level reloaded after a disconnect has already made itself the root.
		var multiplayer = (SceneMultiplayer)Multiplayer;

		if (multiplayer.RootPath == GetParent().GetPath())
		{
			multiplayer.RootPath = multiplayer.GetMeta(ReplacedRootMeta).AsNodePath();
			multiplayer.RemoveMeta(ReplacedRootMeta);
		}
	}

	/// <inheritdoc/>
	public override void _PhysicsProcess(double delta)
	{
		base._PhysicsProcess(delta);

		// Only the server has players here, and a fall is a frag it calls like any other.
		foreach (Node3D player in _players.Values)
		{
			if (player.GlobalPosition.Y < FallLimit)
			{
				Frag.Raise(player.GetNode<ForgeEntity>("Forge Entity"), new Frag(null, null));
			}
		}
	}

	/// <inheritdoc/>
	public override void _UnhandledInput(InputEvent @event)
	{
		base._UnhandledInput(@event);

		if (Menu.Visible)
		{
			return;
		}

		// Esc frees the mouse first; only a second one reaches the level's QuitScene and leaves the match.
		if (@event.IsActionPressed("ui_cancel") && Input.MouseMode == Input.MouseModeEnum.Captured)
		{
			Input.MouseMode = Input.MouseModeEnum.Visible;
			GetViewport().SetInputAsHandled();
		}
		else if (@event is InputEventMouseButton { Pressed: true } && Input.MouseMode != Input.MouseModeEnum.Captured)
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
			GetViewport().SetInputAsHandled();
		}
	}

	/// <summary>
	/// Hosts a session with a player on this machine. Connected to the menu's Host button.
	/// </summary>
	public void Host()
	{
		if (Status.Text == Joining)
		{
			return;
		}

		if (!CheckName())
		{
			return;
		}

		// This machine's player is one of them.
		Session.MaxClients = (int)PlayersField.Value - 1;

		if (Session.Host() != Error.Ok)
		{
			Status.Text = $"Couldn't host on port {Session.Port}.";
			return;
		}

		Play();
		SpawnPlayer(PeerId.Server.Value);
		NamePlayer(_players[PeerId.Server.Value], NameField.Text);
	}

	/// <summary>
	/// Hosts a session with nobody playing on this machine. Connected to the menu's Dedicated button, and run on its
	/// own when the game is started with <c>-- --dedicated</c>.
	/// </summary>
	public void HostDedicated()
	{
		if (Status.Text == Joining)
		{
			return;
		}

		Session.MaxClients = (int)PlayersField.Value;

		if (Session.Host(dedicated: true) != Error.Ok)
		{
			Status.Text = $"Couldn't host on port {Session.Port}.";
			return;
		}

		Menu.Visible = false;
	}

	/// <summary>
	/// Joins the session at the address typed in. Connected to the menu's Join button.
	/// </summary>
	public void Join()
	{
		if (Status.Text == Joining)
		{
			return;
		}

		if (!CheckName())
		{
			return;
		}

		string address = Address.Text.Trim();

		if (Session.Join(address.Length > 0 ? address : "127.0.0.1") != Error.Ok)
		{
			Status.Text = "Couldn't start joining.";
			return;
		}

		Status.Text = Joining;
	}

	private static int NumberOf(Node3D player)
	{
		return player.GetMeta(NumberMeta).AsInt32();
	}

	private static bool IsValidName(string name)
	{
		return name.Length is > 0 and <= MaxNameLength
			&& name.All(x => char.IsAsciiLetterOrDigit(x) || x is ' ' or '_' or '-');
	}

	// An empty name is fine, and goes by its number; anything else typed has to be a name the server takes.
	private bool CheckName()
	{
		string name = NameField.Text.Trim();

		if (name.Length == 0 || IsValidName(name))
		{
			return true;
		}

		Status.Text = "A name takes letters, digits, spaces, _ and -.";
		return false;
	}

	// The server checks the name again, since a client can't be trusted, and numbers one already taken. A player not
	// named yet goes by Player and its number, so that's taken too.
	private void NamePlayer(Node3D player, string requested)
	{
		int number = NumberOf(player);
		string name = requested.Trim();
		name = IsValidName(name) ? name : $"Player {number}";
		string unique = name;
		int copy = 1;

		while (_players.Values
			.Select(NumberOf)
			.Any(x => x != number && string.Equals(NameOf(x), unique, StringComparison.OrdinalIgnoreCase)))
		{
			string suffix = $" {++copy}";
			unique = name[..Math.Min(name.Length, MaxNameLength - suffix.Length)] + suffix;
		}

		_names[number] = unique;
		SendNames();
	}

	private void SendNames()
	{
		Rpc(MethodName.ReceiveNames, new global::Godot.Collections.Dictionary<int, string>(_names));
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void RequestName(string name)
	{
		// One name a connection, so a client can't make the server send everyone the names again and again.
		if (Multiplayer.IsServer()
			&& _players.TryGetValue(Multiplayer.GetRemoteSenderId(), out Node3D? player)
			&& !_names.ContainsKey(NumberOf(player)))
		{
			NamePlayer(player, name);
		}
	}

	// An RPC has to be an instance method, though this one only fills the static names.
#pragma warning disable CA1822, S2325
	[Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	private void ReceiveNames(global::Godot.Collections.Dictionary<int, string> names)
	{
		_names.Clear();

		foreach ((int number, string name) in names)
		{
			_names[number] = name;
		}
	}
#pragma warning restore CA1822, S2325

	private void Play()
	{
		Menu.Visible = false;

		if (DisplayServer.GetName() != "headless")
		{
			Input.MouseMode = Input.MouseModeEnum.Captured;
		}
	}

	private void SpawnPlayer(int peer)
	{
		int number = Enumerable.Range(1, MostPlayers).First(x => _players.Values.All(p => NumberOf(p) != x));
		Node3D player = PlayerScene.Instantiate<Node3D>();
		player.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = peer;
		player.GetNode<ForgeAttributeSet>("Forge Entity/Arena Attributes").InitialAttributeValues!["Number"] =
			new AttributeValues(number, 0, 99);
		player.Name = $"Player {number}";
		player.SetMeta(NumberMeta, number);

		// Furthest from everyone already in, so a peer doesn't spawn inside someone.
		Vector3 spawn = FurthestSpawn(GetTree(), [.. _players.Values.Select(x => x.GlobalPosition)]);
		player.Position = Spawned.ToLocal(spawn);
		_players[peer] = player;
		Spawned.AddChild(player);
	}

	private void OnPortChanged(double port)
	{
		Session.Port = (int)port;
	}

	private void OnPeerJoined(long peerId)
	{
		SpawnPlayer((int)peerId);
	}

	private void OnPeerLeft(long peerId)
	{
		if (_players.Remove(peerId, out Node3D? player))
		{
			_names.Remove(NumberOf(player));
			SendNames();
			player.QueueFree();
		}
	}

	private void OnConnected()
	{
		Play();
		Status.Text = string.Empty;
		RpcId(PeerId.Server.Value, MethodName.RequestName, NameField.Text);
	}

	private void OnRefused(int reason)
	{
		Status.Text = $"The server refused to let this game in: {(RefusalReason)reason}.";
	}

	// Joining made mirrors of the level's dummies for good, so the menu comes back on a fresh level.
	private void OnDisconnected()
	{
		LastAddress = Address.Text;
		LastPort = PortField.Value;
		LastPlayers = PlayersField.Value;
		LastName = NameField.Text;
		LastStatus = Status.Text switch
		{
			Joining => "Couldn't reach the server.",
			"" => "The connection to the server ended.",
			_ => Status.Text,
		};

		CallDeferred(MethodName.ReloadLevel);
	}

	private void ReloadLevel()
	{
		// The game is a child of the level, so the level is what Main reloads.
		Node level = GetParent();

		if (level.GetParent() is Main main)
		{
			main.ChangeScene(level.SceneFilePath);
		}
		else
		{
			GetTree().ReloadCurrentScene();
		}
	}
}
