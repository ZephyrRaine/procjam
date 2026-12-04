namespace PROCJAM;

using FmodGodot;
using Godot;
using Chickensoft.AutoInject;
using Chickensoft.Introspection;

// Apply all of the AutoInject mixins at once:
[Meta(typeof(IAutoNode))]
public partial class Game : Control
{
  int VU_COUNT = 16;
  float FREQ_MAX = 11050.0f;


  int WIDTH = 800;
  int HEIGHT = 250;
  float HEIGHT_SCALE = 8.0f;
  int MIN_DB = 60;
  float ANIMATION_SPEED = 0.1f;


  float[] min_values = new float[16];
  float[] max_values = new float[16];


  public Button TestButton { get; private set; } = default!;
  public int ButtonPresses { get; private set; }

  private AudioEffectSpectrumAnalyzerInstance _effectInstance;

  public override void _Ready()
  {
    GD.Print("ready");
    _effectInstance = (AudioEffectSpectrumAnalyzerInstance)AudioServer.GetBusEffectInstance(0, 0);
    GD.Print(_effectInstance);
    GD.Print("initialize");

    Array.Resize(ref min_values, 16);
    Array.Resize(ref max_values, 16);

    Array.Fill(min_values, 0.0f);
    Array.Fill(max_values, 0.0f);

  }

  public override void _Process(double delta)
  {
    List<float> data = [];
    var prev_hz = 0f;

    for (var i = 1; i <= VU_COUNT; i++)
    {
      var hz = i * FREQ_MAX / VU_COUNT;
      var magnitude = _effectInstance.GetMagnitudeForFrequencyRange(prev_hz, hz).Length();
      var energy = Mathf.Clamp((MIN_DB + Mathf.LinearToDb(magnitude)) / MIN_DB, 0, 1);
      var height = energy * HEIGHT * HEIGHT_SCALE;
      data.Add(height);
      prev_hz = hz;

    }

    for (var i = 0; i < VU_COUNT; i++)
    {
      max_values[i] = data[i] > max_values[i] ? data[i] : Mathf.Lerp(max_values[i], data[i], ANIMATION_SPEED);
      if (data[i] <= 0.0)
      {
        min_values[i] = Mathf.Lerp(min_values[i], 0.0f, ANIMATION_SPEED);
      }
    }

    QueueRedraw();

  }

  public override void _Draw()
  {
    GD.Print(min_values.Length);
    float w = WIDTH / VU_COUNT;
    for (var i = 0; i < VU_COUNT; i++)
    {
      var min_height = min_values[i];
      var max_height = max_values[i];
      var height = Mathf.Lerp(min_height, max_height, ANIMATION_SPEED);
      GD.Print(height);

      DrawRect(new Rect2(w * i, HEIGHT - height, w - 2, height),
        Color.FromHsv(((VU_COUNT * 0.6f) + (i * 0.5f)) / VU_COUNT, 0.5f, 0.6f));

      DrawLine(new Vector2(w * i, HEIGHT - height),
      new Vector2((w * i) + w - 2, HEIGHT - height),
      Color.FromHsv((VU_COUNT * 0.6f) + (i * 0.5f) / VU_COUNT, 0.5f, 1.0f),
      2.0f,
      true);
    }
  }
}
