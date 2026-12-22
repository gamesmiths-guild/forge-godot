extends Node
## Hosts, joins or runs a dedicated server, from the menu or the command line, spawns a player for every peer, and
## points the camera at this machine's player.

const MOST_PLAYERS := 20
const SERVER_PEER := 1
const JOINING := "Joining..."

# Kept across the reload a disconnect makes.
static var _last_address := ""
static var _last_port := 0.0
static var _last_players := 0.0
static var _last_status := ""
static var _arguments_read := false

@export var session: ForgeNetworkSession
@export var player_scene: PackedScene
@export var spawned: Node3D
@export var camera: Node3D
@export var menu: Control
@export var address: LineEdit
@export var status: Label
@export var port_field: SpinBox
@export var players_field: SpinBox

var _players := {}
var _spawns: Array[Vector3] = []


func _ready() -> void:
	# The first player stands where the Statescript demo's does, and the others beside it, in two rows of ten.
	for i in MOST_PLAYERS:
		var side := -2 if i % 2 == 0 else 2
		_spawns.append(Vector3((((i % 10) + 1) >> 1) * side, 0, 7 + 2 * floori(i / 10.0)))

	session.PeerJoined.connect(_on_peer_joined)
	session.PeerLeft.connect(_on_peer_left)
	session.Connected.connect(_on_connected)
	session.Refused.connect(_on_refused)
	session.Disconnected.connect(_on_disconnected)
	session.LocalPlayerChanged.connect(_on_local_player_changed)
	session.SpawnParent = spawned

	if not _last_address.is_empty():
		address.text = _last_address
	port_field.value_changed.connect(_on_port_changed)
	port_field.value = _last_port if _last_port > 0 else float(session.Port)
	session.Port = int(port_field.value)
	if _last_players > 0:
		players_field.value = _last_players
	status.text = _last_status
	_last_status = ""

	if _arguments_read:
		return
	_arguments_read = true

	var arguments := OS.get_cmdline_user_args()
	for argument in arguments:
		if argument.begins_with("--port="):
			port_field.value = int(argument.get_slice("=", 1))
		elif argument.begins_with("--max-players="):
			players_field.value = int(argument.get_slice("=", 1))

	if "--dedicated" in arguments:
		host_dedicated.call_deferred()
		return

	for argument in arguments:
		if argument == "--host":
			host.call_deferred()
		elif argument.begins_with("--join"):
			if "=" in argument:
				address.text = argument.get_slice("=", 1)
			join.call_deferred()


func host() -> void:
	if status.text == JOINING:
		return

	# This machine's player is one of them.
	session.MaxClients = int(players_field.value) - 1
	if session.Host(false) != OK:
		status.text = "Couldn't host on port %d." % session.Port
		return
	menu.visible = false
	_spawn_player(SERVER_PEER)


func host_dedicated() -> void:
	if status.text == JOINING:
		return

	session.MaxClients = int(players_field.value)
	if session.Host(true) != OK:
		status.text = "Couldn't host on port %d." % session.Port
		return
	menu.visible = false


func join() -> void:
	if status.text == JOINING:
		return

	var server := address.text.strip_edges()
	if session.Join(server if not server.is_empty() else "127.0.0.1") != OK:
		status.text = "Couldn't start joining."
		return
	status.text = JOINING


func _spawn_player(peer: int) -> void:
	var player := player_scene.instantiate() as Node3D
	(player.get_node("Forge Entity") as ForgeEntity).NetworkOwner = peer
	player.name = "Player %d" % peer
	player.position = _furthest_spawn()
	_players[peer] = player
	spawned.add_child(player)


# The spot furthest from everyone already in, wherever they walked to, so a peer doesn't spawn inside someone.
func _furthest_spawn() -> Vector3:
	var best := _spawns[0]
	var best_distance := -1.0
	for spawn in _spawns:
		var nearest := INF
		for other: Node3D in _players.values():
			nearest = minf(nearest, other.position.distance_to(spawn))
		if nearest > best_distance:
			best = spawn
			best_distance = nearest
	return best


func _on_port_changed(port: float) -> void:
	session.Port = int(port)


func _on_peer_joined(peer_id: int) -> void:
	_spawn_player(peer_id)


func _on_peer_left(peer_id: int) -> void:
	if _players.has(peer_id):
		_players[peer_id].queue_free()
		_players.erase(peer_id)


func _on_connected() -> void:
	menu.visible = false
	status.text = ""


func _on_refused(reason: int) -> void:
	status.text = "The server refused to let this game in (reason %d)." % reason


# Joining made mirrors of the level's dummies for good, so the menu comes back on a fresh level.
func _on_disconnected() -> void:
	_last_address = address.text
	_last_port = port_field.value
	_last_players = players_field.value
	match status.text:
		JOINING:
			_last_status = "Couldn't reach the server."
		"":
			_last_status = "The connection to the server ended."
		_:
			_last_status = status.text
	_reload_level.call_deferred()


func _reload_level() -> void:
	var main := owner.get_parent()
	if main.has_method("ChangeScene"):
		main.ChangeScene(owner.scene_file_path)
	else:
		get_tree().reload_current_scene()


func _on_local_player_changed(player: Node) -> void:
	var target: Node3D = player.get_parent() if player != null else null
	camera.Target = target
	# The rig stops processing on ready with no target, which is how this level starts.
	camera.set_process(target != null)
	if target != null:
		camera.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
		camera.global_position = target.global_position
