using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace Aurora.Collections
{
    /// <summary>
    /// A deque.
    /// </summary>
    /// <typeparam name="T">The type of the elements in the deque.</typeparam>
    [DebuggerTypeProxy(typeof(DequeDebugView<>))]
    [DebuggerDisplay(nameof(Count) + " = {" + nameof(Count) + "}")]
    public class Deque<T> : IList<T>, IReadOnlyList<T>
    {
        /// <summary>
        /// The array that stores the elements.
        /// </summary>
        /// <remarks>It is treated as circular (the element before the first is the last, and the element after the last is the first).</remarks>
        private T[] _array;

        /// <summary>
        /// The index of the element at the head.
        /// </summary>
        private int _head;

        /// <summary>
        /// The index of the element after the tail (if it is the last, it wraps to the head).
        /// </summary>
        private int _tail;

        /// <summary>
        /// The number of elements.
        /// </summary>
        private int _size;

        /// <summary>
        /// A version number used to ensure the <see cref="Deque{T}"/> is not modified during enumeration.
        /// </summary>
        private int _version;

        /// <summary>
        /// Initializes a new instance of the <see cref="Deque{T}"/> class with capacity 0.
        /// </summary>
        public Deque()
        {
            _array = Array.Empty<T>();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Deque{T}"/> class with the specified capacity.
        /// </summary>
        /// <param name="capacity">The capacity.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 0.</exception>
        public Deque(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, null);
            }
            _array = capacity == 0 ? Array.Empty<T>() : new T[capacity];
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Deque{T}"/> class that contains all elements of the specified collection.
        /// </summary>
        /// <param name="collection">The collection whose elements fill the initial elements of the deque.</param>
        /// <exception cref="ArgumentNullException"><paramref name="collection"/> is <see langword="null"/>.</exception>
        public Deque(IEnumerable<T> collection)
        {
            if (collection == null)
            {
                throw new ArgumentNullException(nameof(collection));
            }
            _array = EnumerableHelpers.ToArray(collection, out _size);
            // ToArray may return a buffer longer than the collection, and the elements then fill [0, size). When it is exactly as long as the collection, the deque is full, and a tail equal to the capacity would be indistinguishable from a wrapped tail, so it has to stay 0 (the element after the last one is slot 0).
            if (_size != _array.Length)
            {
                _tail = _size;
            }
        }

        /// <summary>
        /// Gets the total number of elements the <see cref="Deque{T}"/> internal data structure can hold without resizing.
        /// </summary>
        public int Capacity => _array.Length;

        /// <summary>
        /// Gets the number of elements in the <see cref="Deque{T}"/>.
        /// </summary>
        public int Count => _size;

        bool ICollection<T>.IsReadOnly => false;

        /// <summary>
        /// Gets or sets the element at the specified index in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="index">The zero-based index of the element to get or set.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is less than 0, or is greater than or equal to the number of elements in the <see cref="Deque{T}"/>.</exception>
        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= _size)
                {
                    throw new ArgumentOutOfRangeException();
                }
                return _array[ToIndex(index)];
            }
            set
            {
                if (index < 0 || index >= _size)
                {
                    throw new ArgumentOutOfRangeException();
                }
                _array[ToIndex(index)] = value;
                _version++;
            }
        }

        /// <summary>
        /// Returns the object at the head of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <returns>The object at the head of the <see cref="Deque{T}"/>.</returns>
        public T PeekFirst()
        {
            if (_size == 0)
            {
                ThrowForEmptyDeque();
            }
            return _array[_head];
        }

        /// <summary>
        /// Assigns the object at the head of the <see cref="Deque{T}"/> to the <paramref name="result"/> parameter.
        /// </summary>
        /// <param name="result">The object at the head of the <see cref="Deque{T}"/>.</param>
        /// <returns><see langword="true"/> if the <see cref="Deque{T}"/> is not empty; otherwise, <see langword="false"/>.</returns>
        public bool TryPeekFirst(out T result)
        {
            if (_size == 0)
            {
                result = default;
                return false;
            }
            result = _array[_head];
            return true;
        }

        /// <summary>
        /// Returns the object at the tail of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <returns>The object at the tail of the <see cref="Deque{T}"/>.</returns>
        public T PeekLast()
        {
            if (_size == 0)
            {
                ThrowForEmptyDeque();
            }
            // The tail points to the slot after the last element, so the last element is the one right before it.
            var tail = _tail;
            MovePrevious(ref tail);
            return _array[tail];
        }

        /// <summary>
        /// Assigns the object at the tail of the <see cref="Deque{T}"/> to the <paramref name="result"/> parameter.
        /// </summary>
        /// <param name="result">The object at the tail of the <see cref="Deque{T}"/>.</param>
        /// <returns><see langword="true"/> if the <see cref="Deque{T}"/> is not empty; otherwise, <see langword="false"/>.</returns>
        public bool TryPeekLast(out T result)
        {
            if (_size == 0)
            {
                result = default;
                return false;
            }
            var tail = _tail;
            MovePrevious(ref tail);
            result = _array[tail];
            return true;
        }

        /// <summary>
        /// Adds an object to the head of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to add to the head of the <see cref="Deque{T}"/>.</param>
        public void EnqueueFirst(T item)
        {
            if (_size == _array.Length)
            {
                Grow(_size + 1);
            }
            // The head is moved before the write, so the new element takes the slot in front of the current head.
            MovePrevious(ref _head);
            _array[_head] = item;
            _size++;
            _version++;
        }

        /// <summary>
        /// Adds an object to the tail of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to add to the tail of the <see cref="Deque{T}"/>.</param>
        public void EnqueueLast(T item)
        {
            if (_size == _array.Length)
            {
                Grow(_size + 1);
            }
            // The new element takes the slot the tail points at, and only then does the tail move past it.
            _array[_tail] = item;
            MoveNext(ref _tail);
            _size++;
            _version++;
        }

        void ICollection<T>.Add(T item)
        {
            EnqueueLast(item);
        }

        /// <summary>
        /// Inserts an object at the specified index in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="index">The zero-based index at which to insert <paramref name="item"/>.</param>
        /// <param name="item">The object to insert.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is less than 0, or is greater than the number of elements in the <see cref="Deque{T}"/>.</exception>
        public void Insert(int index, T item)
        {
            if (index < 0 || index > _size)
            {
                throw new ArgumentOutOfRangeException();
            }
            if (_size == _array.Length)
            {
                Grow(_size + 1);
            }
            // An index equal to the size means "right after the last element", which is a valid slot but not a valid element index, so the conversion has to allow the capacity as a result.
            InternalInsert(ToIndexCapacityIsValid(index), item);
        }

        /// <summary>
        /// Inserts an element at the specified physical slot, which may be the capacity (the slot right after the last element).
        /// </summary>
        /// <param name="index">The physical slot index, which may be equal to <see cref="Capacity"/>.</param>
        /// <param name="item">The object to insert.</param>
        /// <remarks>The elements are shifted towards whichever end is closer, so that at most half of them are moved: when the elements in front of the insertion point are fewer, the front part moves one slot towards the head and the head steps back; otherwise the back part moves one slot towards the tail and the tail steps forward; a shift that crosses the end of the array is done as two copies, with the element that falls off one end landing on the other end</remarks>
        private void InternalInsert(int index, T item)
        {
            var array = _array;
            var size  = _size;
            if (size == 0)
            {
                // An empty deque has no layout to preserve, so the element simply goes into the slot the caller computed.
                array[index] = item;
                MoveNext(ref _tail);
            }
            else
            {
                var capacity = array.Length;
                var head     = _head;
                var tail     = _tail;
                if (tail == 0)
                {
                    /*
                     * The elements occupy the slots [head, capacity), so the insertion point is never in front of the head.
                     * The head cannot be 0 here, because that would mean the deque is full, and it would have grown already.
                     */
                    if (index - head == size)
                    {
                        // The insertion point is right after the last element, which is the first slot of the array.
                        array[0] = item;
                        _tail    = 1;
                    }
                    else if (index - head < size - index + head)
                    {
                        Array.Copy(array, head, array, head - 1, index - head);
                        array[index - 1] = item;
                        _head--;
                    }
                    else
                    {
                        // The element in the last slot moves to the first one.
                        var last = array[capacity - 1];
                        Array.Copy(array, index, array, index + 1, capacity - 1 - index);
                        array[0]     = last;
                        array[index] = item;
                        _tail        = 1;
                    }
                }
                else if (head < tail)
                {
                    // The elements occupy the slots [head, tail), so the insertion point is never in front of the head.
                    if (index - head < size - index + head)
                    {
                        if (head > 0)
                        {
                            Array.Copy(array, head, array, head - 1, index - head);
                            array[index - 1] = item;
                            _head--;
                        }
                        else if (index > 0)
                        {
                            // The element in the first slot moves to the last one.
                            var first = array[0];
                            Array.Copy(array, 1, array, 0, index - 1);
                            array[capacity - 1] = first;
                            array[index - 1]    = item;
                            _head               = capacity - 1;
                        }
                        else
                        {
                            array[capacity - 1] = item;
                            _head               = capacity - 1;
                        }
                    }
                    else
                    {
                        Array.Copy(array, index, array, index + 1, tail - index);
                        array[index] = item;
                        MoveNext(ref _tail);
                    }
                }
                else
                {
                    // The elements occupy the slots [head, capacity) and [0, tail), and both runs are not empty.
                    if (index == capacity)
                    {
                        // The slot right after the first run is the first slot of the second run.
                        index = 0;
                    }
                    if (index >= head)
                    {
                        // The insertion point is in the first run, so the elements in front of it are that run's prefix.
                        if (index - head < size - index + head)
                        {
                            Array.Copy(array, head, array, head - 1, index - head);
                            array[index - 1] = item;
                            _head--;
                        }
                        else
                        {
                            // The last element of the first run moves to the first slot.
                            var last = array[capacity - 1];
                            Array.Copy(array, index, array, index + 1, capacity - 1 - index);
                            Array.Copy(array, 0,     array, 1,         tail);
                            array[0]     = last;
                            array[index] = item;
                            _tail++;
                        }
                    }
                    else
                    {
                        // The insertion point is in the second run, so the whole first run is also in front of it.
                        if (index - head + capacity < size - index + head - capacity)
                        {
                            if (index == 0)
                            {
                                // The insertion point is the head of the second run, so only the first run moves.
                                Array.Copy(array, head, array, head - 1, capacity - head);
                                array[capacity - 1] = item;
                                _head--;
                            }
                            else
                            {
                                // The first element of the second run moves to the last slot.
                                var first = array[0];
                                Array.Copy(array, head, array, head - 1, capacity - head);
                                Array.Copy(array, 1,    array, 0,        index - 1);
                                array[capacity - 1] = first;
                                array[index - 1]    = item;
                                _head--;
                            }
                        }
                        else
                        {
                            Array.Copy(array, index, array, index + 1, tail - index);
                            array[index] = item;
                            _tail++;
                        }
                    }
                }
            }
            _size++;
            _version++;
        }

        /// <summary>
        /// Removes all elements from the <see cref="Deque{T}"/>.
        /// </summary>
        public void Clear()
        {
            var size = _size;
            if (size != 0)
            {
                var array = _array;
                var head  = _head;
                var tail  = _tail;
                // The elements are cleared so that the array does not keep references to them alive; a wrapped deque needs two clears, one per run.
                if (tail == 0 || head < tail)
                {
                    Array.Clear(array, head, size);
                }
                else
                {
                    Array.Clear(array, head, array.Length - head);
                    Array.Clear(array, 0,    tail);
                }
                _size = 0;
            }
            _head = 0;
            _tail = 0;
            _version++;
        }

        /// <summary>
        /// Removes the element at the specified index in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="index">The zero-based index of the element to remove.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is less than 0, or is greater than or equal to the number of elements in the <see cref="Deque{T}"/>.</exception>
        public void RemoveAt(int index)
        {
            if (index < 0 || index >= _size)
            {
                throw new ArgumentOutOfRangeException();
            }
            // The public index is logical, but the private method works on physical indices.
            InternalRemoveAt(ToIndex(index));
        }

        /// <summary>
        /// Removes the element at the specified physical slot.
        /// </summary>
        /// <param name="index">The physical slot index, which must be an element index and not the capacity.</param>
        /// <remarks>The elements are shifted towards whichever end is closer, so that at most half of them are moved: when the elements in front of the removed one are fewer, the front part moves one slot towards the tail and the head steps forward; otherwise the back part moves one slot towards the head and the tail steps back; the vacated slot is cleared, so that the array does not keep a reference to the removed element alive</remarks>
        private void InternalRemoveAt(int index)
        {
            var array    = _array;
            var capacity = array.Length;
            var size     = _size;
            var head     = _head;
            var tail     = _tail;

            if (tail == 0)
            {
                // The elements occupy the slots [head, capacity), so the removed one is never in front of the head.
                if (index - head < size - 1 - index + head)
                {
                    Array.Copy(array, head, array, head + 1, index - head);
                    array[head] = default;
                    _head++;
                }
                else
                {
                    Array.Copy(array, index + 1, array, index, capacity - 1 - index);
                    // The tail was 0, so the slot before it is the last slot of the array.
                    _tail        = capacity - 1;
                    array[_tail] = default;
                }
            }
            else if (head < tail)
            {
                // The elements occupy the slots [head, tail), so the removed one is never in front of the head.
                if (index - head < size - 1 - index + head)
                {
                    Array.Copy(array, head, array, head + 1, index - head);
                    array[head] = default;
                    _head++;
                }
                else
                {
                    Array.Copy(array, index + 1, array, index, tail - 1 - index);
                    _tail--;
                    array[_tail] = default;
                }
            }
            else if (index >= head)
            {
                // The elements occupy the slots [head, capacity) and [0, tail); the removed one is in the first run.
                if (index - head < size - 1 - index + head)
                {
                    Array.Copy(array, head, array, head + 1, index - head);
                    array[head] = default;
                    MoveNext(ref _head);
                }
                else
                {
                    // The first element of the second run lands in the last slot.
                    var first = array[0];
                    Array.Copy(array, index + 1, array, index, capacity - 1 - index);
                    Array.Copy(array, 1,         array, 0,     tail - 1);
                    array[capacity - 1] = first;
                    _tail--;
                    array[_tail] = default;
                }
            }
            else
            {
                // The removed one is in the second run, so the whole first run is also in front of it.
                if (index - head + capacity < size - 1 - index + head - capacity)
                {
                    // The last element of the first run lands in the first slot.
                    var last = array[capacity - 1];
                    Array.Copy(array, head, array, head + 1, capacity - 1 - head);
                    Array.Copy(array, 0,    array, 1,        index);
                    array[0]    = last;
                    array[head] = default;
                    MoveNext(ref _head);
                }
                else
                {
                    Array.Copy(array, index + 1, array, index, tail - 1 - index);
                    _tail--;
                    array[_tail] = default;
                }
            }
            _size--;
            _version++;
        }

        /// <summary>
        /// Removes the first occurrence of the specified object from the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to remove.</param>
        /// <returns><see langword="true"/> if removed successfully; otherwise, <see langword="false"/>.</returns>
        public bool Remove(T item)
        {
            // The internal search returns a physical index, which is exactly what the internal removal expects.
            var index = InternalIndexOf(item);
            if (index < 0)
            {
                return false;
            }
            InternalRemoveAt(index);
            return true;
        }

        /// <summary>
        /// Removes the last occurrence of the specified object from the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to remove.</param>
        /// <returns><see langword="true"/> if removed successfully; otherwise, <see langword="false"/>.</returns>
        public bool RemoveLast(T item)
        {
            // The internal search returns a physical index, which is exactly what the internal removal expects.
            var index = InternalLastIndexOf(item);
            if (index < 0)
            {
                return false;
            }
            InternalRemoveAt(index);
            return true;
        }

        /// <summary>
        /// Removes and returns the object at the head of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <returns>The object removed from the head of the <see cref="Deque{T}"/>.</returns>
        /// <exception cref="InvalidOperationException">The <see cref="Deque{T}"/> is empty.</exception>
        public T DequeueFirst()
        {
            if (_size == 0)
            {
                ThrowForEmptyDeque();
            }

            var head  = _head;
            var array = _array;

            // The slot is cleared so that the array does not keep a reference to the removed element alive.
            var removed = array[head];
            array[head] = default;

            MoveNext(ref _head);

            _size--;
            _version++;
            return removed;
        }

        /// <summary>
        /// Removes the object at the head of the <see cref="Deque{T}"/> and assigns it to the <paramref name="result"/> parameter.
        /// </summary>
        /// <param name="result">The object removed from the head of the <see cref="Deque{T}"/>.</param>
        /// <returns><see langword="true"/> if removed successfully; otherwise, <see langword="false"/>.</returns>
        public bool TryDequeueFirst(out T result)
        {
            if (_size == 0)
            {
                result = default;
                return false;
            }

            var head  = _head;
            var array = _array;

            // The slot is cleared so that the array does not keep a reference to the removed element alive.
            result      = array[head];
            array[head] = default;

            MoveNext(ref _head);

            _size--;
            _version++;
            return true;
        }

        /// <summary>
        /// Removes and returns the object at the tail of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <returns>The object removed from the tail of the <see cref="Deque{T}"/>.</returns>
        /// <exception cref="InvalidOperationException">The <see cref="Deque{T}"/> is empty.</exception>
        public T DequeueLast()
        {
            if (_size == 0)
            {
                ThrowForEmptyDeque();
            }

            MovePrevious(ref _tail);

            var tail  = _tail;
            var array = _array;

            // The slot is cleared so that the array does not keep a reference to the removed element alive.
            var removed = array[tail];
            array[tail] = default;

            _size--;
            _version++;
            return removed;
        }

        /// <summary>
        /// Removes the object at the tail of the <see cref="Deque{T}"/> and assigns it to the <paramref name="result"/> parameter.
        /// </summary>
        /// <param name="result">The object removed from the tail of the <see cref="Deque{T}"/>.</param>
        /// <returns><see langword="true"/> if removed successfully; otherwise, <see langword="false"/>.</returns>
        public bool TryDequeueLast(out T result)
        {
            if (_size == 0)
            {
                result = default;
                return false;
            }

            MovePrevious(ref _tail);

            var tail  = _tail;
            var array = _array;

            // The slot is cleared so that the array does not keep a reference to the removed element alive.
            result      = array[tail];
            array[tail] = default;

            _size--;
            _version++;
            return true;
        }

        /// <summary>
        /// Copies all elements from the <see cref="Deque{T}"/> into the specified array.
        /// </summary>
        /// <param name="array">The array into which the elements of the <see cref="Deque{T}"/> are copied.</param>
        /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="arrayIndex"/> is less than 0 or greater than the length of <paramref name="array"/>.</exception>
        /// <exception cref="ArgumentException">The number of elements in the <see cref="Deque{T}"/> is greater than the available space in <paramref name="array"/> from <paramref name="arrayIndex"/> to the end.</exception>
        public void CopyTo(T[] array, int arrayIndex)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }
            if (arrayIndex < 0 || arrayIndex > array.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayIndex), arrayIndex, null);
            }
            if (array.Length - arrayIndex < _size)
            {
                throw new ArgumentException(
                    $"The number of elements in the source deque is greater than the available space from {nameof(arrayIndex)} to the end of the target {nameof(array)}."
                );
            }
            var numToCopy = _size;
            if (numToCopy == 0)
            {
                return;
            }
            // The first copy takes as much as is left of the run that starts at the head; the second one takes the rest from the start of the array.
            var firstPart = _array.Length - _head < numToCopy ? _array.Length - _head : numToCopy;
            Array.Copy(_array, _head, array, arrayIndex, firstPart);
            numToCopy -= firstPart;
            if (numToCopy > 0)
            {
                Array.Copy(_array, 0, array, arrayIndex + _array.Length - _head, numToCopy);
            }
        }

        /// <summary>
        /// Determines whether an element is in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to locate in the <see cref="Deque{T}"/>.</param>
        /// <returns><see langword="true"/> if <paramref name="item"/> is found in the <see cref="Deque{T}"/>; otherwise, <see langword="false"/>.</returns>
        public bool Contains(T item)
        {
            return InternalIndexOf(item) >= 0;
        }

        /// <summary>
        /// Searches for the specified object and returns the zero-based index of the first match in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to locate in the <see cref="Deque{T}"/>.</param>
        /// <returns>The zero-based index of the first match in the <see cref="Deque{T}"/>, if found; otherwise, -1.</returns>
        public int IndexOf(T item)
        {
            var index = InternalIndexOf(item);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the first match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="item">The object to locate in the <see cref="Deque{T}"/>.</param>
        /// <returns>The physical index of the first match, if found; otherwise, -1.</returns>
        /// <remarks>A wrapped deque is searched one run at a time, because each run is contiguous; the first run is searched first because it holds the older elements</remarks>
        private int InternalIndexOf(T item)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array = _array;
            var head  = _head;
            var tail  = _tail;
            if (tail == 0 || head < tail)
            {
                return Array.IndexOf(array, item, head, size);
            }
            var index = Array.IndexOf(array, item, head, array.Length - head);
            return index >= 0 ? index : Array.IndexOf(array, item, 0, tail);
        }

        /// <summary>
        /// Searches for an element matching the specified condition and returns the zero-based index of the first matching element in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <returns>The zero-based index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        public int FindIndex(Predicate<T> match)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }
            var index = InternalFindIndex(match);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the first match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <returns>The physical index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>It uses the same run-by-run structure as <c>InternalIndexOf</c>, only with a predicate instead of an item</remarks>
        private int InternalFindIndex(Predicate<T> match)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array = _array;
            var head  = _head;
            var tail  = _tail;
            if (tail == 0 || head < tail)
            {
                return Array.FindIndex(array, head, size, match);
            }
            var index = Array.FindIndex(array, head, array.Length - head, match);
            return index >= 0 ? index : Array.FindIndex(array, 0, tail, match);
        }

        /// <summary>
        /// Searches for an element matching the specified condition and returns the zero-based index of the first matching element in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter passed by the user.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The zero-based index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        public int FindIndex<TState>(ParameterizedPredicate<T, TState> match, TState state)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }
            var index = InternalFindIndex(match, state);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the first match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter passed by the user.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The physical index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>It uses the same run-by-run structure as <c>InternalFindIndex</c>, because it only differs in how the predicate is called</remarks>
        private int InternalFindIndex<TState>(ParameterizedPredicate<T, TState> match, TState state)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array = _array;
            var head  = _head;
            var tail  = _tail;
            if (tail == 0 || head < tail)
            {
                return FindIndex(array, head, size, match, state);
            }
            var index = FindIndex(array, head, array.Length - head, match, state);
            return index >= 0 ? index : FindIndex(array, 0, tail, match, state);
        }

        /// <summary>
        /// Searches for the specified object and returns the zero-based index of the last match in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="item">The object to locate in the <see cref="Deque{T}"/>.</param>
        /// <returns>The zero-based index of the last match in the <see cref="Deque{T}"/>, if found; otherwise, -1.</returns>
        public int LastIndexOf(T item)
        {
            var index = InternalLastIndexOf(item);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the last match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="item">The object to locate in the <see cref="Deque{T}"/>.</param>
        /// <returns>The physical index of the last match, if found; otherwise, -1.</returns>
        /// <remarks>A wrapped deque is searched backwards one run at a time, so the second run comes first, because it holds the newer elements</remarks>
        private int InternalLastIndexOf(T item)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array    = _array;
            var capacity = array.Length;
            var head     = _head;
            var tail     = _tail;
            if (tail == 0)
            {
                return Array.LastIndexOf(array, item, capacity - 1, size);
            }
            if (head < tail)
            {
                return Array.LastIndexOf(array, item, tail - 1, size);
            }
            var index = Array.LastIndexOf(array, item, tail - 1, tail);
            return index >= 0 ? index : Array.LastIndexOf(array, item, capacity - 1, capacity - head);
        }

        /// <summary>
        /// Scans the specified range of an array forwards for the first element that matches the condition.
        /// </summary>
        /// <param name="array">The array to scan.</param>
        /// <param name="startIndex">The zero-based index at which the scan starts.</param>
        /// <param name="count">The number of elements to scan.</param>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter to pass to <paramref name="match"/>.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The zero-based index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>The scan is written out by hand, because none of the <c>Array.FindIndex</c> overloads takes a state argument</remarks>
        private static int FindIndex<TState>(
            T[]                               array,
            int                               startIndex,
            int                               count,
            ParameterizedPredicate<T, TState> match,
            TState                            state)
        {
            var endIndex = startIndex + count;
            for (var i = startIndex; i < endIndex; i++)
            {
                if (match(array[i], state))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Searches for an element matching the specified condition and returns the zero-based index of the last matching element in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <returns>The zero-based index of the last element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        public int FindLastIndex(Predicate<T> match)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }
            var index = InternalFindLastIndex(match);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the last match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <returns>The physical index of the last element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>It uses the same backwards, run-by-run structure as <c>InternalLastIndexOf</c>, only with a predicate instead of an item</remarks>
        private int InternalFindLastIndex(Predicate<T> match)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array    = _array;
            var capacity = array.Length;
            var head     = _head;
            var tail     = _tail;
            if (tail == 0)
            {
                return Array.FindLastIndex(array, capacity - 1, size, match);
            }
            if (head < tail)
            {
                return Array.FindLastIndex(array, tail - 1, size, match);
            }
            var index = Array.FindLastIndex(array, tail - 1, tail, match);
            return index >= 0 ? index : Array.FindLastIndex(array, capacity - 1, capacity - head, match);
        }

        /// <summary>
        /// Searches for an element matching the specified condition and returns the zero-based index of the last matching element in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter passed by the user.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The zero-based index of the last element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        public int FindLastIndex<TState>(ParameterizedPredicate<T, TState> match, TState state)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match));
            }
            var index = InternalFindLastIndex(match, state);
            return index >= 0 ? ToLogicalIndex(index) : index;
        }

        /// <summary>
        /// Returns the physical index of the last match, which the public members convert into a logical index.
        /// </summary>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter passed by the user.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The physical index of the last element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>It uses the same backwards, run-by-run structure as <c>InternalFindLastIndex</c>, because it only differs in how the predicate is called</remarks>
        private int InternalFindLastIndex<TState>(ParameterizedPredicate<T, TState> match, TState state)
        {
            var size = _size;
            if (size == 0)
            {
                return -1;
            }
            var array    = _array;
            var capacity = array.Length;
            var head     = _head;
            var tail     = _tail;
            if (tail == 0)
            {
                return FindLastIndex(array, capacity - 1, size, match, state);
            }
            if (head < tail)
            {
                return FindLastIndex(array, tail - 1, size, match, state);
            }
            var index = FindLastIndex(array, tail - 1, tail, match, state);
            return index >= 0 ? index : FindLastIndex(array, capacity - 1, capacity - head, match, state);
        }

        /// <summary>
        /// Scans the specified range of an array backwards for the first element that matches the condition.
        /// </summary>
        /// <param name="array">The array to scan.</param>
        /// <param name="startIndex">The zero-based index at which the scan starts, which is scanned first.</param>
        /// <param name="count">The number of elements to scan, going towards the first slot.</param>
        /// <param name="match">The condition.</param>
        /// <param name="state">The state parameter to pass to <paramref name="match"/>.</param>
        /// <typeparam name="TState">The type of the state parameter.</typeparam>
        /// <returns>The zero-based index of the first element matching <paramref name="match"/>, if found; otherwise, -1.</returns>
        /// <remarks>The backwards scan is written out by hand, because none of the <c>Array.FindLastIndex</c> overloads takes a state argument</remarks>
        private static int FindLastIndex<TState>(
            T[]                               array,
            int                               startIndex,
            int                               count,
            ParameterizedPredicate<T, TState> match,
            TState                            state)
        {
            var endIndex = startIndex - count;
            for (var i = startIndex; i > endIndex; i--)
            {
                if (match(array[i], state))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Ensures that the capacity of the <see cref="Deque{T}"/> is at least the specified value.
        /// </summary>
        /// <param name="capacity">The minimum capacity to ensure.</param>
        /// <returns>The new capacity of the <see cref="Deque{T}"/>.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 0.</exception>
        public int EnsureCapacity(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, null);
            }
            if (_array.Length < capacity)
            {
                Grow(capacity);
            }
            return _array.Length;
        }

        private void Grow(int capacity)
        {
            const int growFactor  = 2;
            const int minimumGrow = 4;

            // Doubling keeps the appends amortized constant, while the minimum grow keeps a deque that starts from nothing from reallocating on every single append; the requested capacity wins when it is larger.
            var newCapacity = checked(_array.Length * growFactor);
            newCapacity = Math.Max(newCapacity, checked(_array.Length + minimumGrow));
            if (newCapacity < capacity)
            {
                newCapacity = capacity;
            }
            SetCapacity(newCapacity);
        }

        /// <summary>
        /// Sets the capacity of the <see cref="Deque{T}"/> to the number of elements in the <see cref="Deque{T}"/> (if that number is less than 90% of the current capacity).
        /// </summary>
        public void TrimExcess()
        {
            // Shrinking by a few slots is not worth an allocation, so only a clearly oversized array is repacked.
            var threshold = (int)(_array.Length * 0.9);
            if (_size < threshold)
            {
                SetCapacity(_size);
            }
        }

        /// <summary>
        /// Sets the capacity of the <see cref="Deque{T}"/> to the specified value.
        /// </summary>
        /// <param name="capacity">The new capacity.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than the number of elements in the <see cref="Deque{T}"/>.</exception>
        public void TrimExcess(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, null);
            }
            if (capacity < _size)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, null);
            }
            SetCapacity(capacity);
        }

        /// <summary>
        /// Moves the elements into a new array of the specified capacity, packed from slot 0.
        /// </summary>
        /// <param name="capacity">The capacity of the new array, which must be at least the number of elements.</param>
        /// <remarks>Both indices are rewritten by this method, and the two runs are copied in logical order, so a wrapped deque becomes contiguous</remarks>
        private void SetCapacity(int capacity)
        {
            var array    = _array;
            var head     = _head;
            var tail     = _tail;
            var size     = _size;
            var newArray = new T[capacity];
            if (size != 0)
            {
                if (tail == 0 || head < tail)
                {
                    Array.Copy(array, head, newArray, 0, size);
                }
                else
                {
                    Array.Copy(array, head, newArray, 0,                   array.Length - head);
                    Array.Copy(array, 0,    newArray, array.Length - head, tail);
                }
            }
            _array = newArray;
            _head  = 0;
            // The elements now end at the size, but a tail equal to the capacity would look like a wrapped one, so a completely full array keeps 0 there instead.
            _tail  = size == capacity ? 0 : size;
            _version++;
        }

        /// <summary>
        /// Copies all elements of the <see cref="Deque{T}"/> into a new array.
        /// </summary>
        /// <returns>A new array containing all elements copied from the <see cref="Deque{T}"/>.</returns>
        public T[] ToArray()
        {
            var size = _size;
            if (size == 0)
            {
                return Array.Empty<T>();
            }
            var array  = _array;
            var head   = _head;
            var tail   = _tail;
            var array1 = new T[size];
            // A contiguous deque is a single copy; a wrapped one needs the two runs joined in logical order.
            if (tail == 0 || head < tail)
            {
                Array.Copy(array, head, array1, 0, size);
            }
            else
            {
                Array.Copy(array, head, array1, 0,                   array.Length - head);
                Array.Copy(array, 0,    array1, array.Length - head, tail);
            }
            return array1;
        }

        /// <summary>
        /// Steps one slot towards the head, wrapping from the first slot to the last one.
        /// </summary>
        /// <param name="index">The physical slot index to step, which is wrapped in place.</param>
        private void MovePrevious(ref int index)
        {
            index = index == 0 ? _array.Length - 1 : index - 1;
        }

        /// <summary>
        /// Steps one slot towards the tail, wrapping from the last slot to the first one.
        /// </summary>
        /// <param name="index">The physical slot index to step, which is wrapped in place.</param>
        private void MoveNext(ref int index)
        {
            index = index == _array.Length - 1 ? 0 : index + 1;
        }

        /// <summary>
        /// Reverses the order of the elements in the <see cref="Deque{T}"/>.
        /// </summary>
        /// <remarks>
        /// A wrapped deque is reversed by reversing each run on its own and then putting the runs back in the opposite order, because reversing the circular sequence as a whole would only reverse it inside each run
        /// The runs then have to be moved so that the head is 0 again, which is the only part that is not a plain <see cref="Array.Reverse{T}(T[])"/>
        /// </remarks>
        public void Reverse()
        {
            var size = _size;
            if (size < 2)
            {
                return;
            }
            var array = _array;
            var head  = _head;
            var tail  = _tail;
            if (tail == 0 || head < tail)
            {
                Array.Reverse(array, head, size);
            }
            else
            {
                var capacity = array.Length;
                Array.Reverse(array, head, capacity - head);
                Array.Reverse(array, 0,    tail);
                // Reversing the runs one at a time leaves them in the wrong order, so they still have to be swapped.
                if (head == tail)
                {
                    // The array is full, so the swapped runs still fill it and both indices can stay 0.
                    _head = 0;
                    _tail = 0;
                }
                else if (tail >= capacity - head)
                {
                    // The second run is not the shorter one, so the first one is moved behind it, which makes the result contiguous from the start of the array.
                    Array.Copy(array, head, array, tail, capacity - head);
                    Array.Clear(array, size, capacity - size);
                    _head = 0;
                    _tail = size;
                }
                else
                {
                    // The first run is the longer one, so the second one is moved behind it, which makes the result end at the end of the array.
                    Array.Copy(array, 0, array, capacity - size, tail);
                    Array.Clear(array, 0, capacity - size);
                    _head = head - tail;
                    _tail = 0;
                }
            }
            _version++;
        }

        /// <summary>
        /// Converts a physical slot index into a logical index, which is the distance from the head in logical order.
        /// </summary>
        /// <param name="index">The physical slot index.</param>
        /// <returns>The logical index.</returns>
        private int ToLogicalIndex(int index)
        {
            var head     = _head;
            var capacity = _array.Length;
            return index - head >= 0 ? index - head : index - head + capacity;
        }

        /// <summary>
        /// Converts a logical index into a physical slot index, wrapping once around the end of the array when the index does not fit in the slots from the head onwards.
        /// </summary>
        /// <param name="logicalIndex">The logical index, which must be less than the number of elements.</param>
        /// <returns>The physical slot index.</returns>
        /// <remarks>The unsigned comparison expresses the wrapping as a single check</remarks>
        private int ToIndex(int logicalIndex)
        {
            var head     = _head;
            var capacity = _array.Length;
            // Computing the sum as an unsigned integer prevents a wrap to a negative value and allows the fit to be checked with a single comparison.
            return (uint)head + (uint)logicalIndex < (uint)capacity
                       ? head + logicalIndex
                       : head + logicalIndex - capacity;
        }

        /// <summary>
        /// Converts a logical index into a physical slot index, allowing a logical index equal to the number of elements, which maps to the slot right after the last element.
        /// </summary>
        /// <param name="logicalIndex">The logical index, which must not be greater than the number of elements.</param>
        /// <returns>The physical slot index, which may be the capacity.</returns>
        /// <remarks>Inserting at the end needs that slot, and it is not a valid element index</remarks>
        private int ToIndexCapacityIsValid(int logicalIndex)
        {
            var head     = _head;
            var capacity = _array.Length;
            // Computing the sum as an unsigned integer prevents a wrap to a negative value and allows the fit to be checked with a single comparison.
            return (uint)head + (uint)logicalIndex <= (uint)capacity
                       ? head + logicalIndex
                       : head + logicalIndex - capacity;
        }

        private static void ThrowForEmptyDeque()
        {
            throw new InvalidOperationException("The deque is empty.");
        }

        /// <summary>
        /// Gets an enumerator that enumerates all elements of the <see cref="Deque{T}"/>.
        /// </summary>
        /// <returns>An enumerator that enumerates all elements of the <see cref="Deque{T}"/>.</returns>
        public Enumerator GetEnumerator()
        {
            return new Enumerator(this);
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
        {
            return GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>
        /// An enumerator used to enumerate the <see cref="Deque{T}"/>.
        /// </summary>
        public struct Enumerator : IEnumerator<T>
        {
            private readonly Deque<T> _deque;

            private readonly int _version;

            // The logical index of the current element, -1 before the first step, and -2 once the enumeration is over or the enumerator has been disposed.
            private int _index;

            private T _current;

            internal Enumerator(Deque<T> deque)
            {
                _deque   = deque;
                _version = deque._version;
                _index   = -1;
                _current = default;
            }

            /// <inheritdoc />
            public void Dispose()
            {
                _index   = -2;
                _current = default;
            }

            /// <inheritdoc />
            public bool MoveNext()
            {
                if (_version != _deque._version)
                {
                    throw new InvalidOperationException();
                }
                if (_index == -2)
                {
                    // The stop state is sticky, so a finished enumerator keeps returning false instead of restarting.
                    return false;
                }
                _index++;
                if (_index == _deque._size)
                {
                    _index   = -2;
                    _current = default;
                    return false;
                }
                _current = _deque._array[_deque.ToIndex(_index)];
                return true;
            }

            /// <inheritdoc />
            public readonly T Current
            {
                get
                {
                    if (_index < 0)
                    {
                        ThrowEnumerationNotStartedOrEnded();
                    }
                    return _current;
                }
            }

            private readonly void ThrowEnumerationNotStartedOrEnded()
            {
                throw new InvalidOperationException(
                    _index == -1 ? "Enumeration has not started." : "Enumeration has ended"
                );
            }

            readonly object IEnumerator.Current => Current;

            void IEnumerator.Reset()
            {
                if (_version != _deque._version)
                {
                    throw new InvalidOperationException();
                }
                _index   = -1;
                _current = default;
            }
        }
    }
}
