using System;
using System.Collections.Generic;

namespace Uniject.Collections
{
    // Удаление слушателя не сдвигает остальных. Свободные ячейки возвращаются
    // в конец порядка регистрации независимо от их физического индекса.
    internal sealed class OrderedSet<T>
    {
        private struct Node
        {
            public T item;
            public int previous;
            public int next;
        }

        public struct Enumerator
        {
            private readonly OrderedSet<T> _set;
            private int _next;

            public T Current { get; private set; }

            internal Enumerator(OrderedSet<T> set)
            {
                _set = set;
                _next = set._first;
                Current = default;
            }

            public bool MoveNext()
            {
                if (_next < 0)
                    return false;

                ref var node = ref _set._nodes[_next];
                Current = node.item;
                _next = node.next;
                return true;
            }
        }

        private Dictionary<T, int> _indices;
        private Node[] _nodes;
        private int _first = -1;
        private int _last = -1;
        private int _free = -1;
        private int _used;

        public int Count { get; private set; }

        public bool Add(T item)
        {
            // В очередях отложенных изменений часто всего один слушатель.
            if (_indices == null && _first >= 0)
            {
                if (Contains(item))
                    return false;

                _indices = new Dictionary<T, int>(_nodes.Length) { { _nodes[_first].item, _first } };
            }

            var index = _free >= 0 ? _free : _used;
            if (_indices != null && !_indices.TryAdd(item, index))
                return false;

            if (_free >= 0)
                _free = _nodes[index].next;
            else
            {
                _nodes ??= new Node[4];
                if (_used == _nodes.Length)
                    Array.Resize(ref _nodes, _used * 2);
                _used++;
            }

            _nodes[index] = new Node { item = item, previous = _last, next = -1 };
            if (_last >= 0)
                _nodes[_last].next = index;
            else
                _first = index;
            _last = index;
            Count++;
            return true;
        }

        public bool Contains(T item) => _indices != null
            ? _indices.ContainsKey(item)
            : _first >= 0 && EqualityComparer<T>.Default.Equals(_nodes[_first].item, item);

        public bool Remove(T item)
        {
            var index = _first;
            if (_indices == null ? !Contains(item) : !_indices.Remove(item, out index))
                return false;

            ref var node = ref _nodes[index];
            if (node.previous >= 0)
                _nodes[node.previous].next = node.next;
            else
                _first = node.next;

            if (node.next >= 0)
                _nodes[node.next].previous = node.previous;
            else
                _last = node.previous;

            node.item = default;
            node.next = _free;
            _free = index;
            Count--;
            return true;
        }

        public void Clear()
        {
            if (_used == 0)
                return;

            Count = 0;
            _indices?.Clear();
            Array.Clear(_nodes, 0, _used);
            _first = _last = _free = -1;
            _used = 0;
        }

        public Enumerator GetEnumerator() => new(this);
    }
}
