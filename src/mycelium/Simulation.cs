namespace PROCJAM;

using System.Runtime.InteropServices;
using Chickensoft.AutoInject;
using Chickensoft.Introspection;
using ComputeShader.Compute;
using Godot;
using static Godot.CanvasItem;

[Meta(typeof(IAutoOn))]
public partial class Simulation : Node
{

  private enum Buffers
  {
    Agent,
    Params,
    Environment,
    TrailRead,
    TrailWrite,
    DiffusionParams,
    Food,
    RemainingAgent,
    SpecieParams,
    TrailStats,
  }
  public struct SpeciesParams
  {
    [Range<float>(0, 120, 1)]
    public float SuppLife;
    [Range<float>(0, 120, 1)]
    public float MoveSpeed;
    [Range<float>(0, 120, 1)]
    public float ErraticMoveIntensity;
    [Range<int>(1, 20, 1)]
    public int SensorSize;
    [Range<float>(0, 100, 1)]
    public float SensorOffsetDst;
    [Range<float>(1, 90, 1)]
    public float SensorAngleDegrees;
    [Range<float>(0.1f, 20, 1)]
    public float TurnSpeed;
    [Range<float>(0.1f, 200, 0.5f)]
    public float TrailWeight;
    [Range<int>(0, 16, 1)]
    public uint ColorFlag;
    [Range<int>(0, 32, 1)]
    public uint TrailPref;
    public bool Hunter;
  };
  public struct TrailStats
  {
    public float RLeft;
    public float GLeft;
    public float BLeft;
    public float RRight;
    public float GRight;
    public float BRight;
  }



  public struct SimulationParams
  {
    [Range<int>(0, 250000, 1000)]
    public int MaxAgent;
    [Range<int>(0, 250000, 1000)]
    public int NumAgent;
    [DisplayOnly()]
    public int OutAgent;
    [Range<int>(128, 2048, 128)]
    public int Width;
    [Range<int>(128, 2048, 128)]
    public int Height;
    [Range<float>(0, 120, 1)]
    public float MaxLife;
    [DisplayOnly()]
    public float Delta;
    [DisplayOnly()]
    public float Time;
    [DisplayOnly()]
    public float FoodRadius;
    [DisplayOnly()]
    public int NumFoods;
    [DisplayOnly()]
    public bool IsFrameEven;

  };
  SpeciesParams[] _species;
  List<string>[] _speciesParamsFmod;

  public void ModifySpecie(SpecieModifier modifier, int index)
  {
    if (index < 0 || index >= _species.Length)
      return;

    float speed = _species[index].MoveSpeed;
    _species[index].MoveSpeed = Math.Clamp(speed + modifier.GrowthSpeed, 20f, 100f);
    float ratio = speed / _species[index].MoveSpeed;
    _species[index].SuppLife = _simulationParams.MaxLife * (ratio - 1);

    _species[index].ErraticMoveIntensity = Math.Clamp(_species[index].ErraticMoveIntensity + modifier.GrowthInstability, 0f, 10f);

    _species[index].SensorOffsetDst = Math.Clamp(_species[index].SensorOffsetDst + modifier.Thickness, 5f, 50f);

    if (modifier.Hunter)
    {
      _species[index].Hunter = true;
    }
    float hate_if_eq_index(int i, Vector4 original) => (i == index) ? -1 : original[i];
    float hate_if_not_index(int i, Vector4 original) => (i != index) ? -1 : original[i];
    if (modifier.Repulsive)
    {
      for (var i = 0; i < 3; i++)
      {
        var original = parseCombinedColor(_species[i].TrailPref) * 2 - Vector4.One;
        Vector4 trailPref;
        if (i != index)
        {
          // all the other species hates your color.
          trailPref = new Vector4(hate_if_eq_index(0, original), hate_if_eq_index(1, original), hate_if_eq_index(2, original), original.W);
        }
        else
        {
          // You hate all the color that are not your own.
          trailPref = new Vector4(hate_if_not_index(0, original), hate_if_not_index(1, original), hate_if_not_index(2, original), original.W);
        }
        _species[i].TrailPref = trailHelper(trailPref);
      }
    }
    _speciesParamsFmod[index].Add(modifier.FmodParam);
  }

