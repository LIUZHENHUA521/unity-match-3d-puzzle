# Pot combo praise validation

Copy `PotComboPraiseValidation.cs` into an isolated project's `Assets/Match3D/Editor/`, then run Unity with `-batchmode -executeMethod PotComboPraiseValidation.Run`. Do not add the harness to the production Assets tree. The harness invokes the existing real-board fixture in ComboProbeValidation and checks that live combos and legacy replay snapshots do not show the text. Results: `work/pot-praise-results/`, completion marker `COMPLETE`.
