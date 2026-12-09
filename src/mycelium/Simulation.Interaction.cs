namespace PROCJAM;

using Godot;

public partial class Simulation : Node
{
  public void CheckMouseInteraction()
  {

  }
  public override void _Input(InputEvent @event)
  {
    // Mouse in viewport coordinates.
    if (@event is InputEventMouseButton eventMouseButton)
    {
      if (eventMouseButton.ButtonIndex is not MouseButton.Left and not MouseButton.Right)
      {
        return;
      }
      var view_port_size = SubViewPort2d.GetVisibleRect().Size;

      var mousePos = ((eventMouseButton.Position - new Vector2(view_port_size.X / 2.0f, view_port_size.Y / 2.0f)) / (Camera.Zoom)) + Camera.Position;
      mousePos += new Vector2(_simulationParams.Width * 0.5f, _simulationParams.Height * 0.5f);

      if (eventMouseButton.ButtonIndex == MouseButton.Right)
      {
        _foodManager.RemoveAt(mousePos);
      }
      else if (eventMouseButton.ButtonIndex == MouseButton.Left)
      {
        _foodManager.AddAt(mousePos);
      }

    }
  }
}
