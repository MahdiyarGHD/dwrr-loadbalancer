using DWRR.Utilities;
using Xunit;

namespace DWRR.Tests.Utilities;

public class AtomicCounterTests
{
    [Fact]
    public void Increment_IncreasesValueByOne()
    {
        // Arrange
        var counter = new AtomicCounter();

        // Act
        var result = counter.Increment();

        // Assert
        Assert.Equal(1, result);
        Assert.Equal(1, counter.Value);
    }

    [Fact]
    public void Increment_ReturnsIncrementedValue()
    {
        // Arrange
        var counter = new AtomicCounter
        {
            Value = 10
        };

        // Act
        var result = counter.Increment();

        // Assert
        Assert.Equal(11, result);
        Assert.Equal(11, counter.Value);
    }

    [Fact]
    public void Increment_MultipleTimesIncreasesCorrectly()
    {
        // Arrange
        var counter = new AtomicCounter();

        // Act
        counter.Increment();
        counter.Increment();
        counter.Increment();

        // Assert
        Assert.Equal(3, counter.Value);
    }

    [Fact]
    public void Decrement_CanGoNegative()
    {
        // Arrange
        var counter = new AtomicCounter();
        counter.Value = 0;

        // Act
        counter.Decrement();

        // Assert
        Assert.Equal(-1, counter.Value);
    }

    [Fact]
    public async Task ConcurrentIncrements_AreThreadSafe()
    {
        // Arrange
        var counter = new AtomicCounter();
        var tasks = new List<Task>();
        const int threadCount = 10;
        const int incrementsPerThread = 1000;

        // Act
        for (int i = 0; i < threadCount; i++)
        {
            tasks.Add(Task.Run(() =>
            {
                for (int j = 0; j < incrementsPerThread; j++)
                {
                    counter.Increment();
                }
            }));
        }

        await Task.WhenAll(tasks.ToArray());

        // Assert
        Assert.Equal(threadCount * incrementsPerThread, counter.Value);
    }

    [Fact]
    public async Task ConcurrentDecrements_AreThreadSafe()
    {
        // Arrange
        var counter = new AtomicCounter();
        counter.Value = 10000;
        var tasks = new List<Task>();
        const int threadCount = 10;
        const int decrementsPerThread = 100;

        // Act
        for (int i = 0; i < threadCount; i++)
        {
            tasks.Add(Task.Run(() =>
            {
                for (int j = 0; j < decrementsPerThread; j++)
                {
                    counter.Decrement();
                }
            }));
        }

        await Task.WhenAll(tasks.ToArray());

        // Assert
        Assert.Equal(10000 - (threadCount * decrementsPerThread), counter.Value);
    }
}