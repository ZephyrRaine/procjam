using System;
using System.Runtime.Intrinsics.Arm;
using Godot;
using System.Runtime.InteropServices;
namespace PROCJAM;

public partial class Simulation : Node
{

  public struct Agent
  {
    public float X;
    public float Y;
    public float Angle;
    public float RemainingLife;
    public uint SpeciesIndex;
  }

  [Export] public int MaxAgents { get; set; } = 5;
  [Export] public Vector2 SpawnPos { get; set; } = new Vector2(0.5f, 0.5f);
  [Export] public int HyphaeLife { get; set; } = 100;
  [Export] public int StepPerFrame { get; set; } = 1;

  [Export] public Texture texture { get; set; }


  private void InitGpu()
  {
    // Following https://docs.godotengine.org/en/latest/tutorials/shaders/compute_shaders.html
    // every line is not cristal clear. 

    // Initialize agents 
    Agent[] agents = new Agent[MaxAgents];
    for (int i = 0; i < agents.Length; i++)
    {
      Vector2 startPos = SpawnPos;
      float angle = GD.Randf() * Mathf.Tau;
      agents[i] = new Agent() { Angle = 1f, X = i, Y = 2f, RemainingLife = HyphaeLife, SpeciesIndex = 0 };
      GD.Print($"(before) Agent {i} : pos : {agents[i].X},{agents[i].Y} - angle : {agents[i].Angle}");
    }

    // load pipeline and shader
    var rd = RenderingServer.CreateLocalRenderingDevice();
    var shaderFile = GD.Load<RDShaderFile>("res://src/mycelium/simulation.glsl");
    var shaderBytecode = shaderFile.GetSpirV();
    var shader = rd.ShaderCreateFromSpirV(shaderBytecode);

    // convert the agent array into a buffer that the compute shader uses.
    // Tableau de struct => Span bytes => Array de bytes
    byte[] inputBytes = MemoryMarshal.Cast<Agent, byte>(agents.AsSpan()).ToArray();
    var buffer = rd.StorageBufferCreate((uint)inputBytes.Length, inputBytes);

    // give the buffer to the shader
    var uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = 0
    };
    uniform.AddId(buffer);

    var map_format = new RDTextureFormat
    {
      Format = RenderingDevice.DataFormat.R8Unorm,
      Width = 512,
      Height = 512,
      UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanUpdateBit | RenderingDevice.TextureUsageBits.CanCopyFromBit
    };

    var map_rid = rd.TextureCreate(map_format, new RDTextureView());

    var map_uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.Image,
      Binding = 1,
    };
    map_uniform.AddId(map_rid);

    var uniformSet = rd.UniformSetCreate([uniform, map_uniform], shader, 0);

    // Create a compute pipeline
    var pipeline = rd.ComputePipelineCreate(shader);
    var computeList = rd.ComputeListBegin();
    rd.ComputeListBindComputePipeline(computeList, pipeline);
    rd.ComputeListBindUniformSet(computeList, uniformSet, 0);
    rd.ComputeListDispatch(computeList, xGroups: (uint)MaxAgents, yGroups: 1, zGroups: 1);
    rd.ComputeListEnd();

    rd.Submit();
    rd.Sync();

    var outputBytes = rd.BufferGetData(buffer).AsSpan(); //Array de bytes
    var agentsRead = MemoryMarshal.Cast<byte, Agent>(outputBytes).ToArray();
    for (var i = 0; i < agentsRead.Length; i++)
    {
      GD.Print($"(before) Agent {i} : pos : {agentsRead[i].X},{agentsRead[i].Y} - angle : {agentsRead[i].Angle}");

    }
  }

  [Export] public Texture2D EnvironmentTexture;


  void RunSimulation()
  {

    // Initialize agents 
    Agent[] agents = new Agent[MaxAgents];
    for (int i = 0; i < agents.Length; i++)
    {
      Vector2 startPos = SpawnPos;
      float angle = GD.Randf() * Mathf.Tau;
      agents[i] = new Agent() { Angle = 1f, X = i, Y = 2f, RemainingLife = HyphaeLife, SpeciesIndex = 0 };
      GD.Print($"(before) Agent {i} : pos : {agents[i].X},{agents[i].Y} - angle : {agents[i].Angle}");
    }
  }
  public override void _Ready()
  {
    InitGpu();
    GD.Print("after init gpu");
  }

  public override void _PhysicsProcess(double delta)
  {
    for (int i = 0; i < StepPerFrame; i++)
    {
      RunSimulation();
    }
  }
  // public override void _ExitTree()
  // {
  //   rd.FreeRid();

  // convert the agent array into a buffer that the compute shader uses.
  // Tableau de struct => Span bytes => Array de bytes
  byte[] inputBytes = MemoryMarshal.Cast<Agent, byte>(agents.AsSpan()).ToArray();
  var buffer = rd.StorageBufferCreate((uint)inputBytes.Length, inputBytes);

  // give the buffer to the shader
  var uniform = new RDUniform
  {
    UniformType = RenderingDevice.UniformType.StorageBuffer,
    Binding = 0
  };
  uniform.AddId(buffer);
    var uniformSet = rd.UniformSetCreate([uniform], shader, 0);


  // Create a compute pipeline
  var pipeline = rd.ComputePipelineCreate(shader);
  var computeList = rd.ComputeListBegin();
  rd.ComputeListBindComputePipeline(computeList, pipeline);
    rd.ComputeListBindUniformSet(computeList, uniformSet, 0);
    rd.ComputeListDispatch(computeList, xGroups: (uint) MaxAgents, yGroups: 1, zGroups: 1);
  rd.ComputeListEnd();

    rd.Submit();
    rd.Sync();

    var outputBytes = rd.BufferGetData(buffer).AsSpan(); //Array de bytes
  var agentsRead = MemoryMarshal.Cast<byte, Agent>(outputBytes).ToArray();
    for (var i = 0; i<agentsRead.Length; i++)
    {
      GD.Print($"(before) Agent {i} : pos : {agentsRead[i].X},{agentsRead[i].Y} - angle : {agentsRead[i].Angle}");
    }
  }


  void RunSimulation()
{

}
public override void _Ready()
{
  InitGpu();
  GD.Print("after init gpu");
}

public override void _PhysicsProcess(double delta)
{
  for (int i = 0; i < StepPerFrame; i++)
  {
    RunSimulation();
  }
}
  // public override void _ExitTree()
  // {
  //   rd.FreeRid();

  // }
	// }



}
