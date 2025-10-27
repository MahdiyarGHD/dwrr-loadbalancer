using System.Runtime.CompilerServices;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;
using DWRR.RoundRobin;

namespace DWRR.LoadBalancing;

internal class DWRRLoadBalancingPolicy(RoundRobinStateManager roundRobinStateManager) : ILoadBalancingPolicy
{
    private readonly ConditionalWeakTable<ClusterState, ClusterRoundRobinState> _clusterStates = new();
    
    public string Name => "DynamicWeightedRoundRobin";
    public DestinationState? PickDestination(HttpContext context, ClusterState cluster, IReadOnlyList<DestinationState> availableDestinations)
        {
            if (availableDestinations.Count is 0)
                return null;
            
            var currentWeightVersion = roundRobinStateManager.GetWeightVersion(cluster.ClusterId);

            if (!_clusterStates.TryGetValue(cluster, out var clusterState))
            {
                var allDestinations = cluster.DestinationsState.AllDestinations; 
                var weights = roundRobinStateManager.GetByClusterId(cluster.ClusterId);
                
                clusterState = new ClusterRoundRobinState(allDestinations, weights, currentWeightVersion);
                
                _clusterStates.TryAdd(cluster, clusterState);
            }
            // Check if: 
            // a. The weight version is old (worker updated a weight)
            // b. The destination topology has changed (health check update)
            else if (clusterState.WeightVersion != currentWeightVersion || 
                     !availableDestinations.SequenceEqual(clusterState.Destinations))
            {
                _clusterStates.Remove(cluster);
                return PickDestination(context, cluster, availableDestinations);
            }
            
            
            if (clusterState.WeightedSequence is null || clusterState.WeightedSequence.Count == 0)
            {
                // fallback to unweighted round-robin
                var offsetFallback = clusterState.Counter.Increment() - 1;
                return availableDestinations[(offsetFallback & 0x7FFFFFFF) % availableDestinations.Count];
            }
            
            var offset = clusterState.Counter.Increment() - 1;
            
            var weightedIndex = (offset & 0x7FFFFFFF) % clusterState.WeightedSequence.Count;
            var destinationIndex = clusterState.WeightedSequence[weightedIndex];

            return availableDestinations[destinationIndex];
        }

}