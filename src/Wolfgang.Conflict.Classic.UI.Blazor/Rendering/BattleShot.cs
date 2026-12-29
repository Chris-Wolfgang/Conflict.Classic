namespace Wolfgang.Conflict.Classic.UI.Blazor.Rendering;

/// <summary>A shot on the battle screen, in the units of its drawing.</summary>
/// <param name="Kind">What it looks like.</param>
/// <param name="X">Where it starts.</param>
/// <param name="Y">Where it starts, downward.</param>
/// <param name="Dx">How far it flies to the right.</param>
/// <param name="Dy">How far it flies down.</param>
public sealed record BattleShot(ShotKind Kind, int X, int Y, int Dx, int Dy)
{
    /// <summary>The direction it points in, in degrees clockwise from the right.</summary>
    public int Angle => (int)Math.Round(Math.Atan2(Dy, Dx) * 180 / Math.PI);

    /// <summary>Where it ends.</summary>
    public int EndX => X + Dx;

    /// <summary>Where it ends, downward.</summary>
    public int EndY => Y + Dy;
}
