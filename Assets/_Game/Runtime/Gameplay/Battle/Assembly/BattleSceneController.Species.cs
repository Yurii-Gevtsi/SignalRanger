namespace Game.Gameplay.Battle.Assembly
{
    public sealed partial class BattleSceneController
    {
        private void UpdateSpeciesVisuals()
        {
            if (_simulation.Embers.Count > 0 && !_surfaceFireVisual) EnsureSurfaceFireVisual();
            foreach (var presenter in _unitPresenters)
                presenter.View.SetSpeciesGlow(presenter.State.Species, presenter.State.SpeciesFlash);
        }
    }
}
