type: fix

`GameEngine.BuildUnit` and `ProductionRules.ValidateBuild` reject a unit type whose F.P. value is above the side's current F.P., so they accept only what `ProductionRules.AffordableAt` offers. Building is still free.
