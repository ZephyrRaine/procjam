namespace PROCJAM;

using System;
using Godot;

public partial class PetriDish : SimpleButton
{
	public List<SpecieModifier> Modifiers = new List<SpecieModifier>();

	public override void _Ready()
	{
		MouseEntered += OnMouseEnter;
		MouseExited += OnMouseExit;

		GD.Seed("I love mushrooms".Hash());
	}
	private void OnMouseEnter()
	{
	}

	private void OnMouseExit()
	{
	}
	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton && @event.IsPressed())
		{
			if (Mutagen.Selected != null)
			{
				var petriDrop = GD.Load<PackedScene>("res://src/ui/PetriDrop.tscn");
				var drop = (TextureRect)petriDrop.Instantiate();
				AddChild(drop);
				drop.Modulate = Mutagen.Selected.Modifier.DisplayColor;
				drop.Position = new Vector2(GD.RandRange(60, 170), GD.RandRange(60, 120));
				drop.Scale = new Vector2(GD.Randi() % 2 == 0 ? 1 : -1, GD.Randi() % 2 == 0 ? 1 : -1);

				Modifiers.Add(Mutagen.Selected.Modifier);
				Mutagen.Selected = null;
				Mutagen.DisplayCursorAspect(false);
			}
			OnClick?.Invoke();
		}

	}
}
