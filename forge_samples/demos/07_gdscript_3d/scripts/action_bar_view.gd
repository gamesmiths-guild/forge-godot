extends Control
## One slot of the action bar: an ability's cost, cooldown and whether it is active.

@export var cooldown_bar: Range
@export var cooldown_label: Label
@export var cost_label: Label
@export var key_label: Label
@export var key_text: String


func _ready() -> void:
	key_label.text = key_text


func show_ability(ability: ForgeAbilityHandle) -> void:
	var duration := ability.GetCooldownDuration()
	if duration > 0:
		var remaining := ability.GetCooldownRemaining()
		cooldown_bar.value = remaining / duration * 100.0
		cooldown_label.text = "%.1fs" % remaining

	var cost := ability.GetCost()
	if cost != 0:
		cost_label.text = str(cost)

	key_label.add_theme_color_override("font_color", Color.YELLOW if ability.IsActive else Color.BLACK)
