extends ProgressBar
## Shows one of the entity's attributes, read every frame so it follows a correction as well as a change.

@export var label: Label
@export var attribute := "Health"

var _entity: ForgeEntity
var _key: String


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_entity = get_parent().get_node("%Forge Entity")
	_key = "CharacterAttributes." + attribute


func _process(_delta: float) -> void:
	var current := _entity.GetAttributeValue(_key)
	var maximum := _entity.GetAttributeMax(_key)
	value = float(current) / maximum * 100.0
	label.text = "%d/%d" % [current, maximum]
