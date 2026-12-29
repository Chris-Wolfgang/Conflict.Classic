namespace Wolfgang.Conflict.Classic.UI.Blazor.Rendering;

/// <summary>What a shot looks like on the battle screen.</summary>
public enum ShotKind
{
    /// <summary>A burst from a gun.</summary>
    Tracer,

    /// <summary>A shell from a tank gun.</summary>
    Shell,

    /// <summary>A missile with a trail of smoke.</summary>
    Missile,

    /// <summary>A bomb that drops.</summary>
    Bomb,
}
