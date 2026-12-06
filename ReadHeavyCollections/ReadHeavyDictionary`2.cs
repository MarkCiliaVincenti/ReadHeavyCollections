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
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;

namespace ReadHeavyCollections;

/// <summary>
/// Represents a collection of keys and values that is highly optimized for read but performs poorly in write operations.
/// </summary>
/// <typeparam name="TKey">The non-nullable type for the keys.</typeparam>
/// <typeparam name="TValue">The type for the values.</typeparam>
[DebuggerDisplay("Count = {Count}")]
[Serializable]
public sealed class ReadHeavyDictionary<TKey, TValue> : ICollection<KeyValuePair<TKey, TValue>>, IEnumerable<KeyValuePair<TKey, TValue>>, IEnumerable, IDictionary<TKey, TValue>, IReadOnlyCollection<KeyValuePair<TKey, TValue>>, IReadOnlyDictionary<TKey, TValue>, ICollection, IDictionary, ISerializable, IDeserializationCallback where TKey : notnull
{
    private readonly Lock _lock = new();
    private readonly Dictionary<TKey, TValue> _dictionary;
    private readonly bool _isComparerSet;
    private readonly IEqualityComparer<TKey>? _comparer;
    private FrozenDictionary<TKey, TValue> _frozenDictionary;

    #region Constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class.
    /// The dictionary is empty.
    /// </summary>
    public ReadHeavyDictionary()
    {
        _isComparerSet = false;
        _dictionary = [];
        _frozenDictionary = _dictionary.ToFrozenDictionary();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class with the specified key/value pairs.
    /// </summary>
    /// <param name="collection">A collection of key/value pairs.</param>
    public ReadHeavyDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection)
    {
        _isComparerSet = false;
        _dictionary = collection.ToDictionary(x => x.Key, x => x.Value);
        _frozenDictionary = _dictionary.ToFrozenDictionary();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class with the provided comparer.
    /// The dictionary is empty.
    /// </summary>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavyDictionary(IEqualityComparer<TKey> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _dictionary = [with(comparer)];
        _frozenDictionary = _dictionary.ToFrozenDictionary(comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class from the provided dictionary.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    public ReadHeavyDictionary(IDictionary<TKey, TValue> dictionary)
    {
        _isComparerSet = false;
        _dictionary = dictionary.ToDictionary(x => x.Key, x => x.Value);
        _frozenDictionary = _dictionary.ToFrozenDictionary();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class with the specified key/value pairs and provided comparer.
    /// </summary>
    /// <param name="collection">A collection of key/value pairs.</param>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavyDictionary(IEnumerable<KeyValuePair<TKey, TValue>> collection, IEqualityComparer<TKey> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _dictionary = collection.ToDictionary(x => x.Key, x => x.Value, comparer);
        _frozenDictionary = _dictionary.ToFrozenDictionary(comparer);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadHeavyDictionary{TKey, TValue}"/> class from the provided dictionary and comparer.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="comparer">The comparer.</param>
    public ReadHeavyDictionary(IDictionary<TKey, TValue> dictionary, IEqualityComparer<TKey> comparer)
    {
        _isComparerSet = true;
        _comparer = comparer;
        _dictionary = dictionary.ToDictionary(x => x.Key, x => x.Value, comparer);
        _frozenDictionary = _dictionary.ToFrozenDictionary(comparer);
    }
    #endregion

#if NET9_0_OR_GREATER
    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.Capacity"/>
    /// </summary>
    public int Capacity
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _dictionary.Capacity;
    }
#endif

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.Comparer"/>
    /// </summary>
    public IEqualityComparer<TKey> Comparer
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Comparer;
    }

    #region PublicExtraMethods

    /// <summary>
    /// Adds multiple entries to the <see cref="ReadHeavyDictionary{TKey, TValue}"/> in a more optimal way than multiple <see cref="ReadHeavyDictionary{TKey, TValue}.Add(TKey, TValue)"/> calls.
    /// </summary>
    /// <param name="items">A key/value enumerable to add to the dictionary.</param>
    public void AddRange(IEnumerable<KeyValuePair<TKey, TValue>> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        lock (_lock)
        {
            if (items is ICollection<KeyValuePair<TKey, TValue>> coll)
            {
                var count = coll.Count;
                if (count == 0)
                {
                    return;
                }

                _dictionary.EnsureCapacity(_dictionary.Count + count);
            }
            else if (items is IReadOnlyCollection<KeyValuePair<TKey, TValue>> roColl)
            {
                var count = roColl.Count;
                if (count == 0)
                {
                    return;
                }

                _dictionary.EnsureCapacity(_dictionary.Count + count);
            }

            bool addedAny = false;
            foreach (var item in items)
            {
                addedAny = true;
                _dictionary.Add(item.Key, item.Value);
            }

            if (addedAny)
            {
                Freeze();
            }
        }
    }

    /// <summary>
    /// Removes the value with the specified key from the <see cref="ReadHeavyDictionary{TKey, TValue}"/>, and copies the element to the value parameter.
    /// </summary>
    /// <param name="key">The key of the item to remove.</param>
    /// <param name="value">The value of the removed parameter.</param>
    /// <returns>true if the item is succesfully found and removed; otherwise, false.</returns>
    public bool Remove(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        bool removed;
        lock (_lock)
        {
            removed = _dictionary.Remove(key, out value);
            if (removed)
            {
                Freeze();
            }
        }

        return removed;
    }

    /// <summary>
    /// Determines whether the <see cref="ReadHeavyDictionary{TKey, TValue}"/> contains a specific value.
    /// </summary>
    /// <param name="value">The value to locate in the <see cref="ReadHeavyDictionary{TKey, TValue}"/>. The value can be null for reference types.</param>
    /// <returns>true if the <see cref="ReadHeavyDictionary{TKey, TValue}"/> contains an element with the specified value; otherwise, false.</returns>
    public bool ContainsValue(TValue value)
    {
        var comparer = EqualityComparer<TValue>.Default;
        foreach (var v in _frozenDictionary.Values)
        {
            if (comparer.Equals(v, value))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.EnsureCapacity(int)" path="/summary"/>
    /// </summary>
    /// <param name="capacity"><inheritdoc cref="Dictionary{TKey, TValue}.EnsureCapacity(int)" path="/param[@name='capacity']/node()"/></param>
    /// <returns>The current capacity of the <see cref="ReadHeavyDictionary{TKey, TValue}"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The capacity is less than zero.</exception>
    public int EnsureCapacity(int capacity) => _dictionary.EnsureCapacity(capacity);

    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.TrimExcess()"/>
    /// </summary>
    public void TrimExcess() => _dictionary.TrimExcess();

    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.TrimExcess(int)" path="/summary"/>
    /// </summary>
    /// <param name="capacity"><inheritdoc cref="Dictionary{TKey, TValue}.TrimExcess(int)" path="/param[@name='capacity']/node()"/></param>
    public void TrimExcess(int capacity) => _dictionary.TrimExcess(capacity);

#if NET9_0_OR_GREATER
    /// <summary>
    /// Gets an instance of a type that may be used to perform operations on the current <see cref="ReadHeavyDictionary{TKey, TValue}"/> using a <typeparamref name="TAlternateKey"/> as a key instead of a <typeparamref name="TKey"/>.
    /// </summary>
    /// <typeparam name="TAlternateKey">The alternate type of a key for performing lookups.</typeparam>
    /// <param name="lookup">The created lookup instance when the method returns true, or a default instance that should not be used if the method returns false.</param>
    /// <returns>true if a lookup could be created; otherwise, false.</returns>
    /// <remarks>
    /// The dictionary must be using a comparer that implements <see cref="IAlternateEqualityComparer{TAlternateKey, TKey}"/> with
    /// <typeparamref name="TAlternateKey"/> and <typeparamref name="TKey"/>. If it doesn't, the method will return false.
    /// </remarks>
    public bool TryGetAlternateLookup<TAlternateKey>(
            out Dictionary<TKey, TValue>.AlternateLookup<TAlternateKey> lookup)
            where TAlternateKey : notnull, allows ref struct => _dictionary.TryGetAlternateLookup(out lookup);
#endif

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.GetValueRefOrNullRef(TKey)" path="/summary"/>
    /// </summary>
    /// <param name="key"><inheritdoc cref="FrozenDictionary{TKey, TValue}.GetValueRefOrNullRef(TKey)" path="/param[@name='key']/node()"/></param>
    /// <returns><inheritdoc cref="FrozenDictionary{TKey, TValue}.GetValueRefOrNullRef(TKey)" path="/returns/node()"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref readonly TValue GetValueRefOrNullRef(TKey key) => ref _frozenDictionary.GetValueRefOrNullRef(key);
    #endregion

    #region HelperMethods

    private void Freeze()
    {
        var frozen = (_isComparerSet)
            ? _dictionary.ToFrozenDictionary(_comparer)
            : _dictionary.ToFrozenDictionary();

        Volatile.Write(ref _frozenDictionary, frozen);
    }

    private static bool IsCompatibleKey(object key) => key == null ? throw new ArgumentNullException(nameof(key)) : key is TKey;
    #endregion

    #region ICollection<KeyValuePair<TKey, TValue>>

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.Count"/>
    /// </summary>
    public int Count
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Count;
    }

    bool ICollection<KeyValuePair<TKey, TValue>>.IsReadOnly => false;

    void ICollection<KeyValuePair<TKey, TValue>>.Add(KeyValuePair<TKey, TValue> item)
    {
        lock (_lock)
        {
            _dictionary.Add(item.Key, item.Value);
            Freeze();
        }
    }

    /// <summary>
    /// Removes all keys and values from the <see cref="ReadHeavyDictionary{TKey, TValue}"/>.
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _dictionary.Clear();
            Freeze();
        }
    }

    /// <summary>
    /// Determines whether a sequence contains a specified element by using the default equality comparer.
    /// </summary>
    /// <param name="item">The value to locate in the sequence.</param>
    /// <returns>true if the source sequence contains an element that has the specified value; otherwise, false.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Contains(KeyValuePair<TKey, TValue> item) => _frozenDictionary.Contains(item);

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.CopyTo(KeyValuePair{TKey, TValue}[], int)" path="/summary"/>
    /// </summary>
    /// <param name="array"><inheritdoc cref="FrozenDictionary{TKey, TValue}.CopyTo(KeyValuePair{TKey, TValue}[], int)" path="/param[@name='array']/node()"/></param>
    /// <param name="arrayIndex"><inheritdoc cref="FrozenDictionary{TKey, TValue}.CopyTo(KeyValuePair{TKey, TValue}[], int)" path="/param[@name='arrayIndex']/node()"/></param>
    public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex) => _frozenDictionary.CopyTo(array, arrayIndex);

    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.Remove(TKey)" path="/summary"/>
    /// </summary>
    /// <param name="key"><inheritdoc cref="Dictionary{TKey, TValue}.Remove(TKey)" path="/param[@name='key']/node()"/></param>
    /// <returns><inheritdoc cref="Dictionary{TKey, TValue}.Remove(TKey)" path="/returns/node()"/></returns>
    public bool Remove(TKey key)
    {
        lock (_lock)
        {
            if (_dictionary.Remove(key))
            {
                Freeze();
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Removes the element with the specified key from the <see cref="ReadHeavyDictionary{TKey, TValue}"/>.
    /// </summary>
    /// <param name="item">The key/value pair to remove.</param>
    /// <returns>true if the element is successfully removed; otherwise, false.</returns>
    bool ICollection<KeyValuePair<TKey, TValue>>.Remove(KeyValuePair<TKey, TValue> item) => Remove(item.Key);

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.GetEnumerator()" path="/summary"/>
    /// </summary>
    /// <returns><inheritdoc cref="FrozenDictionary{TKey, TValue}.GetEnumerator()" path="/returns/node()"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public IEnumerator<KeyValuePair<TKey, TValue>> GetEnumerator() => _frozenDictionary.GetEnumerator();

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    IEnumerator IEnumerable.GetEnumerator() => _frozenDictionary.GetEnumerator();
    #endregion

    #region IDictionary<TKey, TValue>

    /// <summary>
    /// <inheritdoc cref="Dictionary{TKey, TValue}.Add(TKey, TValue)"/>
    /// </summary>
    /// <param name="key">The key for the item to add.</param>
    /// <param name="value">The value for the item to add.</param>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    /// <exception cref="ArgumentException">The dictionary already contains the key.</exception>
    public void Add(TKey key, TValue value)
    {
        lock (_lock)
        {
            _dictionary.Add(key, value);
            Freeze();
        }
    }

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.ContainsKey(TKey)" path="/summary"/>
    /// </summary>
    /// <param name="key"><inheritdoc cref="FrozenDictionary{TKey, TValue}.ContainsKey(TKey)" path="/param[@name='key']/node()"/></param>
    /// <returns><inheritdoc cref="FrozenDictionary{TKey, TValue}.ContainsKey(TKey)" path="/returns/node()"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ContainsKey(TKey key) => _frozenDictionary.ContainsKey(key);

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.TryGetValue(TKey, out TValue)" path="/summary"/>
    /// </summary>
    /// <param name="key"><inheritdoc cref="FrozenDictionary{TKey, TValue}.TryGetValue(TKey, out TValue)" path="/param[@name='key']/node()"/></param>
    /// <param name="value"><inheritdoc cref="FrozenDictionary{TKey, TValue}.TryGetValue(TKey, out TValue)" path="/param[@name='value']/node()"/></param>
    /// <returns><inheritdoc cref="FrozenDictionary{TKey, TValue}.TryGetValue(TKey, out TValue)" path="/returns/node()"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value) => _frozenDictionary.TryGetValue(key, out value);
    #endregion

    #region IReadOnlyDictionary<TKey, TValue>

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.Keys"/>
    /// </summary>
    public ICollection<TKey> Keys
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Keys;
    }

    /// <summary>
    /// <inheritdoc cref="FrozenDictionary{TKey, TValue}.Values"/>
    /// </summary>
    public ICollection<TValue> Values
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Values;
    }

    IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Keys;
    }

    IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Values;
    }

    /// <summary>
    /// <inheritdoc path="/summary"/>
    /// </summary>
    /// <param name="key"><inheritdoc path="/param[@name='key']/node()"/></param>
    /// <returns><inheritdoc path="/returns/node()"/></returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public TValue this[TKey key]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            return _frozenDictionary[key];
        }

        set
        {
            ArgumentNullException.ThrowIfNull(key);

            lock (_lock)
            {
                if (_dictionary.TryGetValue(key, out var existing))
                {
                    if (EqualityComparer<TValue>.Default.Equals(existing, value))
                    {
                        return;
                    }

                    _dictionary[key] = value;
                }
                else
                {
                    _dictionary.Add(key, value);
                }

                Freeze();
            }
        }
    }
    #endregion

    #region ICollection
    bool ICollection.IsSynchronized => true;

    object ICollection.SyncRoot => this;

    void ICollection.CopyTo(Array array, int index) => ((IDictionary)_frozenDictionary).CopyTo(array, index);
    #endregion

    #region IDictionary
    bool IDictionary.IsFixedSize => false;

    bool IDictionary.IsReadOnly => false;

    ICollection IDictionary.Keys
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Keys;
    }

    ICollection IDictionary.Values
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _frozenDictionary.Values;
    }

    object? IDictionary.this[object key]
    {
        get
        {
            if (IsCompatibleKey(key))
            {
                return _frozenDictionary.TryGetValue((TKey)key, out var value) ? value : null;
            }

            return null;
        }

        set
        {
            ArgumentNullException.ThrowIfNull(key);
            if (value == null && typeof(TValue).IsValueType && Nullable.GetUnderlyingType(typeof(TValue)) == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            try
            {
                TKey tempKey = (TKey)key;
                try
                {
                    this[tempKey] = (TValue)value!;
                }
                catch (InvalidCastException)
                {
                    throw new ArgumentException(value!.ToString(), typeof(TValue).FullName);
                }
            }
            catch (InvalidCastException)
            {
                throw new ArgumentException(key.ToString(), typeof(TKey).FullName);
            }
        }
    }

    void IDictionary.Add(object key, object? value)
    {
        ArgumentNullException.ThrowIfNull(key);

        try
        {
            TKey tempKey = (TKey)key;
            try
            {
                this[tempKey] = (TValue)value!;
            }
            catch (InvalidCastException)
            {
                throw new ArgumentException(value!.ToString(), typeof(TValue).FullName);
            }
        }
        catch (InvalidCastException)
        {
            throw new ArgumentException(key.ToString(), typeof(TKey).FullName);
        }
    }

    bool IDictionary.Contains(object key)
    {
        if (IsCompatibleKey(key))
        {
            return ContainsKey((TKey)key);
        }

        return false;
    }

    IDictionaryEnumerator IDictionary.GetEnumerator() => ((IDictionary)_frozenDictionary).GetEnumerator();

    void IDictionary.Remove(object key)
    {
        if (IsCompatibleKey(key))
        {
            Remove((TKey)key);
        }
    }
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
    public void GetObjectData(SerializationInfo info, StreamingContext context) => _dictionary.GetObjectData(info, context);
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
            _dictionary.OnDeserialization(sender);
            Freeze();
        }
    }
    #endregion
}
