using Godot;

public partial class CameraController : Control
{
  [Export] public Camera3D Camera;
  [Export] public MeshInstance3D MeshPlane;
  private float _zoomLevel;
  public float MinSize = 5f;
  public float MaxSize = 50f;
  public float ZoomLevel => _zoomLevel;
  public Vector3 CenterCamNoramlized;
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
      var up = Vector3.Forward;
      GD.Print("yooo");

      Camera.Position += ((-right * eventMouseMotion.Relative.X) + (up * eventMouseMotion.Relative.Y)) * _panSpeed / (50f / _zoomLevel);
    }

  }

  public override void _Process(double delta)
  {
    if (Input.IsActionJustPressed("zoom_in"))
    {
      _zoomLevel -= _zoomLevel / _zoomFactor;
      _zoomLevel = Mathf.Clamp(_zoomLevel, MinSize, MaxSize);
    }
    else if (Input.IsActionJustPressed("zoom_out"))
    {
      _zoomLevel += _zoomLevel / _zoomFactor;
      _zoomLevel = Mathf.Clamp(_zoomLevel, MinSize, MaxSize);
    }
    else if (Input.IsActionPressed("camera_drag"))
    {
      _isDragging = true;
    }
    else if (Input.IsActionJustReleased("camera_drag"))
    {
      _isDragging = false;
    }
    RefreshZoomLevel(delta);
  }

  private void RefreshZoomLevel(double delta)
  {
    FmodGameManager.Instance.SetParameter("event:/music", "zoom_level", Mathf.InverseLerp(MaxSize, MinSize, _zoomLevel));
    var diffAbs = Math.Abs(Camera.Size - _zoomLevel);
    Camera.Size += (float)delta * Math.Max(0.001f, diffAbs * 2) * (Camera.Size > _zoomLevel ? -1f : 1f);
  }

  public override void _PhysicsProcess(double delta)
  {
    var origin = Camera.GlobalPosition;
    var direction = -Camera.GlobalTransform.Basis.Z.Normalized();

    var p = new Plane(Vector3.Up, 0.25f * 0.5f);
    var v = p.IntersectsRay(origin, direction);

    if (v.HasValue)
    {
      CenterCamNoramlized = (MeshPlane.ToLocal(v.Value)
        / MeshPlane.GetAabb().Size + new Vector3(0.5f, 0.5f, 0.5f)).Clamp(Vector3.Zero, Vector3.One);
    }
  }
}
