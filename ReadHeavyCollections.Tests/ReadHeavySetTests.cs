// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Runtime.Serialization;
using FluentAssertions;
using Xunit;

namespace ReadHeavyCollections.Tests;

public class ReadHeavySetTests
{
    [Fact]
    public void Add_ShouldReturnTrue_WhenNewItemAdded()
    {
        var set = new ReadHeavySet<int>();
        var added = set.Add(42);
        added.Should().BeTrue();
        set.Count.Should().Be(1);
    }

    [Fact]
    public void Add_ShouldReturnFalse_WhenItemExists()
    {
        var set = new ReadHeavySet<string>
        {
            "hello"
        };
        set.Add("hello").Should().BeFalse();
    }

    [Fact]
    public void Remove_ShouldReturnTrue_IfItemExisted()
    {
        var set = new ReadHeavySet<int> { 10 };
        set.Remove(10).Should().BeTrue();
        set.Count.Should().Be(0);
    }

    [Fact]
    public void Clear_ShouldEmptyTheSet()
    {
        var set = new ReadHeavySet<int> { 1, 2, 3 };
        set.Clear();
        set.Count.Should().Be(0);
    }

    [Fact]
    public void Contains_ShouldReturnExpectedResult()
    {
        var set = new ReadHeavySet<string> { "a", "b" };
        set.Contains("a").Should().BeTrue();
        set.Contains("z").Should().BeFalse();
    }

    [Fact]
    public void Enumerator_ShouldIterateOverSnapshot()
    {
        var set = new ReadHeavySet<int>();
        for (int i = 0; i < 5; i++)
        {
            set.Add(i);
        }

        var snapshot = set.ToList();
        snapshot.Should().BeEquivalentTo([0, 1, 2, 3, 4]);
    }

