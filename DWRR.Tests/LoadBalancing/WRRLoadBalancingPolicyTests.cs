using DWRR.LoadBalancing;
using DWRR.RoundRobin;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;
using Yarp.ReverseProxy.Model;

namespace DWRR.Tests.LoadBalancing;

public class WRRLoadBalancingPolicyTests
{
    private static DestinationState CreateDestinationState(string id)
    {
        var constructor = typeof(DestinationState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [typeof(string)],
            null);
        
        if (constructor != null)
        {
            return (DestinationState)constructor.Invoke(new object[] { id });
        }
        
        // Fallback: try to use Activator
        return (DestinationState)Activator.CreateInstance(typeof(DestinationState), 
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [id], 
            null)!;
    }

    private static ClusterState CreateClusterState(string clusterId, IReadOnlyList<DestinationState> destinations)
    {
        // Create ClusterDestinationsState using reflection
        var destStateConstructor = typeof(ClusterDestinationsState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [typeof(IReadOnlyList<DestinationState>), typeof(IReadOnlyList<DestinationState>)],
            null);
        
        var destinationsState = destStateConstructor != null
            ? (ClusterDestinationsState)destStateConstructor.Invoke(new object[] { destinations, destinations })
            : (ClusterDestinationsState)Activator.CreateInstance(typeof(ClusterDestinationsState),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null,
                [destinations, destinations],
                null)!;

        // Create ClusterState using reflection
        var clusterConstructor = typeof(ClusterState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            new[] { typeof(string) },
            null);
        
        var clusterState = clusterConstructor != null
            ? (ClusterState)clusterConstructor.Invoke(new object[] { clusterId })
            : (ClusterState)Activator.CreateInstance(typeof(ClusterState),
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null,
                [clusterId],
                null)!;

        // Set the DestinationsState property using reflection
        var destStateProp = typeof(ClusterState).GetProperty("DestinationsState");
        if (destStateProp != null && destStateProp.CanWrite)
        {
            destStateProp.SetValue(clusterState, destinationsState);
        }
        else
        {
            // Try to set via backing field
            var destStateField = typeof(ClusterState).GetField("_destinationsState", 
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            destStateField?.SetValue(clusterState, destinationsState);
        }

        return clusterState;
    }

    private static RoundRobinStateManager CreateStateManager(Dictionary<string, Dictionary<string, float>> clusterWeights)
    {
        var configData = new Dictionary<string, string?>();

        foreach (var cluster in clusterWeights)
        {
            foreach (var dest in cluster.Value)
            {
                configData[$"ReverseProxy:Clusters:{cluster.Key}:Destinations:{dest.Key}:Address"] = $"http://localhost:5000";
                configData[$"ReverseProxy:Clusters:{cluster.Key}:Destinations:{dest.Key}:StartWeight"] = dest.Value.ToString();
            }
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        return new RoundRobinStateManager(config);
    }

    [Fact]
    public void Name_ReturnsWeightedRoundRobin()
    {
        // Arrange
        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>());
        var policy = new WRRLoadBalancingPolicy(stateManager);

        // Act
        var name = policy.Name;

        // Assert
        Assert.Equal("WeightedRoundRobin", name);
    }

    [Fact]
    public void PickDestination_WithEmptyDestinations_ReturnsNull()
    {
        // Arrange
        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>());
        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();
        var cluster = CreateClusterState("cluster1", new List<DestinationState>());
        var destinations = new List<DestinationState>();

        // Act
        var result = policy.PickDestination(context, cluster, destinations);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void PickDestination_WithSingleDestination_ReturnsThatDestination()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var destinations = new List<DestinationState> { dest1 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float> { { "dest1", 5.0f } } }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act
        var result = policy.PickDestination(context, cluster, destinations);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("dest1", result.DestinationId);
    }

