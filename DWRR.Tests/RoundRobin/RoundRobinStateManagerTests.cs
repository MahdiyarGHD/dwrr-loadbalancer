using DWRR.RoundRobin;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace DWRR.Tests.RoundRobin;

public class RoundRobinStateManagerTests
{
    private static IConfiguration CreateConfiguration(Dictionary<string, string?> configData)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();
    }

    [Fact]
    public void Constructor_WithEmptyConfiguration_InitializesSuccessfully()
    {
        // Arrange
        var config = CreateConfiguration(new Dictionary<string, string?>());

        // Act
        var manager = new RoundRobinStateManager(config);

        // Assert
        Assert.NotNull(manager);
    }

    [Fact]
    public void GetByClusterId_WithNonExistentCluster_ReturnsEmptyDictionary()
    {
        // Arrange
        var config = CreateConfiguration(new Dictionary<string, string?>());
        var manager = new RoundRobinStateManager(config);

        // Act
        var result = manager.GetByClusterId("nonexistent");

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void Initialize_WithSingleClusterAndDestination_LoadsWeights()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "5" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.NotNull(weights);
        Assert.Single(weights);
        Assert.Equal(5.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithMultipleDestinations_LoadsAllWeights()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "5" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:Address", "http://localhost:5001" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:StartWeight", "3" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:Address", "http://localhost:5002" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:StartWeight", "7" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.NotNull(weights);
        Assert.Equal(3, weights.Count);
        Assert.Equal(5.0f, weights["dest1"]);
        Assert.Equal(3.0f, weights["dest2"]);
        Assert.Equal(7.0f, weights["dest3"]);
    }

    [Fact]
    public void Initialize_WithMultipleClusters_LoadsAllClusters()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:clusterA:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:clusterA:Destinations:dest1:StartWeight", "5" },
            { "ReverseProxy:Clusters:clusterB:Destinations:dest2:Address", "http://localhost:6000" },
            { "ReverseProxy:Clusters:clusterB:Destinations:dest2:StartWeight", "3" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weightsA = manager.GetByClusterId("clusterA");
        var weightsB = manager.GetByClusterId("clusterB");

        // Assert
        Assert.NotNull(weightsA);
        Assert.Single(weightsA);
        Assert.Equal(5.0f, weightsA["dest1"]);

        Assert.NotNull(weightsB);
        Assert.Single(weightsB);
        Assert.Equal(3.0f, weightsB["dest2"]);
    }

    [Fact]
    public void Initialize_WithWeightAbove10_ClampsToMaximum()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "15" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(10.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithNegativeWeight_ClampsToZero()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "-5" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(0.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithZeroWeight_StoresZero()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "0" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(0.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithFloatWeight_StoresFloatValue()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "3.5" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(3.5f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithDestinationNoStartWeight_UsesDefaultZero()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" }
            // No StartWeight specified
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.NotNull(weights);
        Assert.Single(weights);
        Assert.Equal(0.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithClusterNoDestinations_DoesNotAddCluster()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:LoadBalancingPolicy", "WeightedRoundRobin" }
            // No Destinations section
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.NotNull(weights);
        Assert.Empty(weights);
    }

    [Fact]
    public void Initialize_WithEmptyDestinationKey_SkipsDestination()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "5" },
            { "ReverseProxy:Clusters:cluster1:Destinations::Address", "http://localhost:5001" },
            { "ReverseProxy:Clusters:cluster1:Destinations::StartWeight", "3" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Single(weights);
        Assert.Equal(5.0f, weights["dest1"]);
    }

    [Fact]
    public void Initialize_WithMixedWeights_ClampsIndividually()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "-2" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:Address", "http://localhost:5001" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:StartWeight", "5" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:Address", "http://localhost:5002" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:StartWeight", "15" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(3, weights.Count);
        Assert.Equal(0.0f, weights["dest1"]); // clamped from -2
        Assert.Equal(5.0f, weights["dest2"]); // unchanged
        Assert.Equal(10.0f, weights["dest3"]); // clamped from 15
    }

    [Fact]
    public void GetByClusterId_ReturnsConcurrentDictionary()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "5" }
        };
        var config = CreateConfiguration(configData);
        var manager = new RoundRobinStateManager(config);

        // Act
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.NotNull(weights);
        Assert.IsType<System.Collections.Concurrent.ConcurrentDictionary<string, float>>(weights);
    }

    [Fact]
    public void GetByClusterId_CalledMultipleTimes_ReturnsSameInstance()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "5" }
        };
        var config = CreateConfiguration(configData);
        var manager = new RoundRobinStateManager(config);

        // Act
        var weights1 = manager.GetByClusterId("cluster1");
        var weights2 = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Same(weights1, weights2);
    }

    [Fact]
    public void Initialize_WithComplexConfiguration_LoadsCorrectly()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:clusterA:Destinations:a1:Address", "http://localhost:5080" },
            { "ReverseProxy:Clusters:clusterA:Destinations:a1:StartWeight", "5" },
            { "ReverseProxy:Clusters:clusterA:Destinations:a2:Address", "http://localhost:5081" },
            { "ReverseProxy:Clusters:clusterA:Destinations:a2:StartWeight", "2" },
            { "ReverseProxy:Clusters:clusterA:LoadBalancingPolicy", "WeightedRoundRobin" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b1:Address", "http://localhost:6080" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b1:StartWeight", "8" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b2:Address", "http://localhost:6081" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b2:StartWeight", "4" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b3:Address", "http://localhost:6082" },
            { "ReverseProxy:Clusters:clusterB:Destinations:b3:StartWeight", "1" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weightsA = manager.GetByClusterId("clusterA");
        var weightsB = manager.GetByClusterId("clusterB");

        // Assert
        Assert.Equal(2, weightsA.Count);
        Assert.Equal(5.0f, weightsA["a1"]);
        Assert.Equal(2.0f, weightsA["a2"]);

        Assert.Equal(3, weightsB.Count);
        Assert.Equal(8.0f, weightsB["b1"]);
        Assert.Equal(4.0f, weightsB["b2"]);
        Assert.Equal(1.0f, weightsB["b3"]);
    }

    [Fact]
    public void Initialize_WithBoundaryWeights_HandlesCorrectly()
    {
        // Arrange
        var configData = new Dictionary<string, string?>
        {
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:Address", "http://localhost:5000" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest1:StartWeight", "0" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:Address", "http://localhost:5001" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest2:StartWeight", "10" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:Address", "http://localhost:5002" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest3:StartWeight", "0.1" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest4:Address", "http://localhost:5003" },
            { "ReverseProxy:Clusters:cluster1:Destinations:dest4:StartWeight", "9.9" }
        };
        var config = CreateConfiguration(configData);

        // Act
        var manager = new RoundRobinStateManager(config);
        var weights = manager.GetByClusterId("cluster1");

        // Assert
        Assert.Equal(4, weights.Count);
        Assert.Equal(0.0f, weights["dest1"]);
        Assert.Equal(10.0f, weights["dest2"]);
        Assert.Equal(0.1f, weights["dest3"]);
        Assert.Equal(9.9f, weights["dest4"]);
    }
}