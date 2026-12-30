using System.Collections.Generic;
using System.Linq;
using Wolfgang.Conflict.Classic.Engine.Hex;
using Wolfgang.Conflict.Classic.Engine.Map;
using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Strategy;

/// <summary>
/// The areas the bridges divide a map's land into. The original game numbers
/// them, and its computer player keeps ground units to their own area while
/// there is something to do there.
/// </summary>
internal sealed class LandAreas
{
    private readonly MapDefinition _map;
    private readonly Dictionary<HexCoord, int> _areaOf = [];



    public LandAreas(MapDefinition map)
    {
        _map = map;
        var areas = 0;
        foreach (var hex in map.Tiles.Keys.Where(hex => IsLand(hex) && !_areaOf.ContainsKey(hex)))
        {
            Fill(hex, areas++);
        }
    }



    /// <summary>
    /// True if a ground unit gets from one hex to the other without crossing a
    /// whole bridge. A bridge belongs to the areas on both of its ends.
    /// </summary>
    public bool AreConnected(HexCoord one, HexCoord other)
        => AreasOf(one).Intersect(AreasOf(other)).Any();



    private IEnumerable<int> AreasOf(HexCoord hex)
    {
        IEnumerable<HexCoord> hexes = IsBridge(hex) ? hex.Neighbors() : [hex];
        return hexes
            .Where(_areaOf.ContainsKey)
            .Select(h => _areaOf[h]);
    }



    private void Fill(HexCoord start, int area)
    {
        var open = new Queue<HexCoord>([start]);
        _areaOf[start] = area;
        while (open.Count > 0)
        {
            foreach (var next in open.Dequeue().Neighbors().Where(hex => IsLand(hex) && !_areaOf.ContainsKey(hex)))
            {
                _areaOf[next] = area;
                open.Enqueue(next);
            }
        }
    }



    private bool IsBridge(HexCoord hex)
        => _map.Tiles.TryGetValue(hex, out var tile) && tile.Terrain == Terrain.Bridge;



    // Goes by terrain alone: a factory can't be entered, but it stands on land.
    private bool IsLand(HexCoord hex)
        => _map.Tiles.TryGetValue(hex, out var tile)
            && tile.Terrain != Terrain.Bridge
            && UnitStats.TerrainCost(MovementDomain.Tread, tile.Terrain, building: null) is not null;
}