  public struct DiffusionParams
  {
    public int Width;
    public int Height;
    public float Delta;
    public float EvaporateSpeed;
    public float DiffuseSpeed;
    public int NumFoods;
    public float FoodRadius;
    public int CamX;
    public int CamY;
    public int CamWidth;
    public int CamHeight;
  };


  private struct AgentData
  {
    public float X;
    public float Y;
    public float Angle;
    public float RemainingLife;
    public uint SpeciesIndex;
    public int FoodId;
    public float TargetX; // HUNT TEST: set by the shader on respawn
    public float TargetY;
  }

  private SimulationParams GetDefaultParams()
  {
    return new SimulationParams()
    {
      MaxAgent = 1_000_000,
      NumAgent = 0, // the first agents come from the initial food's Nest.ToSpawn (foodspawn.glsl)
      OutAgent = 0,
      Width = 2048,
      Height = 2048,
      NumFoods = FoodSettings.InitialCount,
      FoodRadius = FoodSettings.Radius,
      Delta = 0,
      MaxLife = 10,
    };
  }

  private DiffusionParams GetDefaultDiffusionParams(int width, int height)
  {
    return new DiffusionParams()
    {
      Width = width,
      Height = height,
      Delta = 0f,
      EvaporateSpeed = 0.4f,
      DiffuseSpeed = 6,
      NumFoods = FoodSettings.InitialCount,
      CamX = (int)(width / 2.0),
      CamY = (int)(height / 2.0),
      CamWidth = 100, // should this be linked to the plane size ? It seems to work without.
      CamHeight = 100,
      FoodRadius = FoodSettings.Radius,
    };
  }
  private SpeciesParams[] GetDefaultSpecies()
  {
    var species = new SpeciesParams[3];

    for (var i = 0; i < 3; i++)
    {
      species[i] = new SpeciesParams()
      {
        SuppLife = 0,
        MoveSpeed = 40,
        ErraticMoveIntensity = 1,
        SensorSize = 1,
        SensorOffsetDst = 25,
        SensorAngleDegrees = 30,
        TurnSpeed = 12f,
        TrailWeight = 10f,
        ColorFlag = flagHelper(i == 0, i == 1, i == 2, false),
        Hunter = false,
      };
    }
    species[0].TrailPref = trailHelper(new Vector4(0.05f, 0, 0, 0.2f));
    species[1].TrailPref = trailHelper(new Vector4(0, 0.05f, 0, 0.2f));
    species[2].TrailPref = trailHelper(new Vector4(0, 0, 0.05f, 0.2f));
    return species;
  }

  [Export] public FoodSettings FoodSettings = new();
  [Export] public Viewport Viewport;
  [Export] public Camera2D Camera;
  [Export] public MeshInstance3D MeshInstance;
  [Export] public SubViewport SubViewPort2d;
  [Export] public Control View2D;
  [Export] public Control View3D;
  [Export] public CanvasLayer FinalDisplay;
  [Export] public CameraController CameraController;
  private SimulationParams _simulationParams;
  private DiffusionParams _diffusionParams;
  private TrailStats _trailStats;

  private ImageTexture _trailsDisplayTexture;
  // private byte[] _trailsReadData;
  private ImageTexture _environmentDisplayTexture;
  private byte[] _environmentReadData;
  private Sprite2D _displaySprite;
  private double _time;
  private ViewportTexture _viewportTexture;
  private ShaderMaterial _displayShaderMaterial;
  private float _min_scale;
  private readonly FoodManager _foodManager = new();
  private int _index = 0;

  private bool _isRunning;
  public bool IsRunning => _isRunning;

  private Texture2Drd _texture;

  public float ComputePan(float leftIntensity, float rightIntensity)
  {
    var leftPixels = leftIntensity * _diffusionParams.CamWidth * 0.5f * _diffusionParams.CamHeight;
    var rightPixels = rightIntensity * _diffusionParams.CamWidth * 0.5f * _diffusionParams.CamHeight;
    var totalPixels = leftPixels + rightPixels;

    if (totalPixels == 0)
    {
      return 0.5f;
    }

    var i = rightPixels / totalPixels;

    return i;
  }

