extends ForgeAbilityScript
## Logs what a GDScriptAbilityBehavior runs, and what the GDScript API returns, into its owner's "log" meta.

@export var effect: ForgeEffectData

var _entity: ForgeEntity
var _effect: ForgeActiveEffect
var _subscriptions: Array[ForgeSubscription] = []


func _on_started(context: ForgeAbilityContext) -> void:
	_entity = context.Owner
	_log("started level=%d committed=%s data=%s" % [context.Level, context.CommitAbility(), context.Data])
	_log("health=%d max=%d" % [
		_entity.GetAttributeValue("TestScriptAttributes.Health"),
		_entity.GetAttributeMax("testscriptattributes.health"),
	])
	_log("damageable=%s burning=%s" % [_entity.HasTag("trait.damageable"), _entity.HasTag("effect.fire")])
	_effect = context.ApplyEffect(effect, _entity)
	_log("effect valid=%s stacks=%d" % [_effect.IsValid, _effect.StackCount])
	_subscriptions = [
		_entity.SubscribeAttribute("TestScriptAttributes.Health", _on_health_changed),
		_entity.SubscribeEvent("event.damage.taken", _on_damage_taken),
	]


func _on_update(_delta: float) -> void:
	_log("update")


func _on_fixed_update(_delta: float) -> void:
	_log("fixed_update")


func _on_ended(_context: ForgeAbilityContext) -> void:
	_effect.Remove()
	for subscription in _subscriptions:
		subscription.Cancel()
	_log("ended effect valid=%s" % _effect.IsValid)


func _on_health_changed(value: int, change: int) -> void:
	_log("health %d %+d" % [value, change])


func _on_damage_taken(source: ForgeEntity, target: ForgeEntity, magnitude: float, payload: Variant) -> void:
	_log("damage taken self=%s target=%s magnitude=%s payload=%s" % [source == _entity, target, magnitude, payload])


func _log(entry: String) -> void:
	var entries: Array = _entity.get_meta("log", [])
	entries.append(entry)
	_entity.set_meta("log", entries)
