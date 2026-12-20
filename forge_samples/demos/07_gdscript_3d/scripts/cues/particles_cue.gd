extends ForgeCueScript
## Plays particles on the target: a persistent scene for as long as the effect lasts, an instant one per execution.

@export var persistent_effect_scene: PackedScene
@export var instant_effect_scene: PackedScene
## Scales the persistent particles with the cue's magnitude.
@export var update_effect_intensity := false
## The particles' speed at the lowest and the highest magnitude.
@export var intensity_speed := Vector2(1, 1)
@export var offset := Vector3.ZERO

var _effects := {}


func _on_apply(_handler: Node, target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	var parent := target.get_parent() as Node3D
	if persistent_effect_scene == null or parent == null:
		return

	var effect := persistent_effect_scene.instantiate() as Node3D
	_effects[parent] = effect
	# Covers a removal and a target freed mid-effect alike.
	effect.tree_exiting.connect(func() -> void:
		if _effects.get(parent) == effect:
			_effects.erase(parent))
	parent.add_child(effect)
	effect.translate(offset)
	_apply_intensity(effect, parameters)


func _on_update(_handler: Node, target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	var effect: Node3D = _effects.get(target.get_parent())
	if effect != null:
		_apply_intensity(effect, parameters)


func _on_remove(_handler: Node, target: ForgeEntity, _interrupted: bool) -> void:
	var effect: Node3D = _effects.get(target.get_parent())
	if effect != null:
		effect.queue_free()
		effect.get_parent().remove_child(effect)


func _on_execute(handler: Node, target: ForgeEntity, _parameters: ForgeCueParameters) -> void:
	var parent := target.get_parent() as Node3D
	if instant_effect_scene == null or parent == null:
		return

	var effect := instant_effect_scene.instantiate() as Node3D
	parent.add_child(effect)
	effect.translate(offset)
	if effect is GPUParticles3D:
		effect.emitting = false
		effect.restart()
		effect.emitting = true
		handler.get_tree().create_timer(effect.lifetime + 0.1).timeout.connect(func() -> void:
			if is_instance_valid(effect):
				effect.queue_free())


func _apply_intensity(effect: Node3D, parameters: ForgeCueParameters) -> void:
	if not update_effect_intensity or not effect is GPUParticles3D or parameters == null:
		return

	effect.amount_ratio = parameters.NormalizedMagnitude
	effect.speed_scale = lerpf(intensity_speed.x, intensity_speed.y, parameters.NormalizedMagnitude)