  public override void _Ready()
  {
    _simulationParams = GetDefaultParams();
    _species = GetDefaultSpecies();

    _diffusionParams = GetDefaultDiffusionParams(_simulationParams.Width, _simulationParams.Height);
    _trailStats = new TrailStats
    {
      RLeft = 0f,
      GLeft = 0f,
      BLeft = 0f,
      RRight = 0f,
      GRight = 0f,
      BRight = 0f
    };
    _speciesParamsFmod = new List<string>[3];
    for (var i = 0; i < 3; i++)
    {
      _speciesParamsFmod[i] = [];
    }
    // launch via ui button
    //InitCompute();
    //InitDisplay();
    FmodGameManager.Instance.SetBusVolume("bus:/", 0.3f);
  }

  private void InitCompute()
  {
    _simulationParams = _simulationParams with { NumAgent = 0, OutAgent = 0, Time = 0 };
    // Shader compute does the init now
    var agents = new AgentData[_simulationParams.MaxAgent];

    for (var i = 0; i < agents.Length; i++)
    {
      agents[i] = new AgentData();
    }
    _foodManager.Reset(_simulationParams, FoodSettings);

    RenderingServer.CallOnRenderThread(Callable.From(() => InitializeComputeCode(agents)));
  }

  public void InitDisplay()
  {
    //This is where we can change the rendering, I'll make tools one day I swear
    _texture = new Texture2Drd
    {
      TextureRdRid = _texture1
    };

    _displayShaderMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/display/DisplayShader.gdshader") };
    _displayShaderMaterial.SetShaderParameter("trailMap", _texture);
    _displayShaderMaterial.SetShaderParameter("environmentMap", Viewport.GetTexture());

    //this is shit idk
    //var size = GetViewport().GetVisibleRect().Size;
    var view_port_size = GetViewport().GetVisibleRect().Size;
    _min_scale = Math.Min(view_port_size.X / _simulationParams.Width, view_port_size.Y / _simulationParams.Height);

    _min_scale = 1f;


    // Create the Sprite node
    _displaySprite = new Sprite2D
    {
      TextureFilter = TextureFilterEnum.Linear,
      Material = _displayShaderMaterial,
      Scale = new Vector2(_min_scale, _min_scale),
      Texture = _texture
    };

    // _displaySprite.Visible = true;

    // Add it to the world
    SubViewPort2d.AddChild(_displaySprite);

    var meshMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/display/height_map.gdshader") };
    meshMaterial.SetShaderParameter("trailMap", _texture);
    meshMaterial.SetShaderParameter("environmentMap", Viewport.GetTexture());
    meshMaterial.SetShaderParameter("environmentMap", Viewport.GetTexture());
    meshMaterial.SetShaderParameter("box_size", new Vector3(100f, 0.1f, 100f) * MeshInstance.Scale);

    MeshInstance.Mesh.SurfaceSetMaterial(0, meshMaterial);
  }

  public override void _Process(double delta)
  {
    if (_isRunning)
    {
      CheckMouseInteraction();
      StepSimulation(delta);
      PrintDebug();
      _texture.TextureRdRid = _texture1;
    }
  }

