extends ForgeCueScript
## Floats the change's magnitude above the target: red for damage, green for healing.

const DAMAGE_COLOR := Color(1, 0, 0)
const HEALING_COLOR := Color(0, 1, 0)

@export var floating_text_scene: PackedScene


func _on_execute(handler: Node, target: ForgeEntity, parameters: ForgeCueParameters) -> void:
	var body := target.get_parent() as Node3D
	if parameters == null or body == null:
		return

	var text := floating_text_scene.instantiate()
	text.set_text(str(parameters.Magnitude))
	text.set_color(DAMAGE_COLOR if parameters.Magnitude <= 0 else HEALING_COLOR)
	text.position = body.global_position + Vector3(0, 3, 0)
	handler.add_child(text)
