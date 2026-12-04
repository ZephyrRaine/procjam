using System;
using System.Runtime.Intrinsics.Arm;
using Godot;
using System.Runtime.InteropServices;
using System.Data.SqlTypes;
namespace PROCJAM;

public partial class Simulation : Node
{

  public enum Buffers
  {
    Agent, Map, Params, Trail
  }
  public struct Params
  {
    public uint NumAgents;
    public uint Spawn_x;
    public uint Spawn_y;
    public uint Width;
    public uint Height;
    public float Life;
    public float Delta;
  };

  public struct Agent
  {
    public float X;
    public float Y;
    public float Angle;
    public float RemainingLife;
    public uint SpeciesIndex;
  }

  public RenderingDevice Rd;

  [Export] public int StepPerFrame { get; set; } = 1;

  [Export] public TextureRect TextureRect { get; set; }
  [Export] public Texture2D EnvironmentTexture;

  public Params agent_params;

  public Params GetDefaultParams()
  {
    return new Params()
    {
      NumAgents = 1,
      Spawn_x = 42,
      Spawn_y = 0,
      Width = 0,
      Height = 0,
      Life = 0,
      Delta = 0
    };
  }

  internal static byte[] ConvertToBytes<T>(T param) where T : struct
  {
    var size = Marshal.SizeOf(param);
    var arr = new byte[size];

    var ptr = Marshal.AllocHGlobal(size);
    Marshal.StructureToPtr(param, ptr, true);
    Marshal.Copy(ptr, arr, 0, size);
    Marshal.FreeHGlobal(ptr);

    return arr;
  }


  private RDUniform InitParams()
  {
    Byte[] param_bytes = ConvertToBytes(agent_params);
    var buffer = Rd.StorageBufferCreate((uint)param_bytes.Length, param_bytes);

    GD.Print("Buffers.Params", (int)Buffers.Params);
    GD.Print("Buffers.Agent", (int)Buffers.Agent);
    GD.Print("Buffers.Map", (int)Buffers.Map);
    GD.Print("Buffers.Trail", (int)Buffers.Trail);

    var uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = (int)Buffers.Params,
    };
    uniform.AddId(buffer);
    return uniform;
  }


  private void InitGpu()
  {
    // Following https://docs.godotengine.org/en/latest/tutorials/shaders/compute_shaders.html
    // every line is not cristal clear. 
    agent_params = GetDefaultParams();
    // Initialize agents 
    Agent[] agents = new Agent[agent_params.NumAgents];
    for (int i = 0; i < agents.Length; i++)
    {
      float angle = GD.Randf() * Mathf.Tau;
      agents[i] = new Agent() { Angle = 1f, X = i, Y = 2f, RemainingLife = agent_params.Life, SpeciesIndex = 0 };
      GD.Print($"(before) Agent {i} : pos : {agents[i].X},{agents[i].Y} - angle : {agents[i].Angle}");
    }

    // load pipeline and shader
    Rd = RenderingServer.CreateLocalRenderingDevice();
    var shaderFile = GD.Load<RDShaderFile>("res://src/mycelium/simulation.glsl");
    var shaderBytecode = shaderFile.GetSpirV();
    var shader = Rd.ShaderCreateFromSpirV(shaderBytecode);

    // convert the agent array into a buffer that the compute shader uses.
    // Tableau de struct => Span bytes => Array de bytes
    byte[] inputBytes = MemoryMarshal.Cast<Agent, byte>(agents.AsSpan()).ToArray();
    var buffer = Rd.StorageBufferCreate((uint)inputBytes.Length, inputBytes);

    // give the buffer to the shader
    var uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = (int)Buffers.Agent,
    };
    uniform.AddId(buffer);

    var map_format = new RDTextureFormat
    {
      Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat,
      Width = 512,
      Height = 512,
      UsageBits = RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.CanUpdateBit | RenderingDevice.TextureUsageBits.CanCopyFromBit
    };

    var outputImage = Image.CreateEmpty(512, 512, false, Image.Format.Rgbaf);
    var map_rid = Rd.TextureCreate(map_format, new RDTextureView(), [outputImage.GetData()]);

    var map_uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.Image,
      Binding = (int)Buffers.Map,
    };
    map_uniform.AddId(map_rid);

    var sampler_state = new RDSamplerState();
    var sampler = Rd.SamplerCreate(sampler_state);
    var image = EnvironmentTexture.GetImage();
    image.Convert(Image.Format.Rgbaf);

    var environmentMapFormat = new RDTextureFormat
    {
      Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat,
      Width = (uint)image.GetWidth(),
      Height = (uint)image.GetHeight(),
      UsageBits = RenderingDevice.TextureUsageBits.CanCopyFromBit | RenderingDevice.TextureUsageBits.SamplingBit | RenderingDevice.TextureUsageBits.CanUpdateBit
    };

    var view = new RDTextureView();

    var environmentTex = Rd.TextureCreate(environmentMapFormat, view, [image.GetData()]);
    var environmentSamplerUniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.SamplerWithTexture,
      Binding = (int)Buffers.Map
    };
    environmentSamplerUniform.AddId(sampler);
    environmentSamplerUniform.AddId(environmentTex);

    var params_uniforms = InitParams();
    var uniformSet = Rd.UniformSetCreate([uniform, environmentSamplerUniform, params_uniforms, map_uniform], shader, 0);

    // Create a compute pipeline
    var pipeline = Rd.ComputePipelineCreate(shader);
    var computeList = Rd.ComputeListBegin();
    Rd.ComputeListBindComputePipeline(computeList, pipeline);
    Rd.ComputeListBindUniformSet(computeList, uniformSet, 0);
    Rd.ComputeListDispatch(computeList, xGroups: agent_params.NumAgents, yGroups: 1, zGroups: 1);
    Rd.ComputeListEnd();

    Rd.Submit();
    Rd.Sync();

    var outputBytes = Rd.BufferGetData(buffer).AsSpan(); //Array de bytes

    var byteData = Rd.TextureGetData(map_rid, 0);
    var resultTexture = Image.CreateFromData(512, 512, false, Image.Format.Rgbaf, byteData);

    TextureRect.Texture = ImageTexture.CreateFromImage(resultTexture);

    var agentsRead = MemoryMarshal.Cast<byte, Agent>(outputBytes).ToArray();
    for (var i = 0; i < agentsRead.Length; i++)
    {
      GD.Print($"(after) Agent {i} : pos : {agentsRead[i].X},{agentsRead[i].Y} - angle : {agentsRead[i].Angle}");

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
      //RunSimulation();
    }
  }
}
