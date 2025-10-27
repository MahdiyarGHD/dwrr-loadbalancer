using DWRR.RoundRobin;

namespace DWRR.Workers;

public class DynamicWeightWorker : BackgroundService
{
    private readonly RoundRobinStateManager _stateManager;
    private readonly Dictionary<string, Dictionary<string, HealthMetrics>> _clusterMetrics = new();
    
    private class HealthMetrics
    {
        public double AverageResponseTime { get; set; } = 100; // ms
        public double ErrorRate { get; set; }
        public double CpuLoad { get; set; } = 0.5; // 0-1
    }

    public DynamicWeightWorker(RoundRobinStateManager stateManager)
    {
        _stateManager = stateManager;
        InitializeMetrics();
    }

    private void InitializeMetrics()
    {
        var startWeights = _stateManager.GetAllStartWeights();
        
        foreach (var (clusterId, destinations) in startWeights)
        {
            var metrics = new Dictionary<string, HealthMetrics>();
            
            foreach (var destinationId in destinations.Keys)
            {
                metrics[destinationId] = new HealthMetrics();
            }
            
            _clusterMetrics[clusterId] = metrics;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            
            try
            {
                var startWeights = _stateManager.GetAllStartWeights();
                
                // Process all clusters dynamically
                foreach (var (clusterId, clusterStartWeights) in startWeights)
                {
                    var weights = _stateManager.GetByClusterId(clusterId);
                    var clusterMetrics = _clusterMetrics[clusterId];
                    
                    foreach (var (destinationId, currentWeight) in weights)
                    {
                        if (!clusterStartWeights.TryGetValue(destinationId, out var startWeight))
                            continue;

                        var metrics = clusterMetrics[destinationId];
                        
                        // Simulate realistic server metrics with random fluctuations
                        SimulateServerMetrics(metrics);
                        
                        // Calculate health score (0.0 = terrible, 1.0 = perfect)
                        var healthScore = CalculateHealthScore(metrics);
                        
                        // Calculate target weight based on health and start weight
                        // Good health: can go up to 2x start weight
                        // Bad health: can go down to 0.2x start weight
                        var targetWeight = startWeight * (0.2f + (float)healthScore * 1.8f);
                        
                        // smooth adjustment
                        const float adjustmentRate = 0.3f; // 30% movement towards target each cycle
                        var newWeight = currentWeight + (targetWeight - currentWeight) * adjustmentRate;
                        
                        // Add small drift back towards start weight (keeps system stable)
                        var driftToStart = (startWeight - newWeight) * 0.05f;
                        newWeight += driftToStart;
                        
                        // Clamp within bounds
                        newWeight = Math.Clamp(newWeight, 0.5f, 10.0f);
                        
                        // Update if change is meaningful
                        if (Math.Abs(newWeight - currentWeight) > 0.01f)
                            _stateManager.UpdateDestinationWeight(clusterId, destinationId, newWeight);
                    }
                }
            }
            catch
            {
                // Silent fail
            }
        }
    }

    private void SimulateServerMetrics(HealthMetrics metrics)
    {
        // Simulate response time (50ms - 500ms with occasional spikes)
        var responseTimeChange = Random.Shared.NextDouble() * 40 - 20; // -20ms to +20ms
        metrics.AverageResponseTime = Math.Clamp(
            metrics.AverageResponseTime + responseTimeChange,
            50, 500
        );
        
        // Occasional response time spikes (5% chance)
        if (Random.Shared.Next(100) < 10)
            metrics.AverageResponseTime = Math.Min(metrics.AverageResponseTime * 2, 500);
        
        // Simulate error rate (0% - 20% with tendency to stay low)
        var errorChange = Random.Shared.NextDouble() * 0.04 - 0.025; // slight tendency to decrease
        metrics.ErrorRate = Math.Clamp(metrics.ErrorRate + errorChange, 0, 0.2);
        
        // Simulate CPU load (20% - 90%)
        var cpuChange = Random.Shared.NextDouble() * 0.1 - 0.05;
        metrics.CpuLoad = Math.Clamp(metrics.CpuLoad + cpuChange, 0.2, 0.9);
    }

    private double CalculateHealthScore(HealthMetrics metrics)
    {
        // Response time score (100ms = 1.0, 500ms = 0.0)
        var responseScore = Math.Clamp((500 - metrics.AverageResponseTime) / 400, 0, 1);
        
        // Error rate score (0% = 1.0, 20% = 0.0)
        var errorScore = 1.0 - (metrics.ErrorRate / 0.2);
        
        // CPU load score (50% = 1.0, extremes are bad)
        var cpuScore = 1.0 - Math.Abs(metrics.CpuLoad - 0.5) * 2;
        
        // Weighted average (response time is most important)
        return responseScore * 0.5 + errorScore * 0.3 + cpuScore * 0.2;
    }
}
