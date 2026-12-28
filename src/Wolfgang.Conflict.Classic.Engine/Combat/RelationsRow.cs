using Wolfgang.Conflict.Classic.Engine.Units;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// One row of the manual's RELATIONS chart: how a Blue unit fares against each
/// Red model.
/// </summary>
/// <param name="Infantry">Outlook against the infantry (F.S.).</param>
/// <param name="Commando">Outlook against the commando (C.S.).</param>
/// <param name="Brdm2">Outlook against the BRDM-2.</param>
/// <param name="T62">Outlook against the T-62.</param>
/// <param name="T80">Outlook against the T-80.</param>
/// <param name="Zsu23">Outlook against the ZSU-23.</param>
/// <param name="Sa8">Outlook against the SA-8.</param>
/// <param name="MiG23">Outlook against the MiG-23.</param>
/// <param name="MiG29">Outlook against the MiG-29.</param>
/// <param name="Su27">Outlook against the Su-27.</param>
/// <param name="MiG33">Outlook against the MiG-33.</param>
/// <param name="Su17">Outlook against the Su-17.</param>
/// <param name="Su25">Outlook against the Su-25.</param>
/// <param name="Yak38">Outlook against the Yak-38.</param>
/// <param name="Mi24">Outlook against the Mi-24.</param>
/// <param name="Mi28">Outlook against the Mi-28.</param>
/// <param name="Il76">Outlook against the IL-76.</param>
/// <param name="SupplyTruck">Outlook against the supply truck.</param>
/// <param name="Commander">Outlook against the commander, the [H] column.</param>
/// <param name="Factory">Outlook against a factory.</param>
internal sealed record RelationsRow
(
    MatchupTier Infantry,
    MatchupTier Commando,
    MatchupTier Brdm2,
    MatchupTier T62,
    MatchupTier T80,
    MatchupTier Zsu23,
    MatchupTier Sa8,
    MatchupTier MiG23,
    MatchupTier MiG29,
    MatchupTier Su27,
    MatchupTier MiG33,
    MatchupTier Su17,
    MatchupTier Su25,
    MatchupTier Yak38,
    MatchupTier Mi24,
    MatchupTier Mi28,
    MatchupTier Il76,
    MatchupTier SupplyTruck,
    MatchupTier Commander,
    MatchupTier Factory
)
{
    /// <summary>
    /// The outlook against <paramref name="red"/>, or <see langword="null"/> if
    /// its model is not on the chart. A Blue model is read as its counterpart.
    /// </summary>
    public MatchupTier? Against(Unit red) => red.IsCommander ? Commander : red.Type.Id switch
    {
        "red-infantry" or "us-infantry" => Infantry,
        "red-commando" or "us-commando" => Commando,
        "brdm2" or "m151" => Brdm2,
        "t62" or "m60a3" => T62,
        "t80" or "m1a1" => T80,
        "zsu23" or "m247" => Zsu23,
        "sa8" or "m48" => Sa8,
        "mig23" or "f4e" => MiG23,
        "mig29" or "f16c" => MiG29,
        "su27" or "f15e" => Su27,
        "mig33" or "f23" => MiG33,
        "su17" or "a7" => Su17,
        "su25" or "a10" => Su25,
        "yak38" or "av8b" => Yak38,
        "mi24" or "ah1s" => Mi24,
        "mi28" or "ah64" => Mi28,
        "il76" or "kc135" => Il76,
        "red-supply-truck" or "us-supply-truck" => SupplyTruck,
        _ => null,
    };
}
