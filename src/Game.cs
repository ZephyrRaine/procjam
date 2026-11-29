namespace PROCJAM;

using FmodGodot;
using Godot;

public partial class Game : Control
{
  public Button TestButton { get; private set; } = default!;
  public int ButtonPresses { get; private set; }
  [Export(PropertyHint.None, "FmodEvent")]
  public string TestSound;

  public override void _Ready()
    => TestButton = GetNode<Button>("%TestButton");

  public void OnTestButtonPressed()
  {
    GD.Print("Salut");
    FmodAudioServer.PlayOneShot(TestSound);
    ButtonPresses++;
  }
}
