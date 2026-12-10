
namespace PROCJAM;

using Godot;


public class FoodManager
{

  public struct FoodData
  {
    public float X;
    public float Y;
    public int Stock;
    public int Id;
    public int MaxAgent;
    public int NumAgent;
    public bool IsInfinite;
  }


  public const int CAPACITY = 100;
  public int Count => _foods.Count;


  private readonly List<FoodData> _foods = [];
  private int _lastFoodCount;
  private int _foodId;
  private FoodSettings? _foodSettings;

  public FoodData CreateFood(Vector2 pos, int numAgent = 0, bool isInfinite = false)
  {
    return new FoodData()
    {
      X = pos.X,
      Y = pos.Y,
      Stock = _foodSettings.Stock,
      Id = _foodId++,
      MaxAgent = _foodSettings.MaxAgents,
      NumAgent = numAgent,
      IsInfinite = isInfinite,
    };
  }

  public void Reset(Simulation.SimulationParams simulationParams, FoodSettings foodSettings)
  {
    _foodSettings = foodSettings;
    _foods.Clear();
    _foodId = 0;

    var center = new Vector2(0.5f * simulationParams.Width, 0.5f * simulationParams.Height);
    var food = CreateFood(center, foodSettings.MaxAgents, true);
    _foods.Add(food);
    for (var i = 1; i < foodSettings.InitialCount; i++)
    {
      var pos = new Vector2(GD.Randf() * simulationParams.Width, GD.Randf() * simulationParams.Height);
      food = CreateFood(pos);
      _foods.Add(food);
    }
    _lastFoodCount = _foods.Count;
  }
  public bool TryAddAt(Vector2 pos, out FoodData food, int num = 0, bool isInfinite = false)
  {
    food = CreateFood(pos, num, isInfinite);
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
        _foods.Remove(_foods[i]);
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
