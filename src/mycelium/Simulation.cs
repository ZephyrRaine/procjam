namespace PROCJAM;

using ComputeShader.Compute;
using Godot;
using static Godot.CanvasItem;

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
  }

  private struct SimulationParams
  {
    [Range<int>(0, 250000, 1000)]
    public int NumAgents;
    [Range<int>(0, 512, 1)]
    public int Spawn_x;
    [Range<int>(0, 512, 1)]
    public int Spawn_y;
    [Range<int>(128, 2048, 128)]
    public int Width;
    [Range<int>(128, 2048, 128)]
    public int Height;

    [Range<float>(0, 120, 1)]
    public float Life;


    [Range<float>(0, 120, 1)]
    public float MoveSpeed;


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
    [DisplayOnly()]
    public float Delta;
    [DisplayOnly()]
    public float Time;
    public bool SpawnOnFoundFood;
  };

  public struct DiffusionParams
  {
    public int Width;
    public int Height;
    public float Delta;
    public float EvaporateSpeed;
    public float DiffuseSpeed;
    public int NumFoods;
    public int FoodRadius;
  };


  private struct AgentData
  {
    public float X;
    public float Y;
    public float Angle;
    public float RemainingLife;
    public uint SpeciesIndex;
    public float TrailId;
    public float NextSpawnX;
    public float NextSpawnY;
  }

  private struct FoodData
  {
    public float X;
    public float Y;
  }

  private SimulationParams GetDefaultParams()
  {
    // return new SimulationParams()
    // {
    //   NumAgents = 1_000_000,
    //   Spawn_x = 512,
    //   Spawn_y = 512,
    //   Width = 1024,
    //   Height = 1024,
    //   Life = 2f,
    //   MoveSpeed = 20f,
    //   SensorSize = 1,
    //   SensorOffsetDst = 30.0f,
    //   SensorAngleDegrees = 35.0f,
    //   TurnSpeed = 24f,
    //   TrailWeight = 1f,
    //   Delta = 0,
    // };
    return new SimulationParams()
    {
      NumAgents = 300_000,
      Spawn_x = 512,
      Spawn_y = 512,
      Width = 1024,
      Height = 1024,
      Life = 10,
      MoveSpeed = 40f,
      SensorSize = 1,
      SensorOffsetDst = 25.0f,
      SensorAngleDegrees = 30.0f,
      TurnSpeed = 6f,
      TrailWeight = 10f,
      SpawnOnFoundFood = true,
      Delta = 0,
    };
    // Compute Shader Repo Params: 
    // return new SimulationParams()
    // {
    //   NumAgents = 300000,
    //   Spawn_x = 512,
    //   Spawn_y = 512,
    //   Width = 1920,
    //   Height = 1080,
    //   Life = 40,
    //   LifeRandRatio = 1f,
    //   MoveSpeed = 40f,
    //   SensorSize = 1,
    //   SensorOffsetDst = 25.0f,
    //   SensorAngleDegrees = 30.0f,
    //   TurnSpeed = 1f,
    //   TrailWeight = 40f,
    //   Delta = 0,
    // };
    // Debug Config: 
    //   return new SimulationParams()
    //   {
    //     NumAgents = 10,
    //     Spawn_x = 64,
    //     Spawn_y = 64,
    //     Width = 128,
    //     Height = 128,
    //     Life = 10,
    //     LifeRandRatio = 5f,
    //     MoveSpeed = 50f,
    //     SensorSize = 1,
    //     SensorOffsetDst = 25.0f,
    //     SensorAngleDegrees = 30.0f,
    //     TurnSpeed = 5f,
    //     TrailWeight = 10f,
    //     Delta = 0,
    //   };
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
      NumFoods = 10,
      FoodRadius = 10,
    };
    // Compute Shader Repo Params: : 
    // return new DiffusionParams()
    // {
    //   Width = width,
    //   Height = height,
    //   Delta = 0f,
    //   EvaporateSpeed = 0.4f,
    //   DiffuseSpeed = 3f * 2 * 2,
    // };
  }

  [Export] public int StepPerFrame { get; set; } = 1;

  [Export] public TextureRect TextureRect { get; set; }
  [Export] public Viewport Viewport;
  [Export] public Camera2D Camera;
  [Export] public MeshInstance3D MeshInstance;
  private ComputeManager? _computeManager;
  private SimulationParams _simulationParams;
  private DiffusionParams _diffusionParams;

  private ImageTexture _trailsDisplayTexture;
  private byte[] _trailsReadData;
  private ImageTexture _environmentDisplayTexture;
  private byte[] _environmentReadData;
  private Sprite2D _displaySprite;
  private double _time;
  private ViewportTexture _viewportTexture;
  private ShaderMaterial _displayShaderMaterial;
  private readonly List<FoodData> _foods = [];
  private int _lastFoodCount;
  private float _min_scale;

  public override void _Ready()
  {
    _simulationParams = GetDefaultParams();
    _diffusionParams = GetDefaultDiffusionParams(_simulationParams.Width, _simulationParams.Height);
    InitCompute();
    InitDisplay();
  }

  private void InitCompute()
  {
    //Managers init
    _computeManager = new ComputeManager();

    // Shader compute does the init now
    var agents = new AgentData[_simulationParams.NumAgents];

    for (var i = 0; i < agents.Length; i++)
    {
      agents[i] = new AgentData()
      {
        // X = ((float)GD.RandRange(-1f, 1f) * _simulationParams.Width / 4) + (_simulationParams.Spawn_x),
        // Y = ((float)GD.RandRange(-1f, 1f) * _simulationParams.Height / 4) + (_simulationParams.Spawn_y),
        X = ((float)GD.RandRange(-1f, 1f) * 50) + _simulationParams.Spawn_x,
        Y = ((float)GD.RandRange(-1f, 1f) * 50) + _simulationParams.Spawn_y,
        RemainingLife = GD.Randf() * _simulationParams.Life,
        Angle = GD.Randf() * (float)Math.Tau,
        NextSpawnX = _simulationParams.Spawn_x,
        NextSpawnY = _simulationParams.Spawn_y
      };
    }

    var _foodsBuffer = new FoodData[100];

    for (var i = 0; i < _diffusionParams.NumFoods; i++)
    {
      _foodsBuffer[i] = new FoodData()
      {
        X = GD.Randf() * _simulationParams.Width,
        Y = GD.Randf() * _simulationParams.Height,
      };
      _foods.Add(_foodsBuffer[i]);
    }

    _lastFoodCount = _foods.Count;

    // EnvironmentImage generated by res://src/environment/fractal.gdshader
    _viewportTexture = Viewport.GetTexture();
    var environmentImage = _viewportTexture.GetImage();
    environmentImage.Convert(Image.Format.Rgba8);
    _environmentDisplayTexture = ImageTexture.CreateFromImage(environmentImage);
    _environmentReadData = environmentImage.GetData();

    // Agents trail map 
    var trailsImage = Image.CreateEmpty(
      _simulationParams.Width,
      _simulationParams.Height,
      false,
      Image.Format.Rgba8);
    _trailsDisplayTexture = ImageTexture.CreateFromImage(trailsImage);
    _trailsReadData = trailsImage.GetData();

    _computeManager
      .AddPipeline("res://src/mycelium/simulation.glsl", (uint)_simulationParams.NumAgents, 1, 1)
      .StoreAndAddStep((int)Buffers.Agent, agents)
      .StoreAndAddStep((int)Buffers.Params, _simulationParams)
      .StoreAndAddStep((int)Buffers.Environment, _environmentReadData)
      .StoreAndAddStep((int)Buffers.TrailRead, _trailsReadData)
      .StoreAndAddStep((int)Buffers.TrailWrite, _trailsReadData)
      .Build();


    // Diffuse Pipeline
    _computeManager
        .AddPipeline("res://src/mycelium/diffusion.glsl", (uint)(_simulationParams.Width * _simulationParams.Height), 1, 1)
        .StoreAndAddStep((int)Buffers.DiffusionParams, _diffusionParams)
        // Double buffer, so we can scan and update without mutation to the current state
        // Note that it reuses buffers from the previous, but swaps them.
        // This allows us to not allocate memory for new ones.
        .AddStep((int)Buffers.TrailWrite)
        .AddStep((int)Buffers.TrailRead)
        .StoreAndAddStep((int)Buffers.Food, _foodsBuffer)
        .Build();

  }

  public void InitDisplay()
  {
    //This is where we can change the rendering, I'll make tools one day I swear
    _displayShaderMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/display/DisplayShader.gdshader") };
    _displayShaderMaterial.SetShaderParameter("trailMap", _trailsDisplayTexture);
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
      // We are using a different texture in case we want to upscale, etc.
      // This could change, without impacting the way the world is represented
      Texture = ImageTexture.CreateFromImage(
            Image.CreateEmpty(_simulationParams.Width, _simulationParams.Height, false, Image.Format.Rgba8)
        ),
      Material = _displayShaderMaterial,
      Scale = new Vector2(_min_scale, _min_scale)
    };

    // _displaySprite.Visible = true;

    // Add it to the world
    AddChild(_displaySprite);

    var meshMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/display/height_map.gdshader") };
    meshMaterial.SetShaderParameter("trailMap", _trailsDisplayTexture);
    meshMaterial.SetShaderParameter("environmentMap", Viewport.GetTexture());
    MeshInstance.Mesh.SurfaceSetMaterial(0, meshMaterial);
  }

  public override void _Process(double delta)
  {
    CheckMouseInteraction();
    StepSimulation(delta);
    PrintDebug();
  }

  public void StepSimulation(double delta)
  {
    if (_computeManager is null)
    {
      return;
    }

    _time += delta;

    if (_computeManager.JustSynced)
    {
      if (_lastFoodCount != _foods.Count)
      {
        var foodBuffer = new FoodData[100];
        for (var i = 0; i < _foods.Count; i++)
        {
          foodBuffer[i] = _foods[i];
        }
        _computeManager.UpdateBuffer((int)Buffers.Food, foodBuffer);
        _diffusionParams.NumFoods = _foods.Count;
        _lastFoodCount = _foods.Count;
      }
      _computeManager.UpdateBuffer((int)Buffers.TrailWrite, _trailsReadData);
      _computeManager.UpdateBuffer((int)Buffers.Params, _simulationParams);
      _computeManager.UpdateBuffer((int)Buffers.DiffusionParams, _diffusionParams);
    }

    _simulationParams = _simulationParams with
    {
      Delta = (float)delta,
      Time = (float)_time,
    };

    _diffusionParams = _diffusionParams with
    {
      Delta = (float)delta
    };

    _computeManager.Execute();

    if (_computeManager.JustSynced)
    {
      _trailsReadData = _computeManager.GetDataFromBuffer((int)Buffers.TrailRead);
      _trailsDisplayTexture.Update(
        Image.CreateFromData(
          _simulationParams.Width,
          _simulationParams.Height,
          false,
          Image.Format.Rgba8,
          _trailsReadData)
      );

      //This is what we need to update the environment if we want it to "move"
      var environmentImage = _viewportTexture.GetImage();
      environmentImage.Convert(Image.Format.Rgba8);
      _computeManager.UpdateBuffer((int)Buffers.Environment, environmentImage.GetData());
    }

  }

  public void ResetSimulation()
  {
    FreeSimulation();
    InitCompute();
    InitDisplay();
  }

  public void FreeSimulation()
  {
    _computeManager?.CleanUp();
    _computeManager = null;
    if (IsInstanceValid(_displaySprite))
    {
      _displaySprite.Free();
    }
    _time = 0f;
  }
}