  public void StepSimulation(double delta)
  {

    _time += delta;

    var gpuFoods = GetDataFromBufferAsArray<FoodManager.FoodData>((int)Buffers.Food);
    var foodBuffer = _foodManager.UpdateFromGpuBuffer(gpuFoods);
    _trailStats = GetDataFromBuffer<TrailStats>((int)Buffers.TrailStats);

    ApplyFmodSettings(_speciesParamsFmod[0], _trailStats.RLeft, _trailStats.RRight);
    ApplyFmodSettings(_speciesParamsFmod[1], _trailStats.GLeft, _trailStats.GRight);
    ApplyFmodSettings(_speciesParamsFmod[2], _trailStats.BLeft, _trailStats.BRight);

    _simulationParams = _simulationParams with
    {
      Delta = (float)delta,
      Time = (float)_time,
      OutAgent = 0,
      IsFrameEven = !_simulationParams.IsFrameEven,
      NumFoods = _foodManager.Count,
    };

    var angleRad = Mathf.DegToRad(30f);
    var projectedWidthX = CameraController.ZoomLevel;
    var projectedDepthZ = CameraController.ZoomLevel / Mathf.Sin(angleRad);
    // var scale_factor = _simulationParams.Width / 1024f;
    var plane_size = 100f * MeshInstance.Scale.X;

    _diffusionParams = _diffusionParams with
    {
      Delta = (float)delta,
      NumFoods = _foodManager.Count,
      CamX = (int)(CameraController.CenterCamNoramlized.X * _diffusionParams.Width),
      CamY = (int)(CameraController.CenterCamNoramlized.Z * _diffusionParams.Height),
      CamWidth = (int)(projectedWidthX / plane_size * _diffusionParams.Width),
      CamHeight = (int)(projectedDepthZ / plane_size * _diffusionParams.Height)
    };

    _index = (_index + 1) % 2;
    RenderingServer.CallOnRenderThread(Callable.From(() => RenderProcess(foodBuffer, _index)));

    var simParamGpu = GetDataFromBuffer<SimulationParams>((int)Buffers.Params);
    _simulationParams = _simulationParams with { NumAgent = simParamGpu.OutAgent };

    // _trailsReadData = GetDataFromBuffer((int)Buffers.TrailRead);
    // _trailsDisplayTexture.Update(
    //   Image.CreateFromData(
    //     _simulationParams.Width,
    //     _simulationParams.Height,
    //     false,
    //     Image.Format.Rgba8,
    //     _trailsReadData)
    // );

    //This is what we need to update the environment if we want it to "move"
    // var environmentImage = _viewportTexture.GetImage();
    // environmentImage.Convert(Image.Format.Rgba8);
    // _computeManager.UpdateBuffer((int)Buffers.Environment, environmentImage.GetData());
  }

  private void ApplyFmodSettings(List<string> list, float rLeft, float rRight)
  {
    if (!float.IsFinite(rLeft))
      rLeft = 0f;
    if (!float.IsFinite(rRight))
      rRight = 0f;
    var intensity = Mathf.Clamp(0.5f * (rLeft + rRight), 0f, 1f);
    var pan = ComputePan(rLeft, rRight);
    if (!float.IsFinite(pan))
      pan = 0.5f;
    pan = Mathf.Clamp(pan, 0f, 1f);
    foreach (var s in list)
    {
      FmodGameManager.Instance.SetParameter("event:/music", $"{s}_intensity", intensity);
      FmodGameManager.Instance.SetParameter("event:/music", $"{s}_pan", pan);
    }
  }

  public override void _PhysicsProcess(double delta)
  {

  }

  public void ResetSimulation()
  {

    RenderingServer.CallOnRenderThread(Callable.From(FreeComputeResources));
    InitCompute();
    InitDisplay();
    _isRunning = true;
  }

  public void StopSimulation()
  {
    _species = GetDefaultSpecies();
    _isRunning = false;
    _speciesParamsFmod = new List<string>[3];
    for (var i = 0; i < 3; i++)
    {
      _speciesParamsFmod[i] = [];
    }
  }


  //###############################################################################
  //# Everything after this point is designed to run on our rendering thread.
  RenderingDevice _rd;
  Dictionary<int, Rid> _dataBuffers = [];
  Godot.Collections.Array<RDUniform> _dataUniforms = [];
  Rid _dataUniformSet;
  Rid _diffusionUniformSet;
  Rid _foodspawnUniformSet;
  List<Rid> _toFree = [];

  Rid _simulationShader;
  Rid _simulationPipeline;
  Rid _diffusionShader;
  Rid _foodSpawnShader;
  Rid _diffusionPipeline;
  Rid _foodSpawnPipeline;

  Rid[] _simulationTexturesSet = new Rid[2];
  Rid[] _diffusionTexturesSet = new Rid[2];

