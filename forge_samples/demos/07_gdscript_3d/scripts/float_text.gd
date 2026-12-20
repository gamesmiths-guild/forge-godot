extends Sprite3D
## A number that floats up from where a cue played, then goes away.

@export var timer: Timer
@export var label: Label


func _ready() -> void:
	timer.timeout.connect(queue_free)
	label.label_settings = label.label_settings.duplicate()


func _process(delta: float) -> void:
	position.y += delta


func set_text(text: String) -> void:
	label.text = text


func set_color(color: Color) -> void:
	label.label_settings.font_color = color
