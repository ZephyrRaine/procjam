namespace PROCJAM;

using System;
using Godot;

public partial class Mutagen : SimpleButton
{
  [Export] SpecieModifier _modifier;
  public SpecieModifier Modifier => _modifier;
  [Export] Label _label;
  [Export] TextureRect _colorTexture;

  static Resource _arrowCursor;
  static Resource _pipetteCursor;

  public static Mutagen Selected;

  private static Vector2 _pipetteCenter = new(0, 32);

  public static void DisplayCursorAspect(bool isPipette)
  {

    if (isPipette)
    {
      Input.SetCustomMouseCursor(_pipetteCursor, Input.CursorShape.Arrow, _pipetteCenter);
    }
    else
    {
      Input.SetCustomMouseCursor(_arrowCursor, Input.CursorShape.Arrow, Vector2.Zero);

    }

  }

  public override void _Ready()
  {
    if (_modifier != null)
    {
      _arrowCursor = GD.Load("res://assets/sprites/cursor.png");
      _pipetteCursor = GD.Load("res://assets/sprites/cursor_pipette.png");
      _colorTexture.Modulate = _modifier.DisplayColor;
      MouseEntered += OnMouseEnter;
      MouseExited += OnMouseExit;
    }
  }

  private void OnMouseEnter()
  {
    _label.Text = _modifier.DisplayName;
    DisplayCursorAspect(true);
  }

  private void OnMouseExit()
  {
    if (_label.Text == _modifier.DisplayName && Selected == null)
    {
      _label.Text = "...";
      DisplayCursorAspect(false);
    }
  }

  public override void _GuiInput(InputEvent @event)
  {
    if (@event is InputEventMouseButton button && @event.IsPressed() && button.ButtonIndex is MouseButton.Left)
    {
      Selected = this;
      OnClick?.Invoke();
    }

  }
}
