using Godot;

public partial class CameraController : Control
{
  [Export] public Camera3D Camera;
  private float _zoomLevel;
  public float MinSize = 5f;
  public float MaxSize = 50f;
  public float ZoomLevel => _zoomLevel;
  private float _zoomFactor = 5f;
  private bool _isDragging;
  private float _panSpeed = 0.05f;
  public override void _Ready() => _zoomLevel = Camera.Size;
  public override void _UnhandledInput(InputEvent @event)
  {
    if (@event.IsActionPressed("camera_drag"))
    {
      _isDragging = true;
    }

    if (@event.IsActionReleased("camera_drag"))
    {
      _isDragging = false;
    }

    if (_isDragging && @event is InputEventMouseMotion eventMouseMotion)
    {
      // 	_dragging = event.pressed
      // elif event is InputEventMouseMotion and _dragging:
      // 	var right := global_transform.basis.x
      // 	var up := global_transform.basis.y
      // 	position += (-right * event.relative.x + up * event.relative.y) * pan_speed
      var right = Camera.GlobalTransform.Basis.X;
      var up = Camera.GlobalTransform.Basis.Y;
      GD.Print("yooo");

      Camera.Position += ((-right * eventMouseMotion.Relative.X) + (up * eventMouseMotion.Relative.Y)) * _panSpeed / (50f / _zoomLevel);
    }

  }

  public override void _Process(double delta)
  {
    if (Input.IsActionJustPressed("zoom_in"))
    {
      SetZoomLevel(_zoomLevel - _zoomLevel / _zoomFactor);
    }
    else if (Input.IsActionJustPressed("zoom_out"))
    {
      SetZoomLevel(_zoomLevel + _zoomLevel / _zoomFactor);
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
    _zoomLevel = Mathf.Clamp(newZoomLevel, MinSize, MaxSize);
    FmodGameManager.Instance.SetParameter("event:/music", "zoom_level", Mathf.InverseLerp(MaxSize, MinSize, _zoomLevel));
    Camera.Size = _zoomLevel;
  }
}
