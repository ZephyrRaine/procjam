namespace PROCJAM;

using System;
using Godot;

public partial class ui : Node
{

  [Export] Control _lensDisplay;
  [Export] Control _closedLensFrame;
  [Export] Label _zoomLabel;
  float _zoom;
  [Export] CameraController _cameraController;
  [Export] Simulation _simulation;
  [Export] SimpleButton _playButton;
  [Export] Control _mutagensRoot;
  [Export] PetriDish[] _petriDishes;
  [Export] Control _resolution;
  [Export] Button[] _resolutionButtons;


  static int[] ResolutionSizes = [512, 1024, 2048, 4096];

  int selectedMutagen = -1;
  int scrollIndex = 0;

  public int GetResolution()
  {
    for (var i = 0; i < _resolutionButtons.Length; i++)
    {
      if (_resolutionButtons[i].ButtonPressed)
      {
        return ResolutionSizes[i];
      }
    }
    return ResolutionSizes[1];
  }


  public override void _Ready()
  {
    if (_simulation != null)
    {
      for (var i = 0; i < _petriDishes.Length; i++)
      {
        _petriDishes[i].Simulation = _simulation;
        _petriDishes[i].specie_id = i;
      }

      if (_playButton != null)
      {
        _playButton.OnClick += PlayPauseSimulation;
        _playButton.MouseEntered += OnPlayMouseEntered;
        _playButton.MouseExited += OnPlayMouseExit;
        _simulation.SetDebugPostProcess(true);
        scrollIndex = _mutagensRoot.GetChildCount() / 2;
      }
    }

    foreach (var p in _petriDishes)
    {
      p.UpdateDisplayOnSimuRun(false);
    }
    FmodGameManager.Instance.PlayEvent("event:/lab");
  }

  public override void _Process(double delta)
  {
    ZoomDisplay(delta);
    ScrollDisplay(delta);
  }

  void ZoomDisplay(double delta)
  {
    if (_cameraController == null || !_simulation.IsRunning)
    {
      return;
    }

    var newZoom = _cameraController.ZoomLevel / 10f;
    var diffAbs = Math.Abs(_zoom - newZoom);
    if (diffAbs > 0.05f)
    {
      _zoom += (float)delta * Math.Max(1f, diffAbs * 5f) * (_zoom > newZoom ? -1f : 1f);
      _lensDisplay.SetOffsetTransformRotation(_zoom);
    }
    else
    {
      _zoom = newZoom;
    }
    // _zoomLabel.Text = $"x{(5 - (int)Math.Ceiling(newZoom) + 1) * 200}";//(50f - newZoom + 5f) * 20f)}";
    // var zoom_factor = (20 - (int)Math.Ceiling(newZoom) + 1) * 100;
    _zoomLabel.Text = $"x{Mathf.RoundToInt(_cameraController.MaxSize / _cameraController.ZoomLevel) * 100f}";

    // _zoomLabel.Text = $"x{zoom_factor}";//(50f - newZoom + 5f) * 20f)}";

  }

  void ScrollDisplay(double delta)
  {
    if (_simulation != null && _simulation.IsRunning)
    {
      return;
    }

    if (Input.IsActionJustPressed("zoom_in"))
    {
      scrollIndex++;
    }
    else if (Input.IsActionJustPressed("zoom_out"))
    {
      scrollIndex--;
    }
    scrollIndex = Math.Clamp(scrollIndex, 0, _mutagensRoot.GetChildCount() - 1);
    Vector2 lerp = _mutagensRoot.Position.Lerp(new Vector2(-238f * scrollIndex, 0f), (float)delta * 10f);
    _mutagensRoot.SetPosition(lerp);

  }

  void PlayPauseSimulation()
  {
    if (_simulation.IsRunning)
    {
      FmodGameManager.Instance.StopEvent("event:/music");
      FmodGameManager.Instance.PlayEvent("event:/lab");
      _simulation.StopSimulation();
      SetDisplayState(false);
      PetriDish.Selected = null;
      Mutagen.DisplayCursorAspect(false);
      foreach (var p in _petriDishes)
      {
        p.UpdateDisplayOnSimuRun(false);
      }
    }
    else
    {
      FmodGameManager.Instance.StopEvent("event:/lab");
      FmodGameManager.Instance.PlayEvent("event:/music");
      Mutagen.Selected = null;
      Mutagen.DisplayCursorAspect(false);
      for (var p = 0; p < _petriDishes.Length; p++)
      {
        foreach (var modifier in _petriDishes[p].Modifiers)
        {
          _simulation.ModifySpecie(modifier, p);
        }
        _petriDishes[p].UpdateDisplayOnSimuRun(true);
      }
      _simulation.SetResolution(GetResolution());
      _simulation.ResetSimulation();
      SetDisplayState(true);
      scrollIndex = _mutagensRoot.GetChildCount() / 2;
    }

  }

  void SetDisplayState(bool isSimulationOn)
  {
    _closedLensFrame.Visible = !isSimulationOn;
    _lensDisplay.Visible = isSimulationOn;
    _playButton.ShowVariation(isSimulationOn ? 1 : 0);
    _zoomLabel.Text = "...";
    _resolution.Visible = !isSimulationOn;
  }
  void OnPlayMouseEntered()
  {
    Mutagen.DisplayCursorAspect(false);
  }
  void OnPlayMouseExit()
  {
    Mutagen.DisplayCursorAspect(Mutagen.Selected != null || PetriDish.Selected != null);
  }
}