  Rid _texture1;
  Rid _texture2;

  public void UpdateDataBuffer(int bufferId, byte[] data, uint offset) => _rd.BufferUpdate(_dataBuffers[bufferId], offset, (uint)data.Length, data);
  private void UpdateDataBuffer(int bufferId, byte[] bytes) => _rd.BufferUpdate(_dataBuffers[bufferId], 0, (uint)bytes.Length, bytes);
  public T[] GetDataFromBufferAsArray<T>(int bufferId) where T : struct
  {
    var bytes = _rd.BufferGetData(_dataBuffers[bufferId], 0);
    var structSize = Marshal.SizeOf<T>();
    if (bytes.Length % structSize != 0)
    {
      throw new ArgumentException("Byte array does not represent a sequence of the given struct type");
    }

    var structCount = bytes.Length / structSize;
    var structArray = new T[structCount];

    var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
    try
    {
      var startPtr = handle.AddrOfPinnedObject();
      for (var i = 0; i < structCount; i++)
      {
        structArray[i] = Marshal.PtrToStructure<T>(startPtr + structSize * i);
      }
    }
    finally
    {
      handle.Free();
    }

    return structArray;
  }
  private byte[] GetDataFromBuffer(int bufferId) => _rd.BufferGetData(_dataBuffers[bufferId]);
  public T GetDataFromBuffer<T>(int bufferId) where T : struct
  {
    var bytes = _rd.BufferGetData(_dataBuffers[bufferId], 0);
    var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
    try
    {
      return (T)Marshal.PtrToStructure(handle.AddrOfPinnedObject(), typeof(T))!;
    }
    finally
    {
      handle.Free();
    }
  }

  private Rid StoreBuffer(int bufferId, byte[] bytes)
  {
    var buffer = _rd.StorageBufferCreate((uint)bytes.Length, bytes);
    _toFree.Add(buffer);
    _dataBuffers[bufferId] = buffer;
    return buffer;
  }

