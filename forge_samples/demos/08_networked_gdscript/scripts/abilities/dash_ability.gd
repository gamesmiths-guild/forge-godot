extends ForgeAbilityScript
## Rolls the player the way it aims, at 20 units a second for as long as the roll lasts, sliding along what it meets.
## Predicted: the player's client rolls at once, and the server and a correction roll the same ticks again.

const DISTANCE := 10.0
const SPEED := 20.0
# The roll animation's length, counted here so the dash lasts as long on every machine.
const DURATION := 0.2666667

var _context: ForgeAbilityContext
var _destination := Vector3.ZERO
var _time_left := 0.0


func _is_predicted() -> bool:
	return true


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	_context = context
	var owner: ForgeEntity = context.Owner
	var aim: Dictionary = context.Data
	_destination = (owner.get_parent() as Node3D).global_position + (aim.direction as Vector3) * DISTANCE
	_time_left = DURATION
	# The roll and its woosh, on every screen: a cue, since a predicted script shows things only through cues.
	owner.ExecuteCue("cue.dash")


func _on_fixed_update(delta: float) -> void:
	if _context == null:
		return

	_time_left -= delta
	if _time_left <= 0:
		_context.End()
		return

	var body := _context.Owner.get_parent() as CharacterBody3D
	var offset := _destination - body.global_position
	var step := SPEED * delta
	var arrives := offset.length() <= step
	var collision := body.move_and_collide(offset if arrives else offset.normalized() * step)
	if collision != null:
		body.move_and_collide(collision.get_remainder().slide(collision.get_normal()))
	elif arrives:
		_context.End()
