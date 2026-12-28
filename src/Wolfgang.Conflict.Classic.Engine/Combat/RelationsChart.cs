using Wolfgang.Conflict.Classic.Engine.Units;
using static Wolfgang.Conflict.Classic.Engine.Units.MatchupTier;

namespace Wolfgang.Conflict.Classic.Engine.Combat;

/// <summary>
/// The manual's section-4 RELATIONS chart (pp. 32&#x2013;33), copied cell by
/// cell: one <see cref="RelationsRow"/> per Blue model, plus the commander's.
/// </summary>
internal static class RelationsChart
{
    /// <summary>The Blue infantry (F.S.).</summary>
    private static readonly RelationsRow Infantry = new
    (
        Infantry: Equal,
        Commando: AtDisadvantage,
        Brdm2: CompleteDefeat,
        T62: CompleteDefeat,
        T80: CompleteDefeat,
        Zsu23: CompleteDefeat,
        Sa8: AtDisadvantage,
        MiG23: AtDisadvantage,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: CompleteDefeat,
        Mi28: CompleteDefeat,
        Il76: Equal,
        SupplyTruck: Equal,
        Commander: CompleteDefeat,
        Factory: CompleteDefeat
    );



    /// <summary>The Blue commando (C.S.).</summary>
    private static readonly RelationsRow Commando = new
    (
        Infantry: AtAdvantage,
        Commando: Equal,
        Brdm2: AtDisadvantage,
        T62: CompleteDefeat,
        T80: CompleteDefeat,
        Zsu23: CompleteDefeat,
        Sa8: AtDisadvantage,
        MiG23: AtDisadvantage,
        MiG29: AtDisadvantage,
        Su27: AtDisadvantage,
        MiG33: CompleteDefeat,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: AtDisadvantage,
        Mi28: CompleteDefeat,
        Il76: Equal,
        SupplyTruck: AtAdvantage,
        Commander: CompleteDefeat,
        Factory: CompleteDefeat
    );



    /// <summary>The Blue M151.</summary>
    private static readonly RelationsRow M151 = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: Equal,
        T62: AtDisadvantage,
        T80: CompleteDefeat,
        Zsu23: Equal,
        Sa8: AtAdvantage,
        MiG23: AtDisadvantage,
        MiG29: AtDisadvantage,
        Su27: AtDisadvantage,
        MiG33: AtDisadvantage,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: CompleteDefeat,
        Mi28: CompleteDefeat,
        Il76: Equal,
        SupplyTruck: TotalVictory,
        Commander: CompleteDefeat,
        Factory: AtDisadvantage
    );



    /// <summary>The Blue M60A3.</summary>
    private static readonly RelationsRow M60A3 = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: AtAdvantage,
        T62: Equal,
        T80: AtDisadvantage,
        Zsu23: TotalVictory,
        Sa8: TotalVictory,
        MiG23: Equal,
        MiG29: Equal,
        Su27: Equal,
        MiG33: Equal,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: AtDisadvantage,
        Mi28: CompleteDefeat,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue M1A1.</summary>
    private static readonly RelationsRow M1A1 = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: AtAdvantage,
        T62: AtAdvantage,
        T80: Equal,
        Zsu23: TotalVictory,
        Sa8: TotalVictory,
        MiG23: Equal,
        MiG29: Equal,
        Su27: Equal,
        MiG33: Equal,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: Equal,
        Mi28: CompleteDefeat,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue M247.</summary>
    private static readonly RelationsRow M247 = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: Equal,
        T62: CompleteDefeat,
        T80: CompleteDefeat,
        Zsu23: Equal,
        Sa8: AtAdvantage,
        MiG23: TotalVictory,
        MiG29: AtAdvantage,
        Su27: AtAdvantage,
        MiG33: AtAdvantage,
        Su17: Equal,
        Su25: Equal,
        Yak38: Equal,
        Mi24: Equal,
        Mi28: Equal,
        Il76: TotalVictory,
        SupplyTruck: TotalVictory,
        Commander: CompleteDefeat,
        Factory: AtDisadvantage
    );



    /// <summary>The Blue M48.</summary>
    private static readonly RelationsRow M48 = new
    (
        Infantry: AtAdvantage,
        Commando: AtAdvantage,
        Brdm2: AtDisadvantage,
        T62: CompleteDefeat,
        T80: CompleteDefeat,
        Zsu23: AtDisadvantage,
        Sa8: Equal,
        MiG23: TotalVictory,
        MiG29: TotalVictory,
        Su27: TotalVictory,
        MiG33: TotalVictory,
        Su17: AtAdvantage,
        Su25: Equal,
        Yak38: Equal,
        Mi24: AtAdvantage,
        Mi28: Equal,
        Il76: TotalVictory,
        SupplyTruck: Equal,
        Commander: CompleteDefeat,
        Factory: CompleteDefeat
    );



    /// <summary>The Blue F-4E.</summary>
    private static readonly RelationsRow F4E = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: AtAdvantage,
        T62: Equal,
        T80: Equal,
        Zsu23: CompleteDefeat,
        Sa8: CompleteDefeat,
        MiG23: Equal,
        MiG29: AtDisadvantage,
        Su27: AtDisadvantage,
        MiG33: AtDisadvantage,
        Su17: TotalVictory,
        Su25: AtAdvantage,
        Yak38: AtAdvantage,
        Mi24: TotalVictory,
        Mi28: AtAdvantage,
        Il76: TotalVictory,
        SupplyTruck: Equal,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue F-16C.</summary>
    private static readonly RelationsRow F16C = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: AtAdvantage,
        T62: Equal,
        T80: Equal,
        Zsu23: AtDisadvantage,
        Sa8: CompleteDefeat,
        MiG23: AtAdvantage,
        MiG29: Equal,
        Su27: Equal,
        MiG33: AtDisadvantage,
        Su17: TotalVictory,
        Su25: TotalVictory,
        Yak38: TotalVictory,
        Mi24: TotalVictory,
        Mi28: TotalVictory,
        Il76: TotalVictory,
        SupplyTruck: AtAdvantage,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue F-15E.</summary>
    private static readonly RelationsRow F15E = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: AtAdvantage,
        T62: Equal,
        T80: Equal,
        Zsu23: AtDisadvantage,
        Sa8: CompleteDefeat,
        MiG23: AtAdvantage,
        MiG29: Equal,
        Su27: Equal,
        MiG33: AtDisadvantage,
        Su17: TotalVictory,
        Su25: TotalVictory,
        Yak38: TotalVictory,
        Mi24: TotalVictory,
        Mi28: TotalVictory,
        Il76: TotalVictory,
        SupplyTruck: AtAdvantage,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue F-23.</summary>
    private static readonly RelationsRow F23 = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: AtAdvantage,
        T62: Equal,
        T80: Equal,
        Zsu23: AtDisadvantage,
        Sa8: CompleteDefeat,
        MiG23: AtAdvantage,
        MiG29: AtAdvantage,
        Su27: AtAdvantage,
        MiG33: Equal,
        Su17: TotalVictory,
        Su25: TotalVictory,
        Yak38: TotalVictory,
        Mi24: TotalVictory,
        Mi28: TotalVictory,
        Il76: TotalVictory,
        SupplyTruck: AtAdvantage,
        Commander: AtDisadvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue A-7.</summary>
    private static readonly RelationsRow A7 = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: TotalVictory,
        T62: TotalVictory,
        T80: AtAdvantage,
        Zsu23: Equal,
        Sa8: AtDisadvantage,
        MiG23: CompleteDefeat,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: Equal,
        Su25: AtDisadvantage,
        Yak38: AtDisadvantage,
        Mi24: AtAdvantage,
        Mi28: Equal,
        Il76: Equal,
        SupplyTruck: TotalVictory,
        Commander: Equal,
        Factory: AtAdvantage
    );



    /// <summary>The Blue A-10.</summary>
    private static readonly RelationsRow A10 = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: TotalVictory,
        T62: TotalVictory,
        T80: TotalVictory,
        Zsu23: Equal,
        Sa8: Equal,
        MiG23: AtDisadvantage,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: AtAdvantage,
        Su25: Equal,
        Yak38: Equal,
        Mi24: AtAdvantage,
        Mi28: Equal,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: AtAdvantage,
        Factory: TotalVictory
    );



    /// <summary>The Blue AV-8B.</summary>
    private static readonly RelationsRow AV8B = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: TotalVictory,
        T62: TotalVictory,
        T80: TotalVictory,
        Zsu23: Equal,
        Sa8: Equal,
        MiG23: AtDisadvantage,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: AtAdvantage,
        Su25: Equal,
        Yak38: Equal,
        Mi24: AtAdvantage,
        Mi28: Equal,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: AtAdvantage,
        Factory: TotalVictory
    );



    /// <summary>The Blue AH-1S.</summary>
    private static readonly RelationsRow AH1S = new
    (
        Infantry: TotalVictory,
        Commando: AtAdvantage,
        Brdm2: TotalVictory,
        T62: AtAdvantage,
        T80: Equal,
        Zsu23: Equal,
        Sa8: AtDisadvantage,
        MiG23: CompleteDefeat,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: AtDisadvantage,
        Su25: AtDisadvantage,
        Yak38: AtDisadvantage,
        Mi24: Equal,
        Mi28: AtDisadvantage,
        Il76: Equal,
        SupplyTruck: TotalVictory,
        Commander: AtAdvantage,
        Factory: AtAdvantage
    );



    /// <summary>The Blue AH-64.</summary>
    private static readonly RelationsRow AH64 = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: TotalVictory,
        T62: TotalVictory,
        T80: AtAdvantage,
        Zsu23: Equal,
        Sa8: Equal,
        MiG23: AtDisadvantage,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: Equal,
        Su25: Equal,
        Yak38: Equal,
        Mi24: AtAdvantage,
        Mi28: Equal,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: Equal,
        Factory: TotalVictory
    );



    /// <summary>The Blue KC-135.</summary>
    private static readonly RelationsRow KC135 = new
    (
        Infantry: Equal,
        Commando: Equal,
        Brdm2: Equal,
        T62: AtDisadvantage,
        T80: AtDisadvantage,
        Zsu23: CompleteDefeat,
        Sa8: CompleteDefeat,
        MiG23: CompleteDefeat,
        MiG29: CompleteDefeat,
        Su27: CompleteDefeat,
        MiG33: CompleteDefeat,
        Su17: Equal,
        Su25: AtDisadvantage,
        Yak38: AtDisadvantage,
        Mi24: Equal,
        Mi28: AtDisadvantage,
        Il76: Equal,
        SupplyTruck: Equal,
        Commander: AtDisadvantage,
        Factory: CompleteDefeat
    );



    /// <summary>The Blue supply truck.</summary>
    private static readonly RelationsRow SupplyTruck = new
    (
        Infantry: Equal,
        Commando: AtDisadvantage,
        Brdm2: CompleteDefeat,
        T62: CompleteDefeat,
        T80: CompleteDefeat,
        Zsu23: CompleteDefeat,
        Sa8: Equal,
        MiG23: Equal,
        MiG29: AtDisadvantage,
        Su27: AtDisadvantage,
        MiG33: AtDisadvantage,
        Su17: CompleteDefeat,
        Su25: CompleteDefeat,
        Yak38: CompleteDefeat,
        Mi24: CompleteDefeat,
        Mi28: CompleteDefeat,
        Il76: Equal,
        SupplyTruck: Equal,
        Commander: CompleteDefeat,
        Factory: CompleteDefeat
    );



    /// <summary>The Blue commander, the [H] row.</summary>
    private static readonly RelationsRow Commander = new
    (
        Infantry: TotalVictory,
        Commando: TotalVictory,
        Brdm2: TotalVictory,
        T62: AtAdvantage,
        T80: AtAdvantage,
        Zsu23: TotalVictory,
        Sa8: TotalVictory,
        MiG23: AtAdvantage,
        MiG29: AtAdvantage,
        Su27: AtAdvantage,
        MiG33: AtAdvantage,
        Su17: Equal,
        Su25: AtDisadvantage,
        Yak38: AtDisadvantage,
        Mi24: AtAdvantage,
        Mi28: AtDisadvantage,
        Il76: AtAdvantage,
        SupplyTruck: TotalVictory,
        Commander: Equal,
        Factory: TotalVictory
    );



    /// <summary>
    /// The row of <paramref name="blue"/>, or <see langword="null"/> if its
    /// model is not on the chart. A Red model is read as its counterpart.
    /// </summary>
    public static RelationsRow? RowOf(Unit blue) => blue.IsCommander ? Commander : blue.Type.Id switch
    {
        "us-infantry" or "red-infantry" => Infantry,
        "us-commando" or "red-commando" => Commando,
        "m151" or "brdm2" => M151,
        "m60a3" or "t62" => M60A3,
        "m1a1" or "t80" => M1A1,
        "m247" or "zsu23" => M247,
        "m48" or "sa8" => M48,
        "f4e" or "mig23" => F4E,
        "f16c" or "mig29" => F16C,
        "f15e" or "su27" => F15E,
        "f23" or "mig33" => F23,
        "a7" or "su17" => A7,
        "a10" or "su25" => A10,
        "av8b" or "yak38" => AV8B,
        "ah1s" or "mi24" => AH1S,
        "ah64" or "mi28" => AH64,
        "kc135" or "il76" => KC135,
        "us-supply-truck" or "red-supply-truck" => SupplyTruck,
        _ => null,
    };
}