  private void StoreDataBufferAndCreateUniform(int bufferId, byte[] bytes)
  {
    var buffer = StoreBuffer(bufferId, bytes);
    _dataUniforms.Add(new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = _dataUniforms.Count,
      _Ids = [buffer]
    });
  }

  //  func _create_uniform_set(texture_rd: RID, uniform_set: int) -> RID:
  // var uniform := RDUniform.new()
  // uniform.uniform_type = RenderingDevice.UNIFORM_TYPE_IMAGE
  // uniform.binding = 0
  // uniform.add_id(texture_rd)
  // return rd.uniform_set_create([uniform], shader, uniform_set)

  private Rid CreateUniformSet(Rid textureRd, Rid shader, int uniformSet)
  {
    var uniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.Image,
      Binding = 0,
      _Ids = [textureRd]
    };
    return _rd.UniformSetCreate([uniform], shader, (uint)uniformSet);
  }



  private void InitializeComputeCode(AgentData[] agents)
  {
    _dataUniforms = [];
    _dataBuffers = [];
    _toFree = [];
    // EnvironmentImage generated by res://src/environment/fractal.gdshader
    _viewportTexture = Viewport.GetTexture();
    var environmentImage = _viewportTexture.GetImage();
    environmentImage.Convert(Image.Format.Rgba8);
    _environmentDisplayTexture = ImageTexture.CreateFromImage(environmentImage);
    _environmentReadData = environmentImage.GetData();


    //    # Create our textures to manage our wave.
    // var tf: RDTextureFormat = RDTextureFormat.new()
    // tf.format = RenderingDevice.DATA_FORMAT_R32_SFLOAT
    // tf.texture_type = RenderingDevice.TEXTURE_TYPE_2D
    // tf.width = init_with_texture_size.x
    // tf.height = init_with_texture_size.y
    // tf.depth = 1
    // tf.array_layers = 1
    // tf.mipmaps = 1
    // tf.usage_bits = (
    // 		RenderingDevice.TEXTURE_USAGE_SAMPLING_BIT |
    // 		RenderingDevice.TEXTURE_USAGE_STORAGE_BIT |
    // 		RenderingDevice.TEXTURE_USAGE_CAN_COPY_TO_BIT
    // 	)

    var tf = new RDTextureFormat
    {
      Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat,
      TextureType = RenderingDevice.TextureType.Type2D,
      Width = (uint)_simulationParams.Width,
      Height = (uint)_simulationParams.Height,
      Depth = 1,
      ArrayLayers = 1,
      Mipmaps = 1,
      UsageBits =
        RenderingDevice.TextureUsageBits.SamplingBit |
        RenderingDevice.TextureUsageBits.StorageBit |
        RenderingDevice.TextureUsageBits.CanCopyToBit |
        RenderingDevice.TextureUsageBits.CanCopyFromBit
    };

    // Agents trail map
    // var trailsImage = Image.CreateEmpty(
    //   _simulationParams.Width,
    //   _simulationParams.Height,
    //   false,
    //   Image.Format.Rgba8);
    // _trailsDisplayTexture = ImageTexture.CreateFromImage(trailsImage);
    // _trailsReadData = trailsImage.GetData();

    // init manager
    _rd = RenderingServer.GetRenderingDevice();
    _simulationShader = _rd.ShaderCreateFromSpirV(GD.Load<RDShaderFile>("res://src/mycelium/simulation.glsl").GetSpirV());
    _simulationPipeline = _rd.ComputePipelineCreate(_simulationShader);

    StoreDataBufferAndCreateUniform((int)Buffers.Agent, ComputeManager.ConvertArrayToBytes(agents));
    StoreDataBufferAndCreateUniform((int)Buffers.RemainingAgent, ComputeManager.ConvertArrayToBytes(agents));
    StoreDataBufferAndCreateUniform((int)Buffers.Params, ComputeManager.ConvertToBytes(_simulationParams));
    StoreDataBufferAndCreateUniform((int)Buffers.Environment, _environmentReadData);
    StoreDataBufferAndCreateUniform((int)Buffers.Food, ComputeManager.ConvertArrayToBytes(_foodManager.ToGpuBuffer()));
    StoreDataBufferAndCreateUniform((int)Buffers.SpecieParams, ComputeManager.ConvertArrayToBytes(_species));

    _dataUniformSet = _rd.UniformSetCreate(_dataUniforms, _simulationShader, 0);

    // Create Diffusion Shader
    _diffusionShader = _rd.ShaderCreateFromSpirV(GD.Load<RDShaderFile>("res://src/mycelium/diffusion.glsl").GetSpirV());
    _diffusionPipeline = _rd.ComputePipelineCreate(_diffusionShader);
    var diffusionParamsBuffer = StoreBuffer((int)Buffers.DiffusionParams, ComputeManager.ConvertToBytes(_diffusionParams));
    var trailStatsBuffer = StoreBuffer((int)Buffers.TrailStats, ComputeManager.ConvertToBytes(_trailStats));

    var foodUniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = 1,
      _Ids = [_dataBuffers[(int)Buffers.Food]]
    };
    var diffusionParamsUniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = 0,
      _Ids = [diffusionParamsBuffer]
    };
    var trailStatsUniform = new RDUniform
    {
      UniformType = RenderingDevice.UniformType.StorageBuffer,
      Binding = 2,
      _Ids = [trailStatsBuffer]
    };

    _diffusionUniformSet = _rd.UniformSetCreate([diffusionParamsUniform, foodUniform, trailStatsUniform], _diffusionShader, 0);

    // Create FoodSpawn Shader
    _foodSpawnShader = _rd.ShaderCreateFromSpirV(GD.Load<RDShaderFile>("res://src/mycelium/foodspawn.glsl").GetSpirV());
    _foodSpawnPipeline = _rd.ComputePipelineCreate(_foodSpawnShader);
    _foodspawnUniformSet = _rd.UniformSetCreate([_dataUniforms[0],
                                                  _dataUniforms[1],
                                                  _dataUniforms[2],
                                                  _dataUniforms[4],
                                                  _dataUniforms[5],
                                                  ], _foodSpawnShader, 0);



    _texture1 = _dataBuffers[(int)Buffers.TrailRead] = _rd.TextureCreate(tf, new RDTextureView(), []);
    _toFree.Add(_texture1);
    _texture2 = _dataBuffers[(int)Buffers.TrailWrite] = _rd.TextureCreate(tf, new RDTextureView(), []);
    _toFree.Add(_texture2);
    _rd.TextureClear(_texture1, new Color(0, 0, 0, 0), 0, 1, 0, 1);
    _rd.TextureClear(_texture2, new Color(0, 0, 0, 0), 0, 1, 0, 1);


    _simulationTexturesSet[0] = CreateUniformSet(_texture1, _simulationShader, 1);
    _simulationTexturesSet[1] = CreateUniformSet(_texture2, _simulationShader, 2);

    _diffusionTexturesSet[0] = CreateUniformSet(_texture1, _diffusionShader, 1);
    _diffusionTexturesSet[1] = CreateUniformSet(_texture2, _diffusionShader, 2);
  }

  private void RenderProcess(FoodManager.FoodData[] foodBuffer, int index)
  {
    UpdateDataBuffer((int)Buffers.Food, ComputeManager.ConvertArrayToBytes(foodBuffer));
    UpdateDataBuffer((int)Buffers.SpecieParams, ComputeManager.ConvertArrayToBytes(_species));
    UpdateDataBuffer((int)Buffers.Params, ComputeManager.ConvertToBytes(_simulationParams));
    UpdateDataBuffer((int)Buffers.DiffusionParams, ComputeManager.ConvertToBytes(_diffusionParams));
    UpdateDataBuffer((int)Buffers.TrailStats, ComputeManager.ConvertToBytes(new TrailStats
    {
      RLeft = 0f,
      GLeft = 0f,
      BLeft = 0f,
      RRight = 0f,
      GRight = 0f,
      BRight = 0f
    }));



    _rd.TextureCopy(
      _texture1,
      _texture2,
      new Vector3(0f, 0f, 0f),
      new Vector3(0f, 0f, 0f),
      new Vector3(_simulationParams.Width, _simulationParams.Height, 1f),
      0,
      0,
      0,
      0);

    //_rd.BufferCopy(_dataBuffers[(int)Buffers.TrailRead], _dataBuffers[(int)Buffers.TrailWrite], 0, 0, trailSize);

    // simulation.glsl
    var computeList = _rd.ComputeListBegin();
    _rd.ComputeListBindComputePipeline(computeList, _simulationPipeline);
    _rd.ComputeListBindUniformSet(computeList, _dataUniformSet, 0);
    _rd.ComputeListBindUniformSet(computeList, _simulationTexturesSet[0], 1); // x
    _rd.ComputeListBindUniformSet(computeList, _simulationTexturesSet[1], 2); // x + 1

    _rd.ComputeListDispatch(computeList, (uint)(((_simulationParams.MaxAgent - 1) / 256) + 1), 1, 1);

    // foodspawn.glsl.
    _rd.ComputeListBindComputePipeline(computeList, _foodSpawnPipeline);
    _rd.ComputeListBindUniformSet(computeList, _foodspawnUniformSet, 0);
    _rd.ComputeListDispatch(computeList, 1, 1, 1);

    // diffusion.glsl.
    _rd.ComputeListBindComputePipeline(computeList, _diffusionPipeline);
    _rd.ComputeListBindUniformSet(computeList, _diffusionUniformSet, 0);
    _rd.ComputeListBindUniformSet(computeList, _diffusionTexturesSet[1], 1); // x - 1
    _rd.ComputeListBindUniformSet(computeList, _diffusionTexturesSet[0], 2); // x
    _rd.ComputeListDispatch(computeList, (uint)((((_simulationParams.Width * _simulationParams.Height) - 1) / 256) + 1), 1, 1);
    _rd.ComputeListEnd();
  }

  private void FreeComputeResources()
  {
    if (_rd != null)
    {
      foreach (var id in _toFree)
      {
        _rd.FreeRid(id);
      }
      _rd.FreeRid(_simulationShader);
      _rd.FreeRid(_diffusionShader);
    }
  }

}
