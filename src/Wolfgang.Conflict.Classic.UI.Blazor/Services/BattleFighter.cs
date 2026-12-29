using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Players;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.UI.Blazor.Services;

/// <summary>One side of a battle on the screen.</summary>
/// <param name="Unit">The unit as it was before the battle; <see langword="null"/> for a factory.</param>
/// <param name="Side">Who owns it; <see langword="null"/> for a neutral factory.</param>
/// <param name="Tile">Where it stands.</param>
/// <param name="IsAttacker">True for the one that started the battle.</param>
public sealed record BattleFighter(Unit? Unit, Side? Side, Tile Tile, bool IsAttacker)
{
    /// <summary>Its short name.</summary>
    public string Name => Unit?.Type.ShortName ?? "Factory";
}
