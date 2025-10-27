using System.Collections.Concurrent;

namespace DWRR.RoundRobin;

public sealed class RoundRobinStateManager
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, float>> _clusterDestionationWeights = new();
    private readonly ConcurrentDictionary<string, long> _clusterWeightVersions = new();
    private readonly Dictionary<string, Dictionary<string, float>> _clusterStartWeights = new();
    private IConfiguration _config;
    
    public RoundRobinStateManager(IConfiguration config)
    {
        _config = config;
        Initialize();
    }

    internal void Initialize()
    {
        var clustersSection = _config.GetSection("ReverseProxy:Clusters");
        if (!clustersSection.Exists())
            return;

        var clusters = clustersSection.GetChildren();

        foreach (var cluster in clusters)
        {
            var destinationsSection = cluster.GetSection("Destinations");
            if (!destinationsSection.Exists())
                continue;

            var destinationWeight = destinationsSection
                .GetChildren()
                .Where(d => !string.IsNullOrEmpty(d.Key))
                .ToDictionary(
                    d => d.Key,
                    d =>
                    {
                        var startWeight = d.GetValue<float>("StartWeight");
                        return Math.Clamp(startWeight, 0f, 10f);
                    }
                );

            if (destinationWeight.Count == 0) 
                continue;
            
            _clusterDestionationWeights.TryAdd(cluster.Key,
                new ConcurrentDictionary<string, float>(destinationWeight)
            );
                
            _clusterStartWeights[cluster.Key] = new Dictionary<string, float>(destinationWeight);
        }
    }

    public ConcurrentDictionary<string, float> GetByClusterId(string clusterId) => 
        !_clusterDestionationWeights.TryGetValue(clusterId, out var destinationWeight) 
            ? new ConcurrentDictionary<string, float>() 
            : destinationWeight;
    
    public long GetWeightVersion(string clusterId) => _clusterWeightVersions.GetOrAdd(clusterId, 0L);
    
    public void UpdateDestinationWeight(string clusterId, string destinationId, float newWeight)
    {
        var clampedWeight = Math.Clamp(newWeight, 0f, 10f);

        if (!_clusterDestionationWeights.TryGetValue(clusterId, out var destinationWeights)) 
            return;
        
        destinationWeights.AddOrUpdate(
            destinationId, 
            clampedWeight, 
            (_, _) => clampedWeight
        );
            
        _clusterWeightVersions.AddOrUpdate(
            clusterId, 
            1L, 
            (_, oldValue) => oldValue + 1L
        );
    }
    
    public IReadOnlyDictionary<string, Dictionary<string, float>> GetAllStartWeights() => _clusterStartWeights;
}