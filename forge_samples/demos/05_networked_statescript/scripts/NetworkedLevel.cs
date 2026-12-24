// Copyright © Gamesmiths Guild.

using System.Collections.Generic;
using System.Linq;
using Gamesmiths.Forge.Godot.Nodes;
using Gamesmiths.Forge.Networking;
using Gamesmiths.Forge.Networking.Messages;
using Godot;

namespace Gamesmiths.Forge.Example;

/// <summary>
/// Sample 05's game: a menu to host, join or run a dedicated server, a player for every peer on the server, and the
/// camera on this machine's player.
/// </summary>
/// <remarks>
/// <para>Everything that changes the world happens on the server: it spawns the players as networked scenes, and the
/// session replicates them. A client only picks what to join and follows its own player with the
/// camera.</para>
/// <para>Started with <c>-- --host</c>, <c>-- --dedicated</c> or <c>-- --join</c> (or <c>--join=address</c>), it skips
/// the menu, which suits running several instances from the editor, each with its own arguments.
/// <c>--port=7777</c> and <c>--max-players=4</c> fill in the menu's fields.</para>
/// </remarks>
public partial class NetworkedLevel : Node
{
	private const int MostPlayers = 20;
	private const string Joining = "Joining...";

	// The first player stands where the Statescript demo's does, and the others beside it, in two rows of ten.
	private static readonly Vector3[] _spawns =
	[
		.. Enumerable.Range(0, MostPlayers)
			.Select(x => new Vector3((((x % 10) + 1) / 2) * (x % 2 == 0 ? -2 : 2), 0, 7 + (2 * (x / 10)))),
	];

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
	/// Gets or sets the camera rig that follows this machine's player.
	/// </summary>
	[Export]
	public required FollowCamera3D Camera { get; set; }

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

	private static string? LastAddress { get; set; }

	private static double? LastPort { get; set; }

	private static double? LastPlayers { get; set; }

	private static string LastStatus { get; set; } = string.Empty;

	private static bool ArgumentsRead { get; set; }

	/// <inheritdoc/>
	public override void _Ready()
	{
		base._Ready();

		Session.PeerJoined += OnPeerJoined;
		Session.PeerLeft += OnPeerLeft;
		Session.Connected += OnConnected;
		Session.Refused += OnRefused;
		Session.Disconnected += OnDisconnected;
		Session.LocalPlayerChanged += OnLocalPlayerChanged;
		Session.SpawnParent = Spawned;
		Address.Text = LastAddress ?? Address.Text;
		PortField.ValueChanged += OnPortChanged;
		PortField.Value = LastPort ?? Session.Port;

		Session.Port = (int)PortField.Value;
		PlayersField.Value = LastPlayers ?? PlayersField.Value;
		Status.Text = LastStatus;
		LastStatus = string.Empty;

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
			else if (argument.StartsWith("--join", System.StringComparison.Ordinal))
			{
				int equals = argument.IndexOf('=');
				Address.Text = equals < 0 ? Address.Text : argument[(equals + 1)..];
				CallDeferred(MethodName.Join);
			}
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

		// This machine's player is one of them.
		Session.MaxClients = (int)PlayersField.Value - 1;

		if (Session.Host() != Error.Ok)
		{
			Status.Text = $"Couldn't host on port {Session.Port}.";
			return;
		}

		Menu.Visible = false;
		SpawnPlayer(PeerId.Server.Value);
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

		string address = Address.Text.Trim();

		if (Session.Join(address.Length > 0 ? address : "127.0.0.1") != Error.Ok)
		{
			Status.Text = "Couldn't start joining.";
			return;
		}

		Status.Text = Joining;
	}

	private void SpawnPlayer(int peer)
	{
		Node3D player = PlayerScene.Instantiate<Node3D>();
		player.GetNode<ForgeEntity>("Forge Entity").NetworkOwner = peer;
		player.Name = $"Player {peer}";

		// The spot furthest from everyone already in, wherever they walked to, so a peer doesn't spawn inside someone.
		player.Position = _spawns
			.MaxBy(x => _players.Values.Select(p => p.Position.DistanceTo(x)).DefaultIfEmpty(float.MaxValue).Min());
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
			player.QueueFree();
		}
	}

	private void OnConnected()
	{
		Menu.Visible = false;
		Status.Text = string.Empty;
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
		if (GetParent() is Main main)
		{
			main.ChangeScene(SceneFilePath);
		}
		else
		{
			GetTree().ReloadCurrentScene();
		}
	}

	private void OnLocalPlayerChanged(Node? player)
	{
		Node3D? target = player?.GetParent<Node3D>();
		Camera.Target = target;

		// The rig stops processing on ready with no target, which is how this level starts.
		Camera.SetProcess(target is not null);

		if (target is not null)
		{
			Camera.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
			Camera.GlobalPosition = target.GlobalPosition;
		}
	}
}
