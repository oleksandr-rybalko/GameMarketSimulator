using System;
using GameMarketSim.Core;

namespace GameMarketSim.Simulation
{
    /// <summary>
    /// Manages high-level <see cref="GamePhase"/> transitions and broadcasts <see cref="PhaseChangedEvent"/>.
    /// Pure C# class (no UnityEngine namespace dependency).
    /// </summary>
    public sealed class GameStateMachine
    {
        private readonly EventBus _eventBus;

        public GamePhase CurrentPhase { get; private set; }

        public GameStateMachine(EventBus eventBus, GamePhase initialPhase = GamePhase.Office)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            CurrentPhase = initialPhase;
        }

        /// <summary>
        /// Transitions to <paramref name="nextPhase"/> if different from <see cref="CurrentPhase"/>
        /// and publishes <see cref="PhaseChangedEvent"/>.
        /// </summary>
        public bool TransitionTo(GamePhase nextPhase)
        {
            if (nextPhase == CurrentPhase)
            {
                return false;
            }

            GamePhase previous = CurrentPhase;
            CurrentPhase = nextPhase;
            _eventBus.Publish(new PhaseChangedEvent(previous, nextPhase));
            return true;
        }

        /// <summary>
        /// Unconditionally sets <see cref="CurrentPhase"/> and publishes <see cref="PhaseChangedEvent"/>.
        /// Used during initial scene startup and full session restarts.
        /// </summary>
        public void ForcePhase(GamePhase phase)
        {
            GamePhase previous = CurrentPhase;
            CurrentPhase = phase;
            _eventBus.Publish(new PhaseChangedEvent(previous, phase));
        }
    }
}
