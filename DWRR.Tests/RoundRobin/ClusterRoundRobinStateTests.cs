using DWRR.RoundRobin;
using Xunit;
using Yarp.ReverseProxy.Model;

namespace DWRR.Tests.RoundRobin;

public class ClusterRoundRobinStateTests
{
    private static DestinationState CreateDestinationState(string id)
    {
        // DestinationState is a sealed class, so we need to create it via reflection
        var constructor = typeof(DestinationState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [typeof(string)],
            null);
        
        if (constructor != null)
        {
            return (DestinationState)constructor.Invoke(new object[] { id });
        }
        
        return (DestinationState)Activator.CreateInstance(typeof(DestinationState), 
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [id], 
            null)!;
    }

    [Fact]
    public void Constructor_WithEmptyDestinations_InitializesWithNullSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>();
        var weights = new Dictionary<string, float>();

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.Counter);
        Assert.Null(state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithNoWeights_CreatesUnweightedSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2"),
            CreateDestinationState("dest3")
        };
        var weights = new Dictionary<string, float>();

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(3, state.WeightedSequence.Count);
        Assert.Equal([0, 1, 2], state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithEqualWeights_CreatesBalancedSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 2.0f },
            { "dest2", 2.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence
);
        Assert.Equal(4, state.WeightedSequence.Count);
        Assert.Equal([0, 0, 1, 1], state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithDifferentWeights_CreatesWeightedSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 3.0f },
            { "dest2", 1.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(4, state.WeightedSequence.Count);
        Assert.Equal([0, 0, 0, 1], state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithComplexWeights_CreatesCorrectSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("a"),
            CreateDestinationState("b"),
            CreateDestinationState("c")
        };
        var weights = new Dictionary<string, float>
        {
            { "a", 5.0f },
            { "b", 2.0f },
            { "c", 3.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(10, state.WeightedSequence.Count);

        // Count occurrences
        var occurrences = state.WeightedSequence
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(5, occurrences[0]); // 'a' appears 5 times
        Assert.Equal(2, occurrences[1]); // 'b' appears 2 times
        Assert.Equal(3, occurrences[2]); // 'c' appears 3 times
    }

    [Fact]
    public void Constructor_WithFloatWeights_RoundsToNearestInteger()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 2.4f },  // rounds to 2
            { "dest2", 2.6f }   // rounds to 3
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(5, state.WeightedSequence.Count);

        var occurrences = state.WeightedSequence
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());
        
        Assert.Equal(2, occurrences[0]);
        Assert.Equal(3, occurrences[1]);
    }

    [Fact]
    public void Constructor_WithZeroWeight_ExcludesDestination()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2"),
            CreateDestinationState("dest3")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 3.0f },
            { "dest2", 0.0f },
            { "dest3", 2.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(5, state.WeightedSequence.Count);

        // dest2 (index 1) should not appear
        Assert.DoesNotContain(1, state.WeightedSequence);
        Assert.Contains(0, state.WeightedSequence);
        Assert.Contains(2, state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithNegativeWeightRounded_ExcludesDestination()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 3.0f },
            { "dest2", -1.0f }  // negative weight, rounds to -1, excluded
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(3, state.WeightedSequence.Count);
        Assert.All(state.WeightedSequence, index => Assert.Equal(0, index));
    }

    [Fact]
    public void Constructor_WithPartialWeights_FallsBackToUnweightedForMissing()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2"),
            CreateDestinationState("dest3")
        };

        var weights = new Dictionary<string, float>
        {
            {
                "dest1", 2.0f 
            }
            // dest2 and dest3 have no weights
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        // Only dest1 has weight, so sequence should only contain index 0
        Assert.Equal(2, state.WeightedSequence.Count);
        Assert.All(state.WeightedSequence, index => Assert.Equal(0, index));
    }

    [Fact]
    public void Constructor_WithAllZeroWeights_FallsBackToUnweighted()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2"),
            CreateDestinationState("dest3")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 0.0f },
            { "dest2", 0.0f },
            { "dest3", 0.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(3, state.WeightedSequence.Count);
        Assert.Equal([0, 1, 2], state.WeightedSequence);
    }

    [Fact]
    public void Constructor_WithSingleDestinationAndWeight_CreatesCorrectSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 5.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(5, state.WeightedSequence.Count);
        Assert.All(state.WeightedSequence, index => Assert.Equal(0, index));
    }


    [Fact]
    public void Constructor_WithSingleDestinationNoWeight_CreatesUnweightedSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1")
        };
        var weights = new Dictionary<string, float>();

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Single(state.WeightedSequence);
        Assert.Equal(0, state.WeightedSequence[0]);
    }

    [Fact]
    public void Constructor_WithLargeWeights_CreatesLargeSequence()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1"),
            CreateDestinationState("dest2")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 100.0f },
            { "dest2", 50.0f }
        };

        // Act
        var state = new ClusterRoundRobinState(destinations, weights);

        // Assert
        Assert.NotNull(state.WeightedSequence);
        Assert.Equal(150, state.WeightedSequence.Count);
        
        var occurrences = state.WeightedSequence
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());
        
        Assert.Equal(100, occurrences[0]);
        Assert.Equal(50, occurrences[1]);
    }

    [Fact]
    public void Counter_CanBeUsedToTrackRequests()
    {
        // Arrange
        var destinations = new List<DestinationState>
        {
            CreateDestinationState("dest1")
        };
        var weights = new Dictionary<string, float>
        {
            { "dest1", 1.0f }
        };
        var state = new ClusterRoundRobinState(destinations, weights);

        // Act
        state.Counter.Increment();
        state.Counter.Increment();
        state.Counter.Increment();

        // Assert
        Assert.Equal(3, state.Counter.Value);
    }

}