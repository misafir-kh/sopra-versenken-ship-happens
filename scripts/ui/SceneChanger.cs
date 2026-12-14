using Godot;

namespace SopraVersenken.UI;

/// <summary>
/// Switches the active Godot scene to <see cref="TargetScene"/> when this button is pressed.
/// </summary>
public partial class SceneChanger : Button
{
	/// <summary>
	/// Gets or sets the target scene path or UID loaded on button press.
	/// </summary>
	[Export(PropertyHint.File, "*.tscn")]
	public string TargetScene { get; set; } = string.Empty;

	/// <summary>
	/// Connects the button's pressed signal to the scene transition handler.
	/// </summary>
	public override void _Ready()
	{
		Pressed += ChangeScene;
	}

	private void ChangeScene()
	{
		if (!string.IsNullOrWhiteSpace(TargetScene))
		{
			GetTree().ChangeSceneToFile(TargetScene);
		}
	}
}
