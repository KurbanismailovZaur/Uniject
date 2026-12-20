using System;
using System.Collections.Generic;
using Uniject.Attributes;

namespace Uniject
{
    /// <summary>
    /// Dispatches signals synchronously by their exact generic type. Not thread-safe.
    /// </summary>
    public sealed class SignalBus : IDisposable
    {
        private sealed class Handlers<T>
        {
            // Отдельно держим последнюю подписку. При отключении и повторном
            // включении слушателя не нужно пересобирать весь multicast-делегат.
            private Action<T> _previous;
            private Action<T> _last;

            public void Add(Action<T> handler)
            {
                var previous = _last == null ? _previous : _previous + _last;
                if (previous != null && previous.GetType() != handler.GetType())
                    throw new ArgumentException("Delegates must be of the same type.", nameof(handler));

                _previous = previous;
                _last = handler;
            }

            public void Remove(Action<T> handler)
            {
                if (_last == handler)
                {
                    _last = null;
                    return;
                }

                // Составной делегат может захватить конец первой цепочки и начало второй.
                var all = _last == null ? _previous : _previous + _last;
                if (all == null)
                    return;

                // На Mono вычитание двух равных цепочек может оставить пустой делегат.
                var remaining = all == handler ? null : all - handler;
                if (!ReferenceEquals(all, remaining))
                {
                    _previous = remaining;
                    _last = null;
                }
            }

            public void Invoke(T signal)
            {
                // Обработчик может изменить подписки и вызвать вложенный Fire.
                var last = _last;
                _previous?.Invoke(signal);
                last?.Invoke(signal);
            }
        }

        private Dictionary<Type, object> _handlers;
        private Type _lastType;
        private object _lastHandlers;
        private bool _isDisposed;

        [Inject]
        public SignalBus() { }

        public void Subscribe<T>(Action<T> handler)
        {
            ThrowIfDisposed();
            if (handler == null)
                return;

            var handlers = GetHandlers<T>();
            if (handlers == null)
            {
                handlers = new Handlers<T>();
                _lastType = typeof(T);
                _lastHandlers = handlers;
                (_handlers ??= new Dictionary<Type, object>()).Add(_lastType, handlers);
            }

            handlers.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler != null)
                GetHandlers<T>()?.Remove(handler);
        }

        public void Fire<T>(T signal)
        {
            ThrowIfDisposed();
            GetHandlers<T>()?.Invoke(signal);
        }

        public void Fire<T>() where T : new()
        {
            ThrowIfDisposed();
            var signal = new T();
            GetHandlers<T>()?.Invoke(signal);
        }

        public void Dispose()
        {
            _isDisposed = true;
            _lastType = null;
            _lastHandlers = null;
            _handlers = null;
        }

        private Handlers<T> GetHandlers<T>()
        {
            if (_handlers == null)
                return null;

            if (_lastType != typeof(T))
            {
                _lastType = typeof(T);
                _handlers.TryGetValue(_lastType, out _lastHandlers);
            }

            return (Handlers<T>)_lastHandlers;
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(SignalBus));
        }
    }
}
