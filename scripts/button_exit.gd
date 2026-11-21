extends Button

func _ready() -> void:
	pressed.connect(_exit_game)

## stops and closes the game
func _exit_game() -> void:
	get_tree().quit()
