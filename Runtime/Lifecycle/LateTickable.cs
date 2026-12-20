namespace Uniject.Lifecycle
{
    internal sealed class LateTickable : TickableBase<ILateTickable>
    {
        public override void Tick()
        {
            if (_tickables.Count == 0)
                return;

            _isTicking = true;

            try
            {
                foreach (var tickable in _tickables)
                {
                    if (_tickablesPendingRemove.Count == 0 || !_tickablesPendingRemove.Contains(tickable))
                        tickable.LateTick();
                }
            }
            finally
            {
                _isTicking = false;

                RemoveQueuedTickables();
                AddQueuedTickables();
            }
        }
    }
}
