namespace PROCJAM;

using System;
using Godot;

[Tool]
[GlobalClass]
public partial class SpecieModifier : Resource
{
  [Export] public string DisplayName = "???";
  [Export] public Color DisplayColor;

  [Export] public float GrowthSpeed;
  [Export] public float GrowthInstability;
  [Export] public float Thickness;
  [Export] public bool Hunter;
  [Export] public bool Repulsive;
  [Export] public string Neutralized;
  [Export] public string FmodParam;
  // ...

}
