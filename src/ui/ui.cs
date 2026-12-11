namespace PROCJAM;

using System;
using Godot;

public partial class ui : Node
{

	[Export] Control _lensDisplay;
	[Export] Label _zoomLabel;
	float _zoom;
	[Export] CameraController _cameraController;

	public override void _Ready()
	{
	}

	public override void _Process(double delta)
	{
		float newZoom = _cameraController.ZoomLevel / 10f;
		if (Math.Abs(_zoom - newZoom) > 1)
		{
			_zoom += (float)delta * 10f * (_zoom > newZoom ? -1f : 1f);
			_lensDisplay.SetOffsetTransformRotation(_zoom);
			_zoomLabel.Text = _zoom.ToString("F3");
		}
	}
}
