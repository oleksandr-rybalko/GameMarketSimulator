namespace GameMarketSim.Core
{
    /// <summary>
    /// Published whenever the active <see cref="GamePhase"/> changes.
    /// </summary>
    public readonly struct PhaseChangedEvent : IGameEvent
    {
        public readonly GamePhase Previous;
        public readonly GamePhase Current;

        public PhaseChangedEvent(GamePhase previous, GamePhase current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
