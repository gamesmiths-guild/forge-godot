extends ForgeAbilityScript
## A predicted ability: counts its physics ticks and ends itself after five, holds an event subscription it lets go
## of and takes again around a restore, and logs into its owner's "log" meta.

var ticks := 0
var counted: Array[int] = []
var _context: ForgeAbilityContext
var _subscription: ForgeSubscription


func _is_predicted() -> bool:
	return true


func _on_started(context: ForgeAbilityContext) -> void:
	_context = context
	_owner().set_meta("run", self)
	_owner().set_meta("data", context.Data)
	_subscribe()
	_log("started")


func _on_fixed_update(_delta: float) -> void:
	ticks += 1
	counted.append(ticks)
	if ticks == 5:
		_context.End()


func _on_ended(_ended_context: ForgeAbilityContext) -> void:
	_subscription.Cancel()
	_log("ended")


func _drop_run() -> void:
	_log("dropped")


func _on_restore_detach() -> void:
	_subscription.Cancel()


func _on_restore_attach() -> void:
	_subscribe()


func _subscribe() -> void:
	_subscription = _owner().SubscribeEvent("event.damage.taken", _on_damage_taken)


func _on_damage_taken(_source: ForgeEntity, _target: ForgeEntity, _magnitude: float, _payload: Variant) -> void:
	_log("hit at %d" % ticks)


func _owner() -> ForgeEntity:
	return _context.Owner


func _log(entry: String) -> void:
	var entries: Array = _owner().get_meta("log", [])
	entries.append(entry)
	_owner().set_meta("log", entries)
