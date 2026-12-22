extends CharacterBody3D
## An enemy that walks to the player and attacks while the player is in range.

const SPEED := 2.0

@export var attack_ability: ForgeAbilityData
@export var attack_range: Area3D

var _entity: ForgeEntity
var _player: Node3D
var _player_entity: ForgeEntity
var _attack: ForgeAbilityHandle


func _ready() -> void:
	_entity = get_node("%Forge Entity")
	_player = get_node("%Player")
	_player_entity = _player.get_node("%Forge Entity")
	_attack = _entity.GetAbility(attack_ability)
	_entity.SubscribeAttribute("CharacterAttributes.Health", _on_health_changed)


func _process(_delta: float) -> void:
	if _player in attack_range.get_overlapping_bodies():
		_attack.TryActivate(_player_entity, null)


func _physics_process(_delta: float) -> void:
	if _entity.HasTag("movement.block"):
		return

	var to_player := _player.global_position - global_position
	to_player.y = 0
	if to_player == Vector3.ZERO:
		return

	velocity = to_player.normalized() * SPEED
	move_and_slide()


func _on_health_changed(value: int, _change: int) -> void:
	if value <= 0:
		queue_free()
