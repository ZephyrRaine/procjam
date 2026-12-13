namespace PROCJAM;

using Godot;
public partial class Simulation : Node
{

  [Export] public Camera3D Camera3D;
  public void CheckMouseInteraction()
  {

  }
  public void SetResolution(int size)
  {
    _simulationParams.Width = size;
    _simulationParams.Height = size;
    _diffusionParams = GetDefaultDiffusionParams(size, size);
    var scale_factor = size / 1024f;
    MeshInstance.Scale = new Vector3(scale_factor, 1f, scale_factor);
  }

  public override void _Input(InputEvent @event)
  {
    if (!IsRunning)
    {
      return;
    }

    // Mouse in viewport coordinates.
    if (@event is InputEventMouseButton eventMouseButton && eventMouseButton.Pressed)
    {
      if (eventMouseButton.ButtonIndex is not MouseButton.Left and not MouseButton.Right and not MouseButton.Middle)
      {
        return;
      }
      var view_port_size = SubViewPort2d.GetVisibleRect().Size;

      Vector2 mousePos;
      if (!_debugPostProcess)
      {
        mousePos = ((eventMouseButton.Position - new Vector2(view_port_size.X / 2.0f, view_port_size.Y / 2.0f)) / (Camera.Zoom)) + Camera.Position;
        mousePos += new Vector2(_simulationParams.Width * 0.5f, _simulationParams.Height * 0.5f);

      }
      else
      {
        var local = Camera3D.GetViewport().GetMousePosition();
        var origin = Camera3D.ProjectRayOrigin(local);
        var direction = Camera3D.ProjectRayNormal(local);

        var p = new Plane(Vector3.Up, 0.1f * 0.5f);
        var v = p.IntersectsRay(origin, direction);

        if (!v.HasValue)
        {
          return;
        }
        var center = MeshInstance.ToLocal(v.Value)
          / MeshInstance.GetAabb().Size + new Vector3(0.5f, 0.5f, 0.5f);
        if (center.X < 0 || center.X > 1 || center.Z < 0 || center.Z > 1)
        {
          return;
        }
        mousePos = new Vector2(center.X * _simulationParams.Width, center.Z * _simulationParams.Height);
      }

      if (eventMouseButton.ButtonIndex == MouseButton.Left)
      {
        if (PetriDish.Selected != null)
        {
          if (PetriDish.Selected.isFood)
          {
            _foodManager.TryAddAt(mousePos);
          }
          else
          {
            var specie_id = PetriDish.Selected.specie_id;
            var spawn = new SpawnNest() { Position = mousePos, NumAgents = FoodSettings.StartAgents, SpeciesIndex = (uint)specie_id, Infinite = false };
            _foodManager.TryAddAt(spawn.Position, spawn.NumAgents, spawn.Infinite, spawn.SpeciesIndex);
          }
          PetriDish.Selected = null;
          Mutagen.DisplayCursorAspect(false);
        }
      }
      else if (eventMouseButton.ButtonIndex == MouseButton.Right)
      {
        _foodManager.RemoveAt(mousePos);
      }

      // if (eventMouseButton.ButtonIndex == MouseButton.Right)
      // {
      //   _foodManager.RemoveAt(mousePos);
      // }
      // else if (eventMouseButton.ButtonIndex == MouseButton.Left)
      // {
      //   _foodManager.TryAddAt(mousePos);
      // }
      // else if (eventMouseButton.ButtonIndex == MouseButton.Middle)
      // {
      //   var spawn = new SpawnNest() { Position = mousePos, NumAgents = FoodSettings.StartAgents, SpeciesIndex = 2, Infinite = true };
      //   _foodManager.TryAddAt(spawn.Position, spawn.NumAgents, spawn.Infinite, spawn.SpeciesIndex);
      // }
    }
  }
}
