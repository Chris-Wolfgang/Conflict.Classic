using Wolfgang.Conflict.Classic.Engine.Hex;

namespace Wolfgang.Conflict.Classic.Engine.Map;

/// <summary>A move the computer player makes on the first turn of a map.</summary>
/// <param name="From">Where the unit stands at the start.</param>
/// <param name="To">Where it goes.</param>
public sealed record OpeningMove(HexCoord From, HexCoord To);
