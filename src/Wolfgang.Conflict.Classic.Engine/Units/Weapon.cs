namespace Wolfgang.Conflict.Classic.Engine.Units;

/// <summary>The two weapons of a unit. A side picks one for each attack.</summary>
public enum Weapon
{
    /// <summary>The standard weapon, <see cref="UnitTypeDefinition.StandardWeapon"/>. It never runs out.</summary>
    Gun = 0,

    /// <summary>The special weapon, <see cref="UnitTypeDefinition.SpecialWeapon"/>. Each use costs one SHELL.</summary>
    Special = 1,
}
