extends ForgeCueScript
## Rolls the dashing player and plays its woosh, on every screen.


func _on_execute(_handler: Node, target: ForgeEntity, _parameters: ForgeCueParameters) -> void:
	var body := target.get_parent()
	(body.get_node("AnimationPlayer") as AnimationPlayer).play("roll")
	(body.get_node("DashSfx") as AudioStreamPlayer3D).play()
