
namespace PROCJAM;

using Godot;

[GlobalClass]
public partial class FoodSettings : Resource
{
  [Export] public int Stock = 1_000_000;
  [Export] public int MaxAgents = 50_000;
  [Export] public int StartAgents = 5_000;
  [Export] public float Radius = 10;
  [Export] public int InitialCount = 10;
}
