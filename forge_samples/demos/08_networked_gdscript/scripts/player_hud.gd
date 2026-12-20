extends CanvasLayer
## Shows this machine's player's abilities and tags, whichever entity the session names its local player.

@export var session: ForgeNetworkSession
@export var projectile_ability: ForgeAbilityData
@export var dash_ability: ForgeAbilityData
@export var shield_ability: ForgeAbilityData
@export var thorns_ability: ForgeAbilityData
@export var skill_1_view: Control
@export var skill_2_view: Control
@export var skill_3_view: Control
@export var skill_4_view: Control
@export var tags_view: Label

var _player: ForgeEntity
var _abilities: Array[ForgeAbilityData] = []
var _views: Array[Control] = []
var _handles: Array[ForgeAbilityHandle] = []


func _ready() -> void:
	visible = false
	_abilities = [projectile_ability, dash_ability, shield_ability, thorns_ability]
	_views = [skill_1_view, skill_2_view, skill_3_view, skill_4_view]
	session.LocalPlayerChanged.connect(_on_local_player_changed)


func _process(_delta: float) -> void:
	if _player == null:
		return

	for i in _abilities.size():
		# A client grants its player's abilities as the session starts predicting it, a moment after it appears.
		if _handles[i] == null:
			_handles[i] = _player.GetAbility(_abilities[i])
		if _handles[i] != null:
			_views[i].show_ability(_handles[i])

	tags_view.text = "\n".join(_player.GetTags())


func _on_local_player_changed(player: Node) -> void:
	_player = player as ForgeEntity
	_handles = [null, null, null, null]
	visible = _player != null
