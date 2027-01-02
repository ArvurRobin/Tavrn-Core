using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;

namespace Tavrn.Hosting.Memory;

/// <summary>Gives memory back to the system once a rush is over.</summary>
/// <remarks>
/// .NET and the system library keep memory that they needed once, in case it is needed again. On a small machine that
/// runs other programs too, one evening with many visitors would otherwise cost memory until the next restart.
/// Cleaning up everything takes a moment in which the program stands still, so it waits until hardly anything happens.
/// </remarks>
public sealed partial class MemoryRelease : BackgroundService
{
    /// <summary>How often it looks.</summary>
    internal static readonly TimeSpan Pause = TimeSpan.FromSeconds(10);

    // One per cent of one processor core.
    private static readonly TimeSpan s_quiet = Pause / 100;

    // .NET cleans up small amounts all the time. Only after this many is there something worth giving back.
    private const int FewestCollections = 20;

    private readonly TimeProvider _time;
    private TimeSpan _usedBefore = Environment.CpuUsage.TotalTime;
    private int _collectionsBefore;

    /// <summary>Starts with the program and runs until it ends.</summary>
    public MemoryRelease(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>Tells whether a rush has just ended.</summary>
    /// <param name="processorTime">How long the program has worked since the last look.</param>
    /// <param name="collections">How often .NET has cleaned up since memory was last given back.</param>
    internal static bool IsDue(TimeSpan processorTime, int collections)
    {
        return processorTime <= s_quiet && collections >= FewestCollections;
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Pause, _time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            TimeSpan used = Environment.CpuUsage.TotalTime;
            if (IsDue(used - _usedBefore, GC.CollectionCount(0) - _collectionsBefore))
            {
                Release();
                _collectionsBefore = GC.CollectionCount(0);
            }

            _usedBefore = Environment.CpuUsage.TotalTime;
        }
    }

    /// <summary>Cleans up everything and gives back what is free.</summary>
    internal static void Release()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        if (OperatingSystem.IsLinux())
        {
            try
            {
                // What encryption and SQLite have used is not managed by .NET.
                _ = TrimSystemMemory(0);
            }
            catch (Exception error) when (error is EntryPointNotFoundException or DllNotFoundException)
            {
                // Some Linux systems have another system library, which gives memory back by itself.
            }
        }
    }

    [LibraryImport("libc", EntryPoint = "malloc_trim")]
    private static partial int TrimSystemMemory(nuint keep);
}
