// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
#if NET8_0_OR_GREATER
using System.ComponentModel;
#endif
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;

namespace ReadHeavyCollections;

/// <summary>
/// Represents a set of values that is highly optimized for read but performs poorly in write operations.
/// </summary>
/// <typeparam name="T">The type for the values.</typeparam>
[DebuggerDisplay("Count = {Count}")]
[Serializable]
public sealed class ReadHeavySet<T> : ICollection<T>, IEnumerable<T>, IEnumerable, IReadOnlyCollection<T>, ISet<T>, ICollection, IReadOnlySet<T>, ISerializable, IDeserializationCallback
{
    private readonly Lock _lock = new();
    private readonly HashSet<T> _hashSet;
    private readonly bool _isComparerSet;
    private readonly IEqualityComparer<T>? _comparer;
    private FrozenSet<T> _frozenSet;

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class.
    /// The set is empty.
    /// </summary>
    public ReadHeavySet()
    {
        _isComparerSet = false;
        _hashSet = [];
        _frozenSet = _hashSet.ToFrozenSet();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class with the specified input sequence.
    /// </summary>
    /// <param name="collection">An input sequence.</param>
    public ReadHeavySet(IEnumerable<T> collection)
    {
        _isComparerSet = false;
        _hashSet = [.. collection];
        _frozenSet = _hashSet.ToFrozenSet();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class with the provided comparer.
    /// The set is empty.
    /// </summary>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavySet(IEqualityComparer<T> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _hashSet = [with(comparer)];
        _frozenSet = _hashSet.ToFrozenSet(comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class from the provided set.
    /// </summary>
    /// <param name="set">The set.</param>
    public ReadHeavySet(ISet<T> set)
    {
        _isComparerSet = false;
        _hashSet = [.. set];
        _frozenSet = _hashSet.ToFrozenSet();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class with the specified input sequence and provided comparer.
    /// </summary>
    /// <param name="collection">An input sequence.</param>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavySet(IEnumerable<T> collection, IEqualityComparer<T> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _hashSet = collection.ToHashSet(comparer);
        _frozenSet = _hashSet.ToFrozenSet(comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavySet{T}"/> class from the provided set and comparer.
    /// </summary>
    /// <param name="set">The input sequence.</param>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavySet(ISet<T> set, IEqualityComparer<T> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _hashSet = set.ToHashSet(comparer);
        _frozenSet = _hashSet.ToFrozenSet(comparer);
    }
    #endregion

    #region PublicExtraMethods

    /// <summary>
    /// Adds multiple entries to the <see cref="ReadHeavySet{T}"/> in a more optimal way than multiple <see cref="ReadHeavySet{T}.Add(T)"/> calls.
    /// </summary>
    /// <param name="items">An input sequence to add to the set.</param>
    public void AddRange(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        using var e = items.GetEnumerator();
        if (!e.MoveNext())
        {
            return;
        }

        if (items is ICollection<T> coll)
        {
            _hashSet.EnsureCapacity(_hashSet.Count + coll.Count);
        }
        else if (items is IReadOnlyCollection<T> roColl)
        {
            _hashSet.EnsureCapacity(_hashSet.Count + roColl.Count);
        }

        lock (_lock)
        {
            bool added = false;

            if (_hashSet.Add(e.Current))
            {
                added = true;
            }

            while (e.MoveNext())
            {
                if (_hashSet.Add(e.Current))
                {
                    added = true;
                }
            }

            if (added)
            {
                Freeze();
            }
        }
    }
    #endregion

    #region HelperMethods

    private void Freeze()
    {
        var frozen = _isComparerSet
            ? _hashSet.ToFrozenSet(_comparer)
            : _hashSet.ToFrozenSet();

        Volatile.Write(ref _frozenSet, frozen);
    }
    #endregion

    #region ICollection<T>

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.Count"/>
    /// </summary>
    public int Count
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenSet.Count;
    }

    bool ICollection<T>.IsReadOnly => false;

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.Add(T)" path="/summary"/>
    /// </summary>
    /// <param name="item">The item to add to the set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.Add(T)" path="/returns"/></returns>
    public bool Add(T item)
    {
        lock (_lock)
        {
            if (_hashSet.Add(item))
            {
                Freeze();
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.Add(T)" path="/summary"/>
    /// </summary>
    /// <param name="item"><inheritdoc cref="HashSet{T}.Add(T)" path="/param[@name='item']/node()"/></param>
    void ICollection<T>.Add(T item) => Add(item);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.Clear"/>
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            var wasNotEmpty = _hashSet.Count > 0;
            if (wasNotEmpty)
            {
                _hashSet.Clear();
                Freeze();
            }
        }
    }

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.Contains(T)" path="/summary"/>
    /// </summary>
    /// <param name="item">The item to locate in the set.</param>
    /// <returns><inheritdoc cref="FrozenSet{T}.Contains(T)" path="/returns"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(T item) => _frozenSet.Contains(item);

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.CopyTo(T[], int)" path="/summary"/>
    /// </summary>
    /// <param name="array"><inheritdoc cref="FrozenSet{T}.CopyTo(T[], int)" path="/param[@name='array']/node()"/></param>
    /// <param name="arrayIndex"><inheritdoc cref="FrozenSet{T}.CopyTo(T[], int)" path="/param[@name='arrayIndex']/node()"/></param>
    public void CopyTo(T[] array, int arrayIndex) => _frozenSet.CopyTo(array, arrayIndex);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.Remove(T)" path="/summary"/>
    /// </summary>
    /// <param name="item">The item to remove from the set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.Remove(T)" path="/returns"/></returns>
    public bool Remove(T item)
    {
        bool removed;
        lock (_lock)
        {
            removed = _hashSet.Remove(item);
            if (removed)
            {
                Freeze();
            }
        }

        return removed;
    }

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.GetEnumerator" path="/summary"/>
    /// </summary>
    /// <returns><inheritdoc cref="FrozenSet{T}.GetEnumerator" path="/returns"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerator<T> GetEnumerator() => _frozenSet.GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    IEnumerator IEnumerable.GetEnumerator() => _frozenSet.GetEnumerator();
    #endregion

    #region ISet<T>
    bool ISet<T>.Add(T item)
    {
        bool added;
        lock (_lock)
        {
            added = _hashSet.Add(item);
            if (added)
            {
                Freeze();
            }
        }

        return added;
    }

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.ExceptWith(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other"><inheritdoc cref="HashSet{T}.ExceptWith(IEnumerable{T})" path="/param[@name='other']/node()"/></param>
    public void ExceptWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            _hashSet.ExceptWith(other);
            Freeze();
        }
    }

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.IntersectWith(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other"><inheritdoc cref="HashSet{T}.IntersectWith(IEnumerable{T})" path="/param[@name='other']/node()"/></param>
    public void IntersectWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            _hashSet.IntersectWith(other);
            Freeze();
        }
    }

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.IsProperSubsetOf(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.IsProperSubsetOf(IEnumerable{T})" path="/returns"/></returns>
    public bool IsProperSubsetOf(IEnumerable<T> other) => _frozenSet.IsProperSubsetOf(other);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.IsProperSupersetOf(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.IsProperSupersetOf(IEnumerable{T})" path="/returns"/></returns>
    public bool IsProperSupersetOf(IEnumerable<T> other) => _frozenSet.IsProperSupersetOf(other);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.IsSubsetOf(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.IsSubsetOf(IEnumerable{T})" path="/returns"/></returns>
    public bool IsSubsetOf(IEnumerable<T> other) => _frozenSet.IsSubsetOf(other);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.IsSupersetOf(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="HashSet{T}.IsSupersetOf(IEnumerable{T})" path="/returns"/></returns>
    public bool IsSupersetOf(IEnumerable<T> other) => _frozenSet.IsSupersetOf(other);

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.Overlaps(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="FrozenSet{T}.Overlaps(IEnumerable{T})" path="/returns"/></returns>
    public bool Overlaps(IEnumerable<T> other) => _frozenSet.Overlaps(other);

    /// <summary>
    /// <inheritdoc cref="FrozenSet{T}.SetEquals(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    /// <returns><inheritdoc cref="FrozenSet{T}.SetEquals(IEnumerable{T})" path="/returns"/></returns>
    public bool SetEquals(IEnumerable<T> other) => _frozenSet.SetEquals(other);

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.SymmetricExceptWith(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to compare with the current set.</param>
    public void SymmetricExceptWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            _hashSet.SymmetricExceptWith(other);
            Freeze();
        }
    }

    /// <summary>
    /// <inheritdoc cref="HashSet{T}.UnionWith(IEnumerable{T})" path="/summary"/>
    /// </summary>
    /// <param name="other">The collection to add to the current set.</param>
    public void UnionWith(IEnumerable<T> other)
    {
        lock (_lock)
        {
            _hashSet.UnionWith(other);
            Freeze();
        }
    }
    #endregion

    #region ICollection
    bool ICollection.IsSynchronized => true;

    object ICollection.SyncRoot => this;

    void ICollection.CopyTo(Array array, int index) => ((ICollection)_frozenSet).CopyTo(array, index);
    #endregion

    #region ISerializable

    /// <summary>
    /// <inheritdoc path="/summary"/>
    /// </summary>
    /// <param name="info"><inheritdoc path="/param[@name='info']/node()"/></param>
    /// <param name="context"><inheritdoc path="/param[@name='context']/node()"/></param>
#if NET8_0_OR_GREATER
    [Obsolete("This API supports obsolete formatter-based serialization. It should not be called or extended by application code.", DiagnosticId = "SYSLIB0051", UrlFormat = "https://aka.ms/dotnet-warnings/{0}")]
    [EditorBrowsable(EditorBrowsableState.Never)]
#endif
    public void GetObjectData(SerializationInfo info, StreamingContext context) => _hashSet.GetObjectData(info, context);
    #endregion

    #region IDeserializationCallback

    /// <summary>
    /// <inheritdoc path="/summary"/>
    /// </summary>
    /// <param name="sender"><inheritdoc path="/param[@name='sender']/node()"/></param>
    public void OnDeserialization(object? sender)
    {
        lock (_lock)
        {
            _hashSet.OnDeserialization(sender);
            Freeze();
        }
    }
    #endregion
}
