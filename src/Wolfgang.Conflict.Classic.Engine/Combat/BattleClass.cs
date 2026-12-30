namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>The seven kinds of combatant the original game's battle rules tell apart.</summary>
internal enum BattleClass
{
    /// <summary>Fighter aircraft.</summary>
    Fighter,

    /// <summary>Ground-attack aircraft and helicopters.</summary>
    Attacker,

    /// <summary>Supply aircraft.</summary>
    SupplyPlane,

    /// <summary>Battle tanks and missile launchers.</summary>
    Armor,

    /// <summary>Flak panzers.</summary>
    Flak,

    /// <summary>Infantry, commandos and the team that defends a factory.</summary>
    Soldiers,

    /// <summary>Supply trucks.</summary>
    SupplyTruck,
}
