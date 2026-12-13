namespace PROCJAM;

using System;
using Godot;

public partial class SimpleButton : NinePatchRect
{
	[Export] protected Texture2D _texture_default;
	[Export] protected Texture2D _texture_hovered;
	public Action OnClick;

	public override void _Ready()
	{
		MouseEntered += OnMouseEnter;
		MouseExited += OnMouseExit;
	}

	public void ShowVariation(int index)
	{
		var r = RegionRect;
		r.Position = new Vector2(r.Size.X * index, r.Position.Y);
		SetRegionRect(r);
	}

	private void OnMouseEnter()
	{
		SetTexture(_texture_hovered);
	}

	private void OnMouseExit()
	{
		SetTexture(_texture_default);
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton && @event.IsPressed())
		{
			OnClick?.Invoke();
		}
	}
}
