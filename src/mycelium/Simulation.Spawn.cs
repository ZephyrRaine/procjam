namespace PROCJAM;

using System.Runtime.InteropServices;
using ComputeShader.Compute;
using Godot;

public partial class Simulation : Node
{

  public void SpawnNest(SpawnNest spawnPoint)
  {
    var succes = _foodManager.TryAddAt(spawnPoint.Position, out var food, spawnPoint.NumAgents, spawnPoint.Infinite);
    if (!succes)
    {
      return;
    }
    var to_spawn_agents = new AgentData[spawnPoint.NumAgents];
    for (var i = 0; i < spawnPoint.NumAgents; i++)
    {
      to_spawn_agents[i] = new AgentData()
      {
        FoodId = food.Id,
        SpeciesIndex = spawnPoint.SpeciesIndex,
        RemainingLife = -1,
      };
    }

    var offset = _simulationParams.NumAgent * Marshal.SizeOf<AgentData>();
    _simulationParams.NumAgent += spawnPoint.NumAgents;

    var buffer_id = _simulationParams.IsFrameEven ? Buffers.RemainingAgent : Buffers.Agent;

    UpdateDataBuffer((int)buffer_id, ComputeManager.ConvertArrayToBytes(to_spawn_agents), (uint)offset);

  }
}
