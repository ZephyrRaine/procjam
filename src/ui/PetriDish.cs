namespace PROCJAM;

using System;
using System.Linq;
using System.Net.Mail;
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
  [Export] private Label _petriDesc;
  private string defaultDesc;
  [Export] private string _displayName;


  public override void _Ready()
  {
    MouseEntered += OnMouseEnter;
    MouseExited += OnMouseExit;

    _resetButton?.OnClick += Reset;
    _resetButton?.Visible = false;

    defaultDesc = _petriDesc != null ? _petriDesc.Text : string.Empty;
    GD.Seed("I love mushrooms".Hash());

  }
  private void OnMouseEnter()
  {
    if (Simulation != null && Simulation.IsRunning)
    {
      Mutagen.DisplayCursorAspect(true);
    }
    ShowDesc();
  }

  private void OnMouseExit()
  {
    if (Simulation != null && Simulation.IsRunning && Selected == null)
    {
      Mutagen.DisplayCursorAspect(false);
    }
    _petriDesc?.Text = defaultDesc;
  }

  public override void _GuiInput(InputEvent @event)
  {
    if (@event is InputEventMouseButton eventMouseButton && @event.IsPressed() && eventMouseButton.ButtonIndex is MouseButton.Left)
    {
      // if eventMouseButton.ButtonIndex == MouseButton.Left
      if (Simulation == null || !Simulation.IsRunning)
      {
        if (Mutagen.Selected != null && !isFood)
        {
          TryAddModifier(Mutagen.Selected.Modifier);
          Mutagen.Selected = null;
          Mutagen.DisplayCursorAspect(false);
          _resetButton?.Visible = true;
          ShowDesc();
        }
      }
      else
      {
        Selected = this;
      }
      OnClick?.Invoke();
    }
  }

  public void UpdateDisplayOnSimuRun(bool run)
  {
    _resetButton?.Visible = !run && Modifiers.Count > 0;
    if (isFood)
    {
      Visible = run;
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
    ShowDesc();
  }

  private void ShowDesc()
  {
    if (_petriDesc != null)
    {
      _petriDesc.Text = $"{_displayName}\n\n";
      Dictionary<string, int> modCounts = new Dictionary<string, int>();
      foreach (var m in Modifiers)
      {
        if (modCounts.ContainsKey(m.DisplayName))
          modCounts[m.DisplayName]++;
        else
          modCounts.Add(m.DisplayName, 1);
      }
      foreach (var pair in modCounts)
      {
        _petriDesc.Text += $"{pair.Key}\n____{pair.Value} cc\n\n";
      }
    }
  }

  /// <summary> Add Modifier if it's not neutralized by another one in the list (if so, the neutralizer is removed) </summary>
  private void TryAddModifier(SpecieModifier newModif)
  {
    // food petri : returns
    if (isFood)
    {
      return;
    }

    // no one can neutralize it: add
    if (newModif.Neutralized == string.Empty)
    {
      AddModifier(newModif);
    }
    else
    {
      foreach (var m in Modifiers)
      {
        // NEutralizer found : remove it and return (no add)
        if (newModif.Neutralized == m.DisplayName)
        {
          Modifiers.Remove(m);
          _dropRoot.FindChild($"{newModif.Neutralized}*", false, false)?.QueueFree();
          return;
        }
      }
      // If no neutralizer, add
      AddModifier(newModif);
    }
  }

  private void AddModifier(SpecieModifier newModif)
  {
    var petriDrop = GD.Load<PackedScene>("res://src/ui/PetriDrop.tscn");
    var drop = (TextureRect)petriDrop.Instantiate();
    _dropRoot.AddChild(drop);
    drop.Name = Mutagen.Selected.Modifier.DisplayName;
    drop.Modulate = Mutagen.Selected.Modifier.DisplayColor;
    drop.Position = new Vector2(GD.RandRange(60, 170), GD.RandRange(60, 120));
    drop.Scale = new Vector2(GD.Randi() % 2 == 0 ? 1 : -1, GD.Randi() % 2 == 0 ? 1 : -1);
    Modifiers.Add(newModif);
  }
}
