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
  private System.Reflection.FieldInfo[] _debugDiffusionParamsFields;
  private bool _debugPostProcess = false;


  public void PrintReflectiveDebugTools(FieldInfo[] fieldInfos, object targetStruct, TypedReference typedRef)
  {
    try
    {
      foreach (var p in fieldInfos)
      {
        if (p.FieldType == typeof(int))
        {
          var v = (int)p.GetValue(targetStruct)!;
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
            p.SetValueDirect(typedRef, Math.Clamp(v, attrib?.Min ?? int.MinValue, attrib?.Max ?? int.MaxValue));
          }
        }
        else if (p.FieldType == typeof(float))
        {
          var v = (float)p.GetValue(targetStruct)!;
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
            p.SetValueDirect(typedRef, Math.Clamp(v, attrib?.Min ?? float.MinValue, attrib?.Max ?? float.MaxValue));
          }
        }
        else if (p.FieldType == typeof(bool))
        {
          var v = (bool)p.GetValue(targetStruct)!;
          var displayOnly = p.GetCustomAttributes<DisplayOnly>().ToArray().Length != 0;
          if (displayOnly)
          {
            ImGui.LabelText(p.Name, v.ToString());
          }
          else if (ImGui.Checkbox(p.Name, ref v))
          {
            p.SetValueDirect(typedRef, v);
          }

        }
      }
    }
    catch (Exception e)
    {
      GD.PrintErr(e);
    }
  }

  public void PrintDebug()
  {
    ImGui.Begin("Simulation Debug", ImGuiWindowFlags.AlwaysAutoResize);
    if (!_initDebug)
    {
      _debugSimulationParamsFields = typeof(SimulationParams).GetFields();
      _debugDiffusionParamsFields = typeof(DiffusionParams).GetFields();
      _initDebug = true;
    }

    if (ImGui.CollapsingHeader("Simulation Params"))
    {
      PrintReflectiveDebugTools(_debugSimulationParamsFields, _simulationParams, __makeref(_simulationParams));
    }
    if (ImGui.CollapsingHeader("Diffusion Params"))
    {
      PrintReflectiveDebugTools(_debugDiffusionParamsFields, _diffusionParams, __makeref(_diffusionParams));
    }
    if (ImGui.CollapsingHeader("Display Params"))
    {
      try
      {
        if (ImGui.Checkbox("Post-Process", ref _debugPostProcess))
        {
          View2D.ProcessMode = _debugPostProcess ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
          View2D.Visible = !_debugPostProcess;
          View2D.MouseFilter = _debugPostProcess ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
          ((Control)View2D.GetChild(0)).MouseFilter = _debugPostProcess ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
          View3D.Visible = _debugPostProcess;
          View2D.MouseFilter = _debugPostProcess ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        }
        foreach (var propertyDict in _displayShaderMaterial.GetPropertyList())
        {
          var name = (string)propertyDict["name"];
          var type = (Variant.Type)(int)propertyDict["type"];
          var hint = ((string)propertyDict["hint_string"]).Split(',');


          if (type == Variant.Type.Float && hint.Length > 0)
          {
            name = name.Split('/')[1];

            var value = (float)_displayShaderMaterial.GetShaderParameter(name);
            if (ImGui.DragFloat(name, ref value, 0.01f, float.Parse(hint[0]), float.Parse(hint[1])))
            {
              _displayShaderMaterial.SetShaderParameter(name, value);
            }
          }
        }
      }
      catch (Exception e)
      {
        GD.PrintErr(e);
      }

    }

    if (ImGui.Button("Set Default Params"))
    {
      _simulationParams = GetDefaultParams();
      _diffusionParams = GetDefaultDiffusionParams(_simulationParams.Width, _simulationParams.Height);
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
