namespace PROCJAM;

using System.Linq;
using System.Reflection;
using Godot;
using ImGuiNET;

public partial class Simulation : Node
{
  [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
  public class RangeAttribute<T> : Attribute
  {
    public T Min { get; }
    public T Max { get; }
    public T Increment { get; }

    public RangeAttribute(T min, T max, T increment)
    {
      Min = min;
      Max = max;
      Increment = increment;
    }
  }

  [AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
  public class DisplayOnly : Attribute
  {
    public DisplayOnly()
    {

    }
  }


  private bool _initDebug = false;
  private System.Reflection.FieldInfo[] _debugSimulationParamsFields;

  public void PrintDebug()
  {
    ImGui.Begin("Simulation Debug", ImGuiWindowFlags.AlwaysAutoResize);
    if (!_initDebug)
    {
      var type = typeof(SimulationParams);
      _debugSimulationParamsFields = type.GetFields();

      _initDebug = true;
    }

    try
    {
      foreach (var p in _debugSimulationParamsFields)
      {
        if (p.FieldType == typeof(int))
        {
          var v = (int)p.GetValue(_simulationParams)!;
          var allAttribs = p.GetCustomAttributes<RangeAttribute<int>>().ToArray();
          var displayOnly = p.GetCustomAttributes<DisplayOnly>().ToArray().Length != 0;

          RangeAttribute<int>? attrib = null;
          if (allAttribs.Length > 0)
          {
            attrib = allAttribs[0];
          }

          var step = attrib?.Increment ?? 1;
          if (displayOnly)
          {
            ImGui.LabelText(p.Name, v.ToString());
          }
          else if (ImGui.InputInt(p.Name, ref v, step, step * 10))
          {
            p.SetValueDirect(__makeref(_simulationParams), Math.Clamp(v, attrib?.Min ?? int.MinValue, attrib?.Max ?? int.MaxValue));
          }
        }
        else if (p.FieldType == typeof(float))
        {
          var v = (float)p.GetValue(_simulationParams)!;
          var allAttribs = p.GetCustomAttributes<RangeAttribute<float>>().ToArray();
          var displayOnly = p.GetCustomAttributes<DisplayOnly>().ToArray().Length != 0;

          RangeAttribute<float>? attrib = null;
          if (allAttribs.Length > 0)
          {
            attrib = allAttribs[0];
          }

          var step = attrib?.Increment ?? 1;
          if (displayOnly)
          {
            ImGui.LabelText(p.Name, v.ToString());
          }
          else if (ImGui.InputFloat(p.Name, ref v, step, step * 10))
          {
            p.SetValueDirect(__makeref(_simulationParams), Math.Clamp(v, attrib?.Min ?? float.MinValue, attrib?.Max ?? float.MaxValue));
          }
        }
      }
    }
    catch (Exception e)
    {
      GD.PrintErr(e);
    }

    if (ImGui.Button("Set Default Params"))
    {
      _simulationParams = GetDefaultParams();
    }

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
