extends ProgressBar
## Shows one of the entity's attributes as a bar.

@export var label: Label
@export var attribute := "Health"

var _entity: ForgeEntity
var _key: String


func _ready() -> void:
	_entity = get_parent().get_node("%Forge Entity")
	_key = "CharacterAttributes." + attribute
	_entity.SubscribeAttribute(_key, _on_value_changed)
	_on_value_changed(_entity.GetAttributeValue(_key), 0)


func _on_value_changed(current: int, _change: int) -> void:
	var maximum := _entity.GetAttributeMax(_key)
	value = float(current) / maximum * 100.0
	label.text = "%d/%d" % [current, maximum]