    [Fact]
    public void Set_ShouldSupport_CustomComparer()
    {
        var set = new ReadHeavySet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HELLO"
        };
        set.Contains("hello").Should().BeTrue();
    }

    [Fact]
    public void ConcurrentReads_ShouldBeThreadSafe()
    {
        var set = new ReadHeavySet<int>(Enumerable.Range(1, 1000));
        Parallel.For(1, 1000, i => set.Contains(i).Should().BeTrue());
    }

    [Fact]
    public void AddRange_ShouldAddMultipleItems()
    {
        var set = new ReadHeavySet<int>();
        set.AddRange([1, 2, 3]);
        set.Count.Should().Be(3);
        set.Contains(2).Should().BeTrue();
    }

    [Fact]
    public void Set_ExceptWith_ShouldRemoveItems()
    {
        var set = new ReadHeavySet<int>([1, 2, 3, 4]);
        set.ExceptWith([2, 3]);
        set.Should().BeEquivalentTo([1, 4]);
    }

    [Fact]
    public void Set_IntersectWith_ShouldRetainCommonItems()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.IntersectWith([2, 3, 4]);
        set.Should().BeEquivalentTo([2, 3]);
    }

    [Fact]
    public void Set_UnionWith_ShouldAddAllItems()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        set.UnionWith([2, 3, 4]);
        set.Should().BeEquivalentTo([1, 2, 3, 4]);
    }

    [Fact]
    public void Set_SymmetricExceptWith_ShouldWork()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.SymmetricExceptWith([2, 3, 4]);
        set.Should().BeEquivalentTo([1, 4]);
    }

    [Fact]
    public void Set_CopyTo_ShouldCopyItems()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        var array = new int[2];
        set.CopyTo(array, 0);
        array.Should().BeEquivalentTo([1, 2]);
    }

    [Fact]
    public void Create_WithReadOnlySpan_ShouldReturnSetWithValues()
    {
        var span = new ReadOnlySpan<int>([1, 2, 3]);
        var set = ReadHeavySet.Create(span);
        set.Should().BeEquivalentTo([1, 2, 3]);
    }

    [Fact]
    public void Create_WithReadOnlySpanAndComparer_ShouldReturnSetWithComparer()
    {
        var span = new ReadOnlySpan<string>(["A", "b"]);
        var set = ReadHeavySet.Create(StringComparer.OrdinalIgnoreCase, span);
        set.Contains("a").Should().BeTrue();
        set.Contains("B").Should().BeTrue();
    }

    [Fact]
    public void ToReadHeavySet_WithEnumerable_ShouldReturnSet()
    {
        List<int> source = [1, 2, 3];
        var set = source.ToReadHeavySet();
        set.Should().BeEquivalentTo(source);
    }

    [Fact]
    public void ToReadHeavySet_WithEnumerableAndComparer_ShouldReturnSetWithComparer()
    {
        List<string> source = ["A", "b"];
        var set = source.ToReadHeavySet(StringComparer.OrdinalIgnoreCase);
        set.Contains("a").Should().BeTrue();
        set.Contains("B").Should().BeTrue();
    }

    [Fact]
    public void Constructor_WithISet_ShouldCopyElements()
    {
        HashSet<int> baseSet = [1, 2, 3];
        var set = new ReadHeavySet<int>(baseSet);
        set.Should().BeEquivalentTo(baseSet);
    }

    [Fact]
    public void Constructor_WithISetAndComparer_ShouldCopyElementsAndUseComparer()
    {
        HashSet<string> baseSet = ["A", "b"];
        var set = new ReadHeavySet<string>(baseSet, StringComparer.OrdinalIgnoreCase);
        set.Contains("a").Should().BeTrue();
        set.Contains("B").Should().BeTrue();
    }

    [Fact]
    public void ICollectionT_IsReadOnly_ShouldBeFalse()
    {
        ICollection<int> set = new ReadHeavySet<int>();
        set.IsReadOnly.Should().BeFalse();
    }

    [Fact]
    public void ICollectionT_Add_ShouldAddItem()
    {
        ICollection<int> set = new ReadHeavySet<int>();
        set.Add(123);
        set.Should().Contain(123);
    }

    [Fact]
    public void GetEnumerator_ShouldReturnEnumerator()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        var enumerator = set.GetEnumerator();
        var items = new List<int>();
        while (enumerator.MoveNext())
        {
            items.Add(enumerator.Current);
        }

        items.Should().BeEquivalentTo([1, 2]);
    }

    [Fact]
    public void ISetT_Add_ShouldReturnTrueIfAdded()
    {
        ISet<int> set = new ReadHeavySet<int>();
        set.Add(77).Should().BeTrue();
        set.Add(77).Should().BeFalse();
    }

    [Fact]
    public void IsProperSubsetOf_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        set.IsProperSubsetOf([1, 2, 3]).Should().BeTrue();
        set.IsProperSubsetOf([1, 2]).Should().BeFalse();
    }

    [Fact]
    public void IsProperSupersetOf_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.IsProperSupersetOf([1, 2]).Should().BeTrue();
        set.IsProperSupersetOf([1, 2, 3]).Should().BeFalse();
    }

    [Fact]
    public void IsSubsetOf_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        set.IsSubsetOf([1, 2, 3]).Should().BeTrue();
        set.IsSubsetOf([1, 2]).Should().BeTrue();
        set.IsSubsetOf([2, 3]).Should().BeFalse();
    }

    [Fact]
    public void IsSupersetOf_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.IsSupersetOf([1, 2]).Should().BeTrue();
        set.IsSupersetOf([1, 2, 3]).Should().BeTrue();
        set.IsSupersetOf([4]).Should().BeFalse();
    }

    [Fact]
    public void Overlaps_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.Overlaps([2, 99]).Should().BeTrue();
        set.Overlaps([99, 100]).Should().BeFalse();
    }

    [Fact]
    public void SetEquals_ShouldReturnExpected()
    {
        var set = new ReadHeavySet<int>([1, 2, 3]);
        set.SetEquals([3, 2, 1]).Should().BeTrue();
        set.SetEquals([1, 2]).Should().BeFalse();
    }

    [Fact]
    public void ICollection_IsSynchronized_ShouldBeTrue()
    {
        System.Collections.ICollection set = new ReadHeavySet<int>();
        set.IsSynchronized.Should().BeTrue();
    }

    [Fact]
    public void ICollection_SyncRoot_ShouldReturnThis()
    {
        var set = new ReadHeavySet<int>();
        ((System.Collections.ICollection)set).SyncRoot.Should().BeSameAs(set);
    }

    [Fact]
    public void ICollection_CopyTo_ShouldCopyItems()
    {
#pragma warning disable CA1859 // Use concrete types when possible for improved performance
        ICollection<int> set = new ReadHeavySet<int>([1, 2]);
#pragma warning restore CA1859 // Use concrete types when possible for improved performance
        var array = new int[2];
        set.CopyTo(array, 0);
        array.Should().BeEquivalentTo([1, 2]);
    }

    [Fact]
    public void OnDeserialization_ShouldNotThrow()
    {
        var set = new ReadHeavySet<int>([1, 2]);
        set.OnDeserialization(null);
        set.Should().Contain(1);
        set.Should().Contain(2);
    }

    [Fact]
    public void GetObjectData_ShouldSerializeElementsAndComparer()
    {
        var set = new ReadHeavySet<string>(StringComparer.OrdinalIgnoreCase) { "a" };
#pragma warning disable SYSLIB0050 // Test the legacy serialization contract.
        var info = new SerializationInfo(set.GetType(), new FormatterConverter());
#pragma warning restore SYSLIB0050
#pragma warning disable SYSLIB0051 // Test the legacy serialization contract.
        set.GetObjectData(info, default);
#pragma warning restore SYSLIB0051

        var elements = (string[])info.GetValue("Elements", typeof(string[]))!;
        elements.Should().Equal("a");
        var comparer = (IEqualityComparer<string>)info.GetValue("Comparer", typeof(IEqualityComparer<string>))!;
        comparer.Equals("a", "A").Should().BeTrue();
    }

    [Fact]
    public void ICollection_CopyTo_Array_ShouldCopyItems()
    {
        System.Collections.ICollection set = new ReadHeavySet<int>([1, 2]);
        var array = new object[2];
        set.CopyTo(array, 0);

        array.Should().Contain(1);
        array.Should().Contain(2);
        array.Should().HaveCount(2);
    }

    [Fact]
    public void AddRange_On_ReadOnlyCollection_Should_Work_Correctly()
    {
        var set = new ReadHeavySet<int>();
        var readOnlyCollection = new MyReadOnlyCollection<int>(
        [
            1, 2
        ]);

        set.AddRange(readOnlyCollection);
        set.Count.Should().Be(2);
    }

    [Fact]
    public void AddRange_On_Empty_ReadOnlyCollection_Should_Work_Correctly()
    {
        var set = new ReadHeavySet<int>();
        var readOnlyCollection = new MyReadOnlyCollection<int>([]);
        set.AddRange(readOnlyCollection);
        set.Count.Should().Be(0);
    }

    [Fact]
    public void AddRange_On_Empty_Collection_Should_Work_Correctly()
    {
        var set = new ReadHeavySet<int>();
        var collection = Array.Empty<int>();
        set.AddRange(collection);
        set.Count.Should().Be(0);
    }

    private class MyReadOnlyCollection<T>(IEnumerable<T> items) : IReadOnlyCollection<T>
    {
        private readonly List<T> _items = [.. items];

        public int Count => _items.Count;

        public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
