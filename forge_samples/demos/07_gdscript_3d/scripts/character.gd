extends CharacterBody3D
## The player: moves with WASD, aims at the mouse, and drives four Forge abilities.

const SPEED := 5.0
const FLOOR_LAYER := 1

@export var projectile_ability: ForgeAbilityData
@export var dash_ability: ForgeAbilityData
@export var shield_ability: ForgeAbilityData
@export var thorns_ability: ForgeAbilityData
@export var projectile_view: Control
@export var dash_view: Control
@export var shield_view: Control
@export var thorns_view: Control
@export var tags_view: Label

var _entity: ForgeEntity
var _projectile: ForgeAbilityHandle
var _dash: ForgeAbilityHandle
var _shield: ForgeAbilityHandle
var _thorns: ForgeAbilityHandle


func _ready() -> void:
	_entity = get_node("%Forge Entity")
	_projectile = _entity.GetAbility(projectile_ability)
	_dash = _entity.GetAbility(dash_ability)
	_shield = _entity.GetAbility(shield_ability)
	_thorns = _entity.GetAbility(thorns_ability)


func _process(_delta: float) -> void:
	if Input.is_action_just_pressed("skill_1"):
		_projectile.TryActivate(null, _get_mouse_direction())
	if Input.is_action_just_pressed("skill_2"):
		_dash.TryActivate(null, _get_mouse_direction())
	if Input.is_action_just_pressed("skill_3"):
		if _shield.IsActive:
			_shield.Cancel()
		else:
			_shield.TryActivate(null, null)

	projectile_view.show_ability(_projectile)
	dash_view.show_ability(_dash)
	shield_view.show_ability(_shield)
	thorns_view.show_ability(_thorns)
	tags_view.text = "\n".join(_entity.GetTags())


func _physics_process(_delta: float) -> void:
	# The dash owns this tag while it runs, so its velocity isn't overwritten by input.
	if not _entity.HasTag("movement.block"):
		var input := Input.get_vector("move_left", "move_right", "move_up", "move_down")
		velocity = (transform.basis * Vector3(input.x, 0, input.y)).normalized() * SPEED
	move_and_slide()


func _get_mouse_direction() -> Vector3:
	var camera := get_viewport().get_camera_3d()
	var mouse := get_viewport().get_mouse_position()
	var origin := camera.project_ray_origin(mouse)
	var query := PhysicsRayQueryParameters3D.create(origin, origin + camera.project_ray_normal(mouse) * 1000.0)
	query.collision_mask = FLOOR_LAYER
	var hit := get_world_3d().direct_space_state.intersect_ray(query)
	if hit.is_empty():
		return Vector3.ZERO
	return (hit.position - global_position).normalized()
