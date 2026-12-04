namespace PROCJAM;

using FmodGodot;
using Godot;
using Chickensoft.AutoInject;
using Chickensoft.Introspection;

// Apply all of the AutoInject mixins at once:
[Meta(typeof(IAutoNode))]
public partial class Game : Control
{

}
