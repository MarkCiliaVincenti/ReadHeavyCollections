// Copyright (c) All contributors. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using BenchmarkDotNet.Attributes;
using ReadHeavyCollections;

namespace Benchmarks;

[MemoryDiagnoser]
public class SynchronousRemove
{
    [Params(10, 100, 1000, 10000, 100000)]
#pragma warning disable SA1401 // Fields should be private
#pragma warning disable IDE1006 // Naming rule violation: Missing prefix: '_'
    public int Size;
#pragma warning restore IDE1006 // Naming rule violation: Missing prefix: '_'
#pragma warning restore SA1401 // Fields should be private

    private Dictionary<int, int> _dictionary;
    private ConcurrentDictionary<int, int> _concurrentDictionary;
    private ReadHeavyDictionary<int, int> _readHeavyDictionary;

    [GlobalSetup]
    public void Setup()
    {
        var uniqueKeys = new HashSet<int>(Size);
        for (var i = 0; i < Size - 1; i++)
        {
            int key;
            do
            {
                key = Random.Shared.Next();
            } while (uniqueKeys.Contains(key));

            uniqueKeys.Add(key);
        }

        _dictionary = uniqueKeys.Select((key, idx) => (key, idx)).ToDictionary(e => e.key, e => e.idx);
        _concurrentDictionary = new(_dictionary);
        _readHeavyDictionary = [with(_dictionary)];
    }

    [IterationSetup]
    public void Cleanup()
    {
        _dictionary[-1] = -1;
        _concurrentDictionary[-1] = -1;
        _readHeavyDictionary[-1] = -1;
    }

    [Benchmark]
    public void Dictionary()
    {
        _dictionary.Remove(-1);
    }

    [Benchmark]
    public void ConcurrentDictionary()
    {
        _concurrentDictionary.Remove(-1, out _);
    }

    [Benchmark(Baseline = true)]
    public void ReadHeavyDictionary()
    {
        _readHeavyDictionary.Remove(-1);
    }
}
