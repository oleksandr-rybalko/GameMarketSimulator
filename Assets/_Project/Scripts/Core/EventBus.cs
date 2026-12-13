using System;
using System.Collections.Generic;

namespace GameMarketSim.Core
{
    /// <summary>
    /// Marker interface for all events published through the <see cref="EventBus"/>.
    /// Implement it on small readonly structs.
    /// </summary>
    public interface IGameEvent
    {
    }

    /// <summary>
    /// Typed publish/subscribe event bus. Pure C# (no UnityEngine dependency) so it can be
    /// used from the Simulation layer as well as from views and presenters.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();

        /// <summary>
        /// Optional sink for exceptions thrown by handlers. When set, a failing handler does not
        /// prevent the remaining handlers from receiving the event. Assigned by the composition root.
        /// </summary>
        public Action<Exception> HandlerExceptionSink { get; set; }

        public void Subscribe<T>(Action<T> handler) where T : struct, IGameEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            Type key = typeof(T);
            _handlers.TryGetValue(key, out Delegate existing);
            _handlers[key] = Delegate.Combine(existing, handler);
        }

        public void Unsubscribe<T>(Action<T> handler) where T : struct, IGameEvent
        {
            if (handler == null)
            {
                return;
            }

            Type key = typeof(T);
            if (!_handlers.TryGetValue(key, out Delegate existing))
            {
                return;
            }

            Delegate remaining = Delegate.Remove(existing, handler);
            if (remaining == null)
            {
                _handlers.Remove(key);
            }
            else
            {
                _handlers[key] = remaining;
            }
        }

        public void Publish<T>(T gameEvent) where T : struct, IGameEvent
        {
            if (!_handlers.TryGetValue(typeof(T), out Delegate existing) || existing == null)
            {
                return;
            }

            // Delegates are immutable, so subscribing/unsubscribing inside a handler is safe.
            var typedHandlers = (Action<T>)existing;
            if (HandlerExceptionSink == null)
            {
                typedHandlers.Invoke(gameEvent);
                return;
            }

            foreach (Delegate single in typedHandlers.GetInvocationList())
            {
                try
                {
                    ((Action<T>)single).Invoke(gameEvent);
                }
                catch (Exception exception)
                {
                    HandlerExceptionSink.Invoke(exception);
                }
            }
        }

        public void Clear()
        {
            _handlers.Clear();
        }
    }
}
