extends ForgeAbilityScript
## Dashes in the direction the ability was activated with, through enemies.

const DURATION := 0.25
const SPEED := 20.0
const ENEMY_LAYER := 1

var _context: ForgeAbilityContext
var _body: CharacterBody3D
var _collision_mask: int
var _time_left := DURATION


func _on_started(context: ForgeAbilityContext) -> void:
	_body = context.Owner.get_parent()
	_collision_mask = _body.collision_mask
	if not context.CommitAbility():
		context.End()
		return

	_context = context
	_body.collision_mask &= ~ENEMY_LAYER
	# The aim can land on a body above the floor, and there is no gravity to bring the player back down.
	_body.velocity = ((context.Data as Vector3) * Vector3(1, 0, 1)).normalized() * SPEED


func _on_update(delta: float) -> void:
	# The first call comes on the frame the dash starts, which does not count.
	if _time_left <= 0:
		_context.End()
	_time_left -= delta


func _on_ended(_ended: ForgeAbilityContext) -> void:
	_body.collision_mask = _collision_mask
