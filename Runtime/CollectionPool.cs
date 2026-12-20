using System;
using System.Collections.Generic;

namespace Uniject
{
    public sealed class CollectionPool : IDisposable
    {
        private readonly struct BucketKey : IEquatable<BucketKey>
        {
            private readonly Type _type;
            private readonly int _capacity;

            public BucketKey(Type type, int capacity)
            {
                _type = type;
                _capacity = capacity;
            }

            public bool Equals(BucketKey other) => _type == other._type && _capacity == other._capacity;

            public override bool Equals(object obj) => obj is BucketKey other && Equals(other);

            public override int GetHashCode() => unchecked(_type.GetHashCode() * 397 ^ _capacity);
        }

        // Для одной взятой и одной возвращённой коллекции словари не нужны.
        private object _borrowed;
        private BucketKey _borrowedKey;
        private object _available;
        private BucketKey _availableKey;
        private Dictionary<object, BucketKey> _otherBorrowed;
        private Dictionary<BucketKey, Stack<object>> _otherAvailable;
        private bool _isDisposed;

        public List<T> SpawnList<T>(int capacity = 0)
        {
            ThrowIfDisposed();
            ValidateCapacity(capacity, nameof(capacity));

            var key = new BucketKey(typeof(List<T>), capacity);
            var cached = TakeDespawned(key);
            var collection = cached == null ? new List<T>(capacity) : (List<T>)cached;
            TrackSpawned(collection, key);
            return collection;
        }

        public void DespawnList<T>(List<T> collection)
        {
            var key = ValidateAndUntrackDespawn(collection, nameof(collection));
            collection.Clear();
            TrackDespawned(collection, key);
        }

        public T[] SpawnArray<T>(int length)
        {
            ThrowIfDisposed();
            ValidateCapacity(length, nameof(length));

            var key = new BucketKey(typeof(T[]), length);
            var cached = TakeDespawned(key);
            var array = cached == null ? new T[length] : (T[])cached;
            TrackSpawned(array, key);
            return array;
        }

        public void DespawnArray<T>(T[] array)
        {
            var key = ValidateAndUntrackDespawn(array, nameof(array));
            Array.Clear(array, 0, array.Length);
            TrackDespawned(array, key);
        }

        public HashSet<T> SpawnHashSet<T>(int capacity = 0)
        {
            ThrowIfDisposed();
            ValidateCapacity(capacity, nameof(capacity));

            var key = new BucketKey(typeof(HashSet<T>), capacity);
            var cached = TakeDespawned(key);
            var collection = cached == null ? new HashSet<T>(capacity) : (HashSet<T>)cached;
            TrackSpawned(collection, key);
            return collection;
        }

        public void DespawnHashSet<T>(HashSet<T> collection)
        {
            var key = ValidateAndUntrackDespawn(collection, nameof(collection));
            collection.Clear();
            TrackDespawned(collection, key);
        }

        public Dictionary<TKey, TValue> SpawnDictionary<TKey, TValue>(int capacity = 0)
        {
            ThrowIfDisposed();
            ValidateCapacity(capacity, nameof(capacity));

            var key = new BucketKey(typeof(Dictionary<TKey, TValue>), capacity);
            var cached = TakeDespawned(key);
            var collection = cached == null
                ? new Dictionary<TKey, TValue>(capacity)
                : (Dictionary<TKey, TValue>)cached;
            TrackSpawned(collection, key);
            return collection;
        }

        public void DespawnDictionary<TKey, TValue>(Dictionary<TKey, TValue> collection)
        {
            var key = ValidateAndUntrackDespawn(collection, nameof(collection));
            collection.Clear();
            TrackDespawned(collection, key);
        }

        public Queue<T> SpawnQueue<T>(int capacity = 0)
        {
            ThrowIfDisposed();
            ValidateCapacity(capacity, nameof(capacity));

            var key = new BucketKey(typeof(Queue<T>), capacity);
            var cached = TakeDespawned(key);
            var collection = cached == null ? new Queue<T>(capacity) : (Queue<T>)cached;
            TrackSpawned(collection, key);
            return collection;
        }

        public void DespawnQueue<T>(Queue<T> collection)
        {
            var key = ValidateAndUntrackDespawn(collection, nameof(collection));
            collection.Clear();
            TrackDespawned(collection, key);
        }

        public Stack<T> SpawnStack<T>(int capacity = 0)
        {
            ThrowIfDisposed();
            ValidateCapacity(capacity, nameof(capacity));

            var key = new BucketKey(typeof(Stack<T>), capacity);
            var cached = TakeDespawned(key);
            var collection = cached == null ? new Stack<T>(capacity) : (Stack<T>)cached;
            TrackSpawned(collection, key);
            return collection;
        }

        public void DespawnStack<T>(Stack<T> collection)
        {
            var key = ValidateAndUntrackDespawn(collection, nameof(collection));
            collection.Clear();
            TrackDespawned(collection, key);
        }

        public void Clear()
        {
            ThrowIfDisposed();

            _otherAvailable?.Clear();
            _available = null;
            _availableKey = default;
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _borrowed = null;
            _available = null;
            _borrowedKey = _availableKey = default;
            _otherBorrowed = null;
            _otherAvailable = null;
            _isDisposed = true;
        }

        private object TakeDespawned(BucketKey key)
        {
            if (_available != null && _availableKey.Equals(key))
            {
                var result = _available;
                _available = null;
                return result;
            }

            if (_otherAvailable != null && _otherAvailable.TryGetValue(key, out var collections) &&
                collections.TryPop(out var collection))
                return collection;

            return null;
        }

        private void TrackSpawned(object collection, BucketKey key)
        {
            if (_borrowed == null)
            {
                _borrowed = collection;
                _borrowedKey = key;
                return;
            }

            // Для нескольких одновременных выдач резервируем небольшой блок,
            // чтобы первый пик не требовал серии расширений обоих массивов словаря.
            _otherBorrowed ??= new Dictionary<object, BucketKey>(16, Pool.ReferenceEqualityComparer<object>.Instance);
            _otherBorrowed.Add(collection, key);
        }

        private BucketKey ValidateAndUntrackDespawn<TCollection>(TCollection collection, string parameterName)
            where TCollection : class
        {
            ThrowIfDisposed();
            if (collection == null)
                throw new ArgumentNullException(parameterName);

            // Проверяем точный тип до снятия с учёта, включая ковариантные массивы.
            if (collection.GetType() == typeof(TCollection))
            {
                if (ReferenceEquals(collection, _borrowed))
                {
                    _borrowed = null;
                    return _borrowedKey;
                }

                if (_otherBorrowed != null && _otherBorrowed.Remove(collection, out var key))
                    return key;
            }

            throw new InvalidOperationException("Collection is not spawned by this pool or has an incompatible type.");
        }

        private void TrackDespawned(object collection, BucketKey key)
        {
            // Последняя возвращённая коллекция лежит над стеком своего типа и размера.
            if (_available != null)
            {
                _otherAvailable ??= new Dictionary<BucketKey, Stack<object>>();
                if (!_otherAvailable.TryGetValue(_availableKey, out var stack))
                {
                    stack = new Stack<object>();
                    _otherAvailable.Add(_availableKey, stack);
                }

                stack.Push(_available);
            }

            _availableKey = key;
            _available = collection;
        }

        private static void ValidateCapacity(int capacity, string parameterName)
        {
            if (capacity < 0)
                throw new ArgumentOutOfRangeException(parameterName, "Capacity can not be less than zero.");
        }

        private void ThrowIfDisposed()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(CollectionPool));
        }
    }
}
