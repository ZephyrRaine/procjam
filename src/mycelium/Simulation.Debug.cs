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
  private FieldInfo[] _debugSimulationParamsFields;
  private FieldInfo[] _debugDiffusionParamsFields;
  private FieldInfo[] _debugSpecieParamsFields;
  private FieldInfo[] _debugTrailStatsFields;
  private bool _debugPostProcess = false;

  private string[] _fmodParams =
  [
    "zoom_level",
    "growth_rate"
  ];

  private string[] _fmodParamsTraits =
  [
    "noise1",
    "basse2",
    "noise2",
    "noise4",
    "pad4",
    "pluck1",
    "pluck2",
    "pluck3",
    "pluck4",
  ];

  private string[] _fmodTraitsSubParams =
  [
    "_intensity",
    "_pan"
  ];

  uint flagHelper(bool r, bool g, bool b, bool a)
  {
    uint flag = 0;
    flag += r ? 1u : 0u;
    flag += g ? 2u : 0u;
    flag += b ? 4u : 0u;
    flag += a ? 8u : 0u;
    return flag;
  }

  // Moved out of GetDefaultSpecies (delete the local version there; the calls on lines 164-165 stay the same)
  private static uint trailHelper(Vector4 color)
  {
    var combinedColor = (((uint)Math.Round(((color.W * 0.5) + 0.5) * 255.0)) << 24) |
    (((uint)Math.Round(((color.Z * 0.5) + 0.5) * 255.0)) << 16) |
    (((uint)Math.Round(((color.Y * 0.5) + 0.5) * 255.0)) << 8) |
    ((uint)Math.Round(((color.X * 0.5) + 0.5) * 255.0));
    return combinedColor;
  }

  // C# copy of parseCombinedColor in simulation.glsl
  private static Vector4 parseCombinedColor(uint combinedColor)
  {
    var bitMask = 255u;
    var alpha = ((combinedColor >> 24) & bitMask) / 255.0f;
    var blue = ((combinedColor >> 16) & bitMask) / 255.0f;
    var green = ((combinedColor >> 8) & bitMask) / 255.0f;
    var red = (combinedColor & bitMask) / 255.0f;
    return new Vector4(red, green, blue, alpha);
  }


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
        else if (p.Name.Contains("Flag"))
        {
          var v = (uint)p.GetValue(targetStruct)!;
          var changed = ImGui.CheckboxFlags("r", ref v, 1);
          ImGui.SameLine();
          changed |= ImGui.CheckboxFlags("g", ref v, 2);
          ImGui.SameLine();
          changed |= ImGui.CheckboxFlags("b", ref v, 4);
          ImGui.SameLine();
          changed |= ImGui.CheckboxFlags("a", ref v, 8);
          ImGui.SameLine();
          ImGui.Text(p.Name);
          if (changed)
          {
            p.SetValueDirect(typedRef, v);
          }
        }
        else if (p.Name == nameof(SpeciesParams.TrailPref))
        {
          var pref = parseCombinedColor((uint)p.GetValue(targetStruct)!) * 2 - Vector4.One;   // same as simulation.glsl:308
          var v = new System.Numerics.Vector4(pref.X, pref.Y, pref.Z, pref.W);
          if (ImGui.SliderFloat4(p.Name, ref v, -1f, 1f, "%.1f", ImGuiSliderFlags.AlwaysClamp))
          {
            p.SetValueDirect(typedRef, trailHelper(new Vector4(v.X, v.Y, v.Z, v.W)));
          }
        }
      }
    }
    catch (Exception e)
    {
      GD.PrintErr(e);
    }
  }

  public void SetDebugPostProcess(bool b)
  {
    _debugPostProcess = b;
    View2D.ProcessMode = b ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
    View2D.Visible = !b;
    View2D.MouseFilter = b ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
    ((Control)View2D.GetChild(0)).MouseFilter = b ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
    View3D.Visible = b;
    View2D.MouseFilter = b ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
    FinalDisplay.Visible = b;
  }

  public void PrintDebug()
  {
    ImGui.Begin("Simulation Debug", ImGuiWindowFlags.AlwaysAutoResize);
    if (!_initDebug)
    {
      _debugSimulationParamsFields = typeof(SimulationParams).GetFields();
      _debugDiffusionParamsFields = typeof(DiffusionParams).GetFields();
      _debugSpecieParamsFields = typeof(SpeciesParams).GetFields();
      _debugTrailStatsFields = typeof(TrailStats).GetFields();
      _initDebug = true;
    }
    if (ImGui.CollapsingHeader("Species Params"))
    {
      for (var i = 0; i < _species.Length; i++)
      {
        ImGui.PushID(i);
        if (ImGui.CollapsingHeader($"{i}"))
        {
          PrintReflectiveDebugTools(_debugSpecieParamsFields, _species[i], __makeref(_species[i]));
        }
        ImGui.PopID();
      }
    }

    if (ImGui.CollapsingHeader("Simulation Params"))
    {
      PrintReflectiveDebugTools(_debugSimulationParamsFields, _simulationParams, __makeref(_simulationParams));
    }
    if (ImGui.CollapsingHeader("Diffusion Params"))
    {
      PrintReflectiveDebugTools(_debugDiffusionParamsFields, _diffusionParams, __makeref(_diffusionParams));
    }
    if (ImGui.CollapsingHeader("Trail Stats"))
    {
      PrintReflectiveDebugTools(_debugTrailStatsFields, _trailStats, __makeref(_trailStats));
    }
    if (ImGui.CollapsingHeader("Display Params"))
    {
      try
      {
        if (ImGui.Checkbox("Post-Process", ref _debugPostProcess))
        {
          SetDebugPostProcess(_debugPostProcess);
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
    if (ImGui.CollapsingHeader("Music Params"))
    {
      //FmodGodot.FmodAudioServer.PlayOneShotWithParam();
      foreach (var p in _fmodParams)
      {
        var v = FmodGameManager.Instance.GetParameter("event:/music", p);
        if (ImGui.SliderFloat(p, ref v, 0f, 1f))
        {
          FmodGameManager.Instance.SetParameter("event:/music", p, v);
        }
      }

      foreach (var p in _fmodParamsTraits)
      {
        foreach (var s in _fmodTraitsSubParams)
        {
          var name = $"{p}{s}";
          var v = FmodGameManager.Instance.GetParameter("event:/music", name);
          if (ImGui.SliderFloat(name, ref v, 0f, 1f))
          {
            FmodGameManager.Instance.SetParameter("event:/music", name, v);
          }
        }
      }

      var volume = FmodGameManager.Instance.GetBusVolume("bus:/");
      if (ImGui.SliderFloat("volume", ref volume, 0f, 1f))
      {
        FmodGameManager.Instance.SetBusVolume("bus:/", volume);
      }
    }


    if (ImGui.Button("Set Default Params"))
    {
      _simulationParams = GetDefaultParams();
      _diffusionParams = GetDefaultDiffusionParams(_simulationParams.Width, _simulationParams.Height);
      _species = GetDefaultSpecies();
    }

    if (ImGui.Button("Clear"))
    {
      // FreeSimulation();
    }
    if (ImGui.Button("Reset"))
    {
      ResetSimulation();
    }
    ImGui.End();
  }
}
