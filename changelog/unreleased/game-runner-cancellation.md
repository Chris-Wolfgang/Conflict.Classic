type: fix

`GameRunner.RunAsync` and `GreedyAiStrategy.ChooseNextActionAsync` throw `OperationCanceledException` when their token is cancelled instead of ignoring it.
