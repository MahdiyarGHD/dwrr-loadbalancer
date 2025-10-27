using DWRR.LoadBalancing;
using DWRR.RoundRobin;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Globalization;
using Xunit;
using Yarp.ReverseProxy.Model;

namespace DWRR.Tests.LoadBalancing;

public class DWRRLoadBalancingPolicyTests
{
    private static IConfiguration CreateConfiguration(Dictionary<string, string?> configData)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();
    }

    private static RoundRobinStateManager CreateStateManager(string clusterId, Dictionary<string, float> weights)
    {
        var configData = new Dictionary<string, string?>();
        
        foreach (var (destId, weight) in weights)
        {
            configData[$"ReverseProxy:Clusters:{clusterId}:Destinations:{destId}:Address"] = "http://localhost:5000";
            configData[$"ReverseProxy:Clusters:{clusterId}:Destinations:{destId}:StartWeight"] = weight.ToString(CultureInfo.InvariantCulture);
        }

        var config = CreateConfiguration(configData);
        return new RoundRobinStateManager(config);
    }

    private static DestinationState CreateDestinationState(string id)
    {
        var constructor = typeof(DestinationState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [typeof(string)],
            null);
        
        if (constructor != null)
        {
            return (DestinationState)constructor.Invoke([id]);
        }
        
        return (DestinationState)Activator.CreateInstance(typeof(DestinationState), 
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [id], 
            null)!;
    }

    private static ClusterState CreateClusterState(string clusterId, IReadOnlyList<DestinationState> destinations)
    {
        var destinationsState = new ClusterDestinationsState(destinations, destinations);
        
        var constructor = typeof(ClusterState).GetConstructor(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null,
            [typeof(string)],
            null);
        
        ClusterState cluster;
        if (constructor != null)
        {
            cluster = (ClusterState)constructor.Invoke([clusterId]);
        }
        else
        {
            cluster = (ClusterState)Activator.CreateInstance(typeof(ClusterState), 
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null,
                [clusterId], 
                null)!;
        }

        // Set the DestinationsState using reflection
        var destinationsStateProperty = typeof(ClusterState).GetProperty("DestinationsState");
        destinationsStateProperty?.SetValue(cluster, destinationsState);

        return cluster;
    }

    [Fact]
    public void Name_ReturnsCorrectPolicyName()
    {
        // Arrange
        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>());
        var policy = new DWRRLoadBalancingPolicy(stateManager);

        // Act
        var name = policy.Name;

        // Assert
        Assert.Equal("DynamicWeightedRoundRobin", name);
    }

    [Fact]
    public void PickDestination_WithEmptyDestinations_ReturnsNull()
    {
        // Arrange
        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>());
        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var cluster = CreateClusterState("cluster1", new List<DestinationState>());
        var httpContext = new DefaultHttpContext();

        // Act
        var result = policy.PickDestination(httpContext, cluster, new List<DestinationState>());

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

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["dest1"] = 5.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act
        var result = policy.PickDestination(httpContext, cluster, destinations);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("dest1", result.DestinationId);
    }

    [Fact]
    public void PickDestination_WithEqualWeights_DistributesEvenly()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["dest1"] = 5.0f,
            ["dest2"] = 5.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - Pick multiple times
        var picks = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            var result = policy.PickDestination(httpContext, cluster, destinations);
            picks.Add(result!.DestinationId);
        }

        // Assert - Should alternate between destinations
        var dest1Count = picks.Count(x => x == "dest1");
        var dest2Count = picks.Count(x => x == "dest2");
        Assert.Equal(5, dest1Count);
        Assert.Equal(5, dest2Count);
    }

    [Fact]
    public void PickDestination_WithDifferentWeights_DistributesProportionally()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["dest1"] = 3.0f,
            ["dest2"] = 1.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - Pick multiple times
        var picks = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            var result = policy.PickDestination(httpContext, cluster, destinations);
            picks.Add(result!.DestinationId);
        }

        // Assert - dest1 should be picked 3x more than dest2
        var dest1Count = picks.Count(x => x == "dest1");
        var dest2Count = picks.Count(x => x == "dest2");
        Assert.Equal(15, dest1Count);
        Assert.Equal(5, dest2Count);
    }

    [Fact]
    public void PickDestination_WithWeightUpdate_RecreatesState()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var destinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["dest1"] = 5.0f,
            ["dest2"] = 5.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - First pick
        var result1 = policy.PickDestination(httpContext, cluster, destinations);
        Assert.NotNull(result1);

        // Update weights
        stateManager.UpdateDestinationWeight("cluster1", "dest1", 8.0f);
        stateManager.UpdateDestinationWeight("cluster1", "dest2", 2.0f);

        // Second pick should use new weights
        var picks = new List<string>();
        for (int i = 0; i < 10; i++)
        {
            var result = policy.PickDestination(httpContext, cluster, destinations);
            picks.Add(result!.DestinationId);
        }

        // Assert - Should reflect new 8:2 ratio
        var dest1Count = picks.Count(x => x == "dest1");
        var dest2Count = picks.Count(x => x == "dest2");
        Assert.Equal(8, dest1Count);
        Assert.Equal(2, dest2Count);
    }

    [Fact]
    public void PickDestination_WithNoWeights_FallsBackToUnweightedRoundRobin()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var dest3 = CreateDestinationState("dest3");
        var destinations = new List<DestinationState> { dest1, dest2, dest3 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>());

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - Pick multiple times
        var picks = new List<string>();
        for (int i = 0; i < 9; i++)
        {
            var result = policy.PickDestination(httpContext, cluster, destinations);
            picks.Add(result!.DestinationId);
        }

        // Assert - Should distribute evenly
        var dest1Count = picks.Count(x => x == "dest1");
        var dest2Count = picks.Count(x => x == "dest2");
        var dest3Count = picks.Count(x => x == "dest3");
        Assert.Equal(3, dest1Count);
        Assert.Equal(3, dest2Count);
        Assert.Equal(3, dest3Count);
    }

    [Fact]
    public void PickDestination_WithDestinationTopologyChange_RecreatesState()
    {
        // Arrange
        var dest1 = CreateDestinationState("dest1");
        var dest2 = CreateDestinationState("dest2");
        var initialDestinations = new List<DestinationState> { dest1, dest2 };
        var cluster = CreateClusterState("cluster1", initialDestinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["dest1"] = 5.0f,
            ["dest2"] = 5.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - First pick
        var result1 = policy.PickDestination(httpContext, cluster, initialDestinations);
        Assert.NotNull(result1);

        // Change available destinations (health check removes one)
        var updatedDestinations = new List<DestinationState> { dest1 };

        var result2 = policy.PickDestination(httpContext, cluster, updatedDestinations);

        // Assert - Should only pick from available destination
        Assert.NotNull(result2);
        Assert.Equal("dest1", result2.DestinationId);
    }

    [Fact]
    public void PickDestination_WithComplexWeights_DistributesCorrectly()
    {
        // Arrange
        var dest1 = CreateDestinationState("a");
        var dest2 = CreateDestinationState("b");
        var dest3 = CreateDestinationState("c");
        var destinations = new List<DestinationState> { dest1, dest2, dest3 };
        var cluster = CreateClusterState("cluster1", destinations);

        var stateManager = CreateStateManager("cluster1", new Dictionary<string, float>
        {
            ["a"] = 5.0f,
            ["b"] = 2.0f,
            ["c"] = 3.0f
        });

        var policy = new DWRRLoadBalancingPolicy(stateManager);
        var httpContext = new DefaultHttpContext();

        // Act - Pick 100 times
        var picks = new List<string>();
        for (int i = 0; i < 100; i++)
        {
            var result = policy.PickDestination(httpContext, cluster, destinations);
            picks.Add(result!.DestinationId);
        }

        // Assert - Should distribute in 5:2:3 ratio
        var aCount = picks.Count(x => x == "a");
        var bCount = picks.Count(x => x == "b");
        var cCount = picks.Count(x => x == "c");
        
        Assert.Equal(50, aCount);  // 5/10 * 100
        Assert.Equal(20, bCount);  // 2/10 * 100
        Assert.Equal(30, cCount);  // 3/10 * 100
    }
}
