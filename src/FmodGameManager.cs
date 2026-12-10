using Godot;

using FmodSharp;
using ImGuiNET;
using System.Linq;


public partial class FmodGameManager : Node
{
  public static FmodGameManager Instance { get; private set; }

  Dictionary<string, FmodEvent> currentEvents = [];
  List<FmodBank> fmodBanks = [];
  HashSet<string> _globalParameterNames = [];

  public override void _Ready()
  {
    Instance = this;
    fmodBanks.Add(FmodServerWrapper.LoadBank("res://assets/audio/Desktop/Master.strings.bank")!);
    fmodBanks.Add(FmodServerWrapper.LoadBank("res://assets/audio/Desktop/Master.bank")!);

    foreach (Godot.Collections.Dictionary desc in FmodServerWrapper.GetGlobalParameterDescList())
      _globalParameterNames.Add((string)desc["name"]);
  }

  public float GetBusVolume(string bus) => FmodServerWrapper.GetBus(bus)!.Volume;

  public void SetBusVolume(string bus, float volume) => FmodServerWrapper.GetBus(bus)!.Volume = volume;

  public void PlayOneShot(string eventId) => FmodServerWrapper.PlayOneShot(eventId);

  public void PlayEvent(string eventId)
  {
    var fmodEvent = FmodServerWrapper.CreateEventInstance(eventId);
    AddChild(fmodEvent);
    if (fmodEvent != null)
    {
      if (currentEvents.ContainsKey(eventId))
      {
        currentEvents[eventId].Stop();
        // currentEvents[eventId].QueueFree();
        // currentEvents.Remove(eventId);
        currentEvents[eventId].Start();
      }
      else
      {
        currentEvents.Add(eventId, fmodEvent);
        fmodEvent.Start();
      }
    }
  }

  public void StopEvent(string eventId)
  {
    if (currentEvents.ContainsKey(eventId))
    {
      currentEvents[eventId].Stop();
      currentEvents[eventId].QueueFree();
      currentEvents.Remove(eventId);
    }
  }

  public void SetParameter(string eventId, string parameterName, float value)
  {
    if (_globalParameterNames.Contains(parameterName))
      SetGlobalParameter(parameterName, value);
    else if (currentEvents.TryGetValue(eventId, out var fmodEvent))
      fmodEvent.SetParameterByName(parameterName, value);
  }

  public void SetParameter(string eventId, string parameterName, string value)
  {
    if (_globalParameterNames.Contains(parameterName))
      SetGlobalParameter(parameterName, value);
    else if (currentEvents.TryGetValue(eventId, out var fmodEvent))
      fmodEvent.SetParameterByNameWithLabel(parameterName, value);
  }

  public float GetParameter(string eventId, string parameterName)
  {
    if (_globalParameterNames.Contains(parameterName))
    {
      return GetGlobalParameter(parameterName);
    }
    else if (currentEvents.TryGetValue(eventId, out var fmodEvent))
    {
      return fmodEvent.GetParameterByName(parameterName);
    }
    return 0f;
  }


  internal void SetGlobalParameter(string parameterName, string parameterLabel)
  {
    FmodServerWrapper.SetGlobalParameterByNameWithLabel(parameterName, parameterLabel);
  }

  internal void SetGlobalParameter(string parameterName, float parameterValue)
  {
    FmodServerWrapper.SetGlobalParameterByName(parameterName, parameterValue);
  }

  internal float GetGlobalParameter(string parameterName)
  {
    return FmodServerWrapper.GetGlobalParameterByName(parameterName);
  }

  public void PrintDebugWindow()
  {
    if (OS.IsDebugBuild())
    {
      ImGui.Begin("Fmod Debugger");
      try
      {
        if (ImGui.CollapsingHeader("events"))
        {
          var tableFlags = ImGuiTableFlags.BordersV | ImGuiTableFlags.BordersOuterH |
                           ImGuiTableFlags.Resizable | ImGuiTableFlags.RowBg |
                           ImGuiTableFlags.NoBordersInBody;
          var treeNodeFlags = ImGuiTreeNodeFlags.SpanAllColumns | ImGuiTreeNodeFlags.DefaultOpen;

          if (ImGui.BeginTable("events_table", 2, tableFlags))
          {
            ImGui.TableSetupColumn("Event");
            ImGui.TableSetupColumn("Value", ImGuiTableColumnFlags.WidthFixed, 150f);
            ImGui.TableHeadersRow();

            foreach (var e in currentEvents)
            {
              ImGui.TableNextRow();
              ImGui.TableNextColumn();
              bool open = ImGui.TreeNodeEx(e.Key, treeNodeFlags);
              ImGui.TableNextColumn();
              if (open)
              {
                var eventDesc = FmodServerWrapper.GetEvent(e.Key);
                if (eventDesc != null)
                {
                  foreach (GodotObject paramDesc in (Godot.Collections.Array)eventDesc.Call("get_parameters"))
                  {
                    if (paramDesc.Call("is_global").AsBool())
                      continue;
                    var name = paramDesc.Call("get_name").AsString();
                    var value = e.Value.GetParameterByName(name);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TreeNodeEx(name, ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.Bullet | ImGuiTreeNodeFlags.NoTreePushOnOpen | ImGuiTreeNodeFlags.SpanAllColumns);
                    ImGui.TableNextColumn();
                    ImGui.Text(value.ToString());
                  }
                }
                ImGui.TreePop();
              }
            }

            ImGui.EndTable();
          }
        }

        if (ImGui.CollapsingHeader("global parameters"))
        {
          var tableFlags = ImGuiTableFlags.BordersV | ImGuiTableFlags.BordersOuterH |
                           ImGuiTableFlags.Resizable | ImGuiTableFlags.RowBg |
                           ImGuiTableFlags.NoBordersInBody;

          if (ImGui.BeginTable("globals_table", 2, tableFlags))
          {
            ImGui.TableSetupColumn("Parameter");
            ImGui.TableSetupColumn("Value", ImGuiTableColumnFlags.WidthFixed, 150f);
            ImGui.TableHeadersRow();

            foreach (Godot.Collections.Dictionary g in FmodServerWrapper.GetGlobalParameterDescList().Select(v => (Godot.Collections.Dictionary)v))
            {
              var name = (string)g["name"];
              ImGui.TableNextRow();
              ImGui.TableNextColumn();
              ImGui.TextUnformatted(name);
              ImGui.TableNextColumn();
              ImGui.Text(FmodServerWrapper.GetGlobalParameterByName(name).ToString());
            }

            ImGui.EndTable();
          }
        }
      }
      catch (Exception e)
      {
        GD.PrintErr(e);
      }
      finally
      {
        ImGui.End();
      }
    }
  }
}
