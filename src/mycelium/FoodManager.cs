
namespace PROCJAM;

using System.Runtime.CompilerServices;
using Godot;


public class FoodManager
{
  public const int MAX_SPECIES = 3;

  public struct NestData
  {
    public int NumAgent;
    public int SwarmCell;    // HUNT TEST: written by the shader
    public float SwarmTime;
    public uint Specie;
    public float GrowthCarry;
    public int ToSpawn;      // agents to create: foodspawn.glsl spawns them once and sets it back to 0
  }

  // MAX_SPECIES nests stored inside the struct, like Nest[MAX_SPECIES] in GLSL
  [InlineArray(MAX_SPECIES)]
  public struct NestArray
  {
    private NestData _element;
  }

  public struct FoodData
  {
    public float X;
    public float Y;
    public int Stock;
    public int Id;
    public int MaxLife;
    public int MaxAgents;
    public bool IsInfinite;
    public NestArray Nests;
  }


  public const int CAPACITY = 100;
  public int Count => _foods.Count;


  private readonly List<FoodData> _foods = [];
  private int _lastFoodCount;
  private int _foodId;
  private FoodSettings? _foodSettings;
  private int _maxLife;

  // numAgent: agents to spawn in the nest of this specie (created on the GPU by foodspawn.glsl)
  public FoodData CreateFood(Vector2 pos, int numAgent = 0, bool isInfinite = false, uint specie = 0)
  {
    var food = new FoodData()
    {
      X = pos.X,
      Y = pos.Y,
      Stock = _foodSettings.Stock,
      Id = _foodId++,
      MaxLife = _maxLife,
      MaxAgents = _foodSettings.MaxAgents,
      IsInfinite = isInfinite,
    };
    for (var i = 0; i < MAX_SPECIES; i++)
    {
      food.Nests[i].Specie = (uint)i;
    }

    food.Nests[(int)specie].ToSpawn = numAgent; // NumAgent stays 0: foodspawn.glsl adds them when it creates them

    return food;
  }

  public void Reset(Simulation.SimulationParams simulationParams, FoodSettings foodSettings)
  {
    _foodSettings = foodSettings;
    _maxLife = (int)simulationParams.MaxLife;
    _foods.Clear();
    _foodId = 0;

    var center = new Vector2(0.5f * simulationParams.Width, 0.5f * simulationParams.Height);
    var food = CreateFood(center, foodSettings.StartAgents, true);
    _foods.Add(food);
    for (var i = 1; i < foodSettings.InitialCount; i++)
    {
      var pos = new Vector2(GD.Randf() * simulationParams.Width, GD.Randf() * simulationParams.Height);
      food = CreateFood(pos);
      _foods.Add(food);
    }
    _lastFoodCount = _foods.Count;
  }
  public bool TryAddAt(Vector2 pos, int num = 0, bool isInfinite = false, uint specie = 0)
  {
    FoodData food = CreateFood(pos, num, isInfinite, specie);
    if (Count < CAPACITY)
    {
      _foods.Add(food);
      return true;
    }
    else
    {
      return false;
    }
  }
  public void RemoveAt(Vector2 pos)
  {
    for (var i = _foods.Count - 1; i >= 0; i--)
    {
      var f = _foods[i];
      var fCenter = new Vector2(f.X, f.Y);
      var squared_radius = _foodSettings.Radius * _foodSettings.Radius;
      if (fCenter.DistanceSquaredTo(pos) < squared_radius)
      {
        _foods.RemoveAt(i);
      }
    }
  }
  // Create a fixed sized food buffer
  public FoodData[] ToGpuBuffer()
  {
    var foodBuffer = new FoodData[CAPACITY];
    _foods.CopyTo(foodBuffer);
    return foodBuffer;
  }
  //
  public FoodData[] UpdateFromGpuBuffer(FoodData[] gpuFoods)
  {
    for (var i = 0; i < Count; i++)
    {
      for (var j = 0; j < _lastFoodCount; j++)
      {
        if (_foods[i].Id == gpuFoods[j].Id)
        {
          _foods[i] = gpuFoods[j];
          break;
        }
      }
    }
    _foods.RemoveAll(food => food.Stock <= 0 && !food.IsInfinite);
    _lastFoodCount = Count;
    var foodBuffer = ToGpuBuffer();
    return foodBuffer;
  }

}
