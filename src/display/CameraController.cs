using Godot;

public partial class CameraController : Camera3D
{
  private float _zoomLevel;
  public float ZoomLevel => _zoomLevel;
  private float _zoomFactor = 5f;
  private bool _isDragging;
  private float _panSpeed = 0.05f;
  public override void _Ready() => _zoomLevel = Size;
  public override void _Input(InputEvent @event)
  {
    if (_isDragging && @event is InputEventMouseMotion eventMouseMotion)
    {
      // 	_dragging = event.pressed
      // elif event is InputEventMouseMotion and _dragging:
      // 	var right := global_transform.basis.x
      // 	var up := global_transform.basis.y
      // 	position += (-right * event.relative.x + up * event.relative.y) * pan_speed
      var right = GlobalTransform.Basis.X;
      var up = GlobalTransform.Basis.Y;

      Position += ((-right * eventMouseMotion.Relative.X) + (up * eventMouseMotion.Relative.Y)) * _panSpeed;

    }

  }

  public override void _Process(double delta)
  {
    if (Input.IsActionJustPressed("zoom_in"))
    {
      SetZoomLevel(_zoomLevel - _zoomFactor);
    }
    else if (Input.IsActionJustPressed("zoom_out"))
    {
      SetZoomLevel(_zoomLevel + _zoomFactor);
    }
    else if (Input.IsActionPressed("camera_drag"))
    {
      _isDragging = true;
    }
    else if (Input.IsActionJustReleased("camera_drag"))
    {
      _isDragging = false;
    }
  }

  private void SetZoomLevel(float newZoomLevel)
  {
    _zoomLevel = Mathf.Clamp(newZoomLevel, 0.1f, 50f);
    Size = _zoomLevel;
  }
}
