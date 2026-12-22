extends ForgeAbilityScript
## Fires a projectile in the direction the ability was activated with.

@export var projectile_scene: PackedScene


func _on_started(context: ForgeAbilityContext) -> void:
	var direction: Vector3 = context.Data
	# No direction means the aim missed the floor.
	if direction == Vector3.ZERO or not context.CommitAbility():
		context.End()
		return

	var owner: ForgeEntity = context.Owner
	var body: Node3D = owner.get_parent()
	var projectile := projectile_scene.instantiate()
	body.get_parent().add_child(projectile)
	projectile.global_transform = body.global_transform.translated(direction + Vector3.UP)
	projectile.launch(direction, 10.0, owner)
	context.End()
