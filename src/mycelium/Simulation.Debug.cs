namespace PROCJAM;

using Godot;
using ImGuiNET;

public partial class Simulation : Node
{

  public void PrintDebug()
  {
    ImGui.Begin("Simulation Debug", ImGuiWindowFlags.AlwaysAutoResize);
    if (ImGui.Button("Clear"))
    {
      FreeSimulation();
    }
    if (ImGui.Button("Reset"))
    {
      ResetSimulation();
    }
    ImGui.End();
  }
}
