namespace PROCJAM;

using System;
using Godot;

public partial class PetriDish : SimpleButton
{
  public List<SpecieModifier> Modifiers = new List<SpecieModifier>();

  public Simulation Simulation { get; set; }

  public static PetriDish Selected;
  public int specie_id;

  [Export] public bool isFood = false;
  [Export] private Control _dropRoot;
  [Export] private SimpleButton _resetButton;


  public override void _Ready()
  {
    MouseEntered += OnMouseEnter;
    MouseExited += OnMouseExit;

    _resetButton?.OnClick += Reset;
    _resetButton?.Visible = false;

    GD.Seed("I love mushrooms".Hash());
  }
  private void OnMouseEnter()
  {
    if (Simulation != null && Simulation.IsRunning)
    {
      Mutagen.DisplayCursorAspect(true);
    }

  }

  private void OnMouseExit()
  {
    if (Simulation != null && Simulation.IsRunning && Selected == null)
    {
      Mutagen.DisplayCursorAspect(false);
    }
  }
  public override void _GuiInput(InputEvent @event)
  {
    if (@event is InputEventMouseButton eventMouseButton && @event.IsPressed())
    {
      // if eventMouseButton.ButtonIndex == MouseButton.Left
      if (Simulation == null || !Simulation.IsRunning)
      {
        if (Mutagen.Selected != null)
        {
          var petriDrop = GD.Load<PackedScene>("res://src/ui/PetriDrop.tscn");
          var drop = (TextureRect)petriDrop.Instantiate();
          _dropRoot.AddChild(drop);
          drop.Modulate = Mutagen.Selected.Modifier.DisplayColor;
          drop.Position = new Vector2(GD.RandRange(60, 170), GD.RandRange(60, 120));
          drop.Scale = new Vector2(GD.Randi() % 2 == 0 ? 1 : -1, GD.Randi() % 2 == 0 ? 1 : -1);

          Modifiers.Add(Mutagen.Selected.Modifier);
          Mutagen.Selected = null;
          Mutagen.DisplayCursorAspect(false);
          _resetButton?.Visible = true;
        }
      }
      else
      {
        Selected = this;
      }
      OnClick?.Invoke();
    }
  }

  public void Reset()
  {
    Modifiers.Clear();
    if (_dropRoot != null)
    {
      foreach (var child in _dropRoot.GetChildren())
      {
        _dropRoot.RemoveChild(child);
        child.QueueFree();
      }
    }
    _resetButton?.Visible = false;
  }
}
