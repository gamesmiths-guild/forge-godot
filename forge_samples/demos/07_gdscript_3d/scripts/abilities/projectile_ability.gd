extends ForgeAbilityScript
## Fires a projectile in the direction the ability was activated with.

@export var projectile_scene: PackedScene


func _on_started(context: ForgeAbilityContext) -> void:
	if not context.CommitAbility():
		context.End()
		return

	var direction: Vector3 = context.Data
	var owner: ForgeEntity = context.Owner
	var projectile := projectile_scene.instantiate()
	owner.get_tree().root.add_child(projectile)
	projectile.global_transform = (owner.get_parent() as Node3D).global_transform.translated(direction + Vector3.UP)
	projectile.launch(direction, 10.0, owner)
	context.End()
