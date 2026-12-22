extends Node3D
## A projectile that damages the first character it hits, less the farther it flew.

@export var collision_area: Area3D
## The projectile's own entity, the source of the damage it deals.
@export var entity: ForgeEntity
@export var damage_effect: ForgeEffectData

var _speed := 1.0
var _direction := Vector3.FORWARD
var _launch_position := Vector3.ZERO
var _shooter: ForgeEntity


func _ready() -> void:
	collision_area.body_entered.connect(_on_hit)
	collision_area.area_entered.connect(_on_hit)


func launch(direction: Vector3, speed: float, shooter: ForgeEntity) -> void:
	_direction = Vector3(direction.x, 0, direction.z).normalized()
	_speed = speed
	_shooter = shooter
	_launch_position = global_position


func _process(delta: float) -> void:
	global_translate(_direction * _speed * delta)


func _on_hit(other: Node3D) -> void:
	if not other is CharacterBody3D or other == _shooter.get_parent():
		return

	var target := other.get_node_or_null("%Forge Entity") as ForgeEntity
	if target != null:
		var falloff := clampf(1.0 - global_position.distance_to(_launch_position) / 10.0, 0.1, 1.0)
		damage_effect.CreateEffect(_shooter, entity, 1).ApplyTo(target, falloff)
	queue_free()