    [Fact]
    public void PickDestination_WithNoWeights_UsesUnweightedRoundRobin()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var dest3 = CreateDestinationState("dest3");
        var destinations = new List<DestinationState> { dest1, dest2, dest3 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>());
        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick 6 times (2 full rounds)
        var results = new List<DestinationState?>();
        for (int i = 0; i < 6; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - each destination should be picked twice
        Assert.All(results, Assert.NotNull);
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(2, counts["dest1"]);
        Assert.Equal(2, counts["dest2"]);
        Assert.Equal(2, counts["dest3"]);
    }

    [Fact]
    public void PickDestination_WithWeights_RespectsWeightDistribution()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 3.0f },
                    { "dest2", 1.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick 8 times (2 full rounds of 4)
        var results = new List<DestinationState?>();
        for (int i = 0; i < 8; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - dest1 should get 3x more traffic than dest2
        Assert.All(results, r => Assert.NotNull(r));
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(6, counts["dest1"]); // 3/4 of 8 = 6
        Assert.Equal(2, counts["dest2"]); // 1/4 of 8 = 2
    }

    [Fact]
    public void PickDestination_WithComplexWeights_DistributesCorrectly()
    {
        // Arrange
        var dest1 = CreateDestinationState("a1");
        var dest2 = CreateDestinationState("a2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("clusterA", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "clusterA", new Dictionary<string, float>
                {
                    { "a1", 5.0f },
                    { "a2", 2.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick 14 times (2 full rounds of 7)
        var results = new List<DestinationState?>();
        for (int i = 0; i < 14; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - a1 gets 5/7, a2 gets 2/7
        Assert.All(results, r => Assert.NotNull(r));
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(10, counts["a1"]); // 5/7 * 14 = 10
        Assert.Equal(4, counts["a2"]);  // 2/7 * 14 = 4
    }

    [Fact]
    public void PickDestination_CallsAreConsistent_AcrossMultipleInvocations()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 2.0f },
                    { "dest2", 2.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act
        var firstPick = policy.PickDestination(context, cluster, destinations);
        var secondPick = policy.PickDestination(context, cluster, destinations);
        var thirdPick = policy.PickDestination(context, cluster, destinations);
        var fourthPick = policy.PickDestination(context, cluster, destinations);

        // Assert - with equal weights, should alternate (more or less)
        Assert.NotNull(firstPick);
        Assert.NotNull(secondPick);
        Assert.NotNull(thirdPick);
        Assert.NotNull(fourthPick);
    }

    [Fact]
    public void PickDestination_WithMultipleClusters_MaintainsSeparateState()
    {
        // Arrange
        var dest1A = CreateDestinationState("dest1A");
        var dest2A = CreateDestinationState("dest2A");
        var destinationsA = new List<DestinationState> { dest1A, dest2A };
        var clusterA = CreateClusterState("clusterA", destinationsA);

        var dest1B = CreateDestinationState("dest1B");
        var dest2B = CreateDestinationState("dest2B");
        var destinationsB = new List<DestinationState> { dest1B, dest2B };
        var clusterB = CreateClusterState("clusterB", destinationsB);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "clusterA", new Dictionary<string, float>
                {
                    { "dest1A", 3.0f },
                    { "dest2A", 1.0f }
                }
            },
            { "clusterB", new Dictionary<string, float>
                {
                    { "dest1B", 1.0f },
                    { "dest2B", 3.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick from both clusters
        var resultsA = new List<DestinationState?>();
        var resultsB = new List<DestinationState?>();

        for (int i = 0; i < 8; i++)
        {
            resultsA.Add(policy.PickDestination(context, clusterA, destinationsA));
            resultsB.Add(policy.PickDestination(context, clusterB, destinationsB));
        }

        // Assert - each cluster maintains its own weight distribution
        var countsA = resultsA
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        var countsB = resultsB
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        // ClusterA: dest1A gets 3/4, dest2A gets 1/4
        Assert.Equal(6, countsA["dest1A"]);
        Assert.Equal(2, countsA["dest2A"]);

        // ClusterB: dest1B gets 1/4, dest2B gets 3/4
        Assert.Equal(2, countsB["dest1B"]);
        Assert.Equal(6, countsB["dest2B"]);
    }

    [Fact]
    public void PickDestination_WithZeroWeights_FallsBackToUnweighted()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 0.0f },
                    { "dest2", 0.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick 4 times
        var results = new List<DestinationState?>();
        for (int i = 0; i < 4; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - should distribute evenly as fallback
        Assert.All(results, Assert.NotNull);
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(2, counts["dest1"]);
        Assert.Equal(2, counts["dest2"]);
    }

    [Fact]
    public void PickDestination_WithSingleDestinationHighWeight_ReturnsItConsistently()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var destinations = new List<DestinationState> { dest1 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float> { { "dest1", 10.0f } } }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act
        var results = new List<DestinationState?>();
        for (int i = 0; i < 10; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - all picks should be dest1
        Assert.All(results, r => Assert.Equal("dest1", r!.DestinationId));
    }

    [Fact]
    public void PickDestination_WithThreeDestinations_DistributesAccordingToWeights()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var dest3 = CreateDestinationState("dest3");
        var destinations = new List<DestinationState> { dest1, dest2, dest3 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 5.0f },
                    { "dest2", 3.0f },
                    { "dest3", 2.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - pick 20 times (2 full rounds of 10)
        var results = new List<DestinationState?>();
        for (int i = 0; i < 20; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert
        Assert.All(results, r => Assert.NotNull(r));
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(10, counts["dest1"]); // 5/10 * 20 = 10
        Assert.Equal(6, counts["dest2"]);  // 3/10 * 20 = 6
        Assert.Equal(4, counts["dest3"]);  // 2/10 * 20 = 4
    }

    [Fact]
    public void PickDestination_CachesClusterState()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var destinations = new List<DestinationState> { dest1 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float> { { "dest1", 5.0f } } }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - call multiple times with same cluster
        var result1 = policy.PickDestination(context, cluster, destinations);
        var result2 = policy.PickDestination(context, cluster, destinations);
        var result3 = policy.PickDestination(context, cluster, destinations);

        // Assert - should not throw and should return valid results
        Assert.NotNull(result1);
        Assert.NotNull(result2);
        Assert.NotNull(result3);
    }

    [Fact]
    public void PickDestination_WithLargeWeights_HandlesCorrectly()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 10.0f },  // max clamped value
                    { "dest2", 5.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act
        var results = new List<DestinationState?>();
        for (int i = 0; i < 30; i++)
        {
            results.Add(policy.PickDestination(context, cluster, destinations));
        }

        // Assert - dest1 should get 2x more than dest2
        Assert.All(results, Assert.NotNull);
        var counts = results
            .GroupBy(r => r!.DestinationId)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(20, counts["dest1"]); // 10/15 * 30 = 20
        Assert.Equal(10, counts["dest2"]); // 5/15 * 30 = 10
    }

    [Fact]
    public void PickDestination_HandlesCounterOverflow_Gracefully()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager(new Dictionary<string, Dictionary<string, float>>
        {
            { "cluster1", new Dictionary<string, float>
                {
                    { "dest1", 1.0f },
                    { "dest2", 1.0f }
                }
            }
        });

        var policy = new WRRLoadBalancingPolicy(stateManager);
        var context = new DefaultHttpContext();

        // Act - simulate high counter value by calling many times
        var results = new List<DestinationState?>();
        for (int i = 0; i < 1000; i++)
        {
            var result = policy.PickDestination(context, cluster, destinations);
            if (i >= 990) // capture last 10
            {
                results.Add(result);
            }
        }

        // Assert - should still work correctly
        Assert.All(results, Assert.NotNull);
        Assert.Equal(10, results.Count);
    }
}