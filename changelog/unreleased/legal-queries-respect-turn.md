type: fix

`GetLegalMoves`, `GetLegalTargets`, `MovementRules.GetReachable` and `AttackRules.GetAttackableBuildings` return nothing when the game is over or it is not the unit's side's turn, so they no longer offer actions the engine rejects.
