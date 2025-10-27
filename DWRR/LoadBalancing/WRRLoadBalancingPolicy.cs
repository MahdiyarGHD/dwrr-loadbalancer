using System.Runtime.CompilerServices;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;
using DWRR.RoundRobin;

namespace DWRR.LoadBalancing;

internal class WRRLoadBalancingPolicy(RoundRobinStateManager roundRobinStateManager) : ILoadBalancingPolicy
{
    private readonly ConditionalWeakTable<ClusterState, ClusterRoundRobinState> _clusterStates = new();
    
    public string Name => "WeightedRoundRobin";
    
    public DestinationState? PickDestination(HttpContext context, ClusterState cluster, IReadOnlyList<DestinationState> availableDestinations)
    {
        if (availableDestinations.Count is 0)
            return null;
        
        var clusterState = _clusterStates.GetValue(cluster, c =>
        {
            var allDestinations = c.DestinationsState.AllDestinations; 
            var weights = roundRobinStateManager.GetByClusterId(c.ClusterId);

            return new ClusterRoundRobinState(allDestinations, weights);
        });
        
        if (clusterState.WeightedSequence is null || clusterState.WeightedSequence.Count == 0)
        {
            // fallback to unweighted round-robin
            var offsetFallback = clusterState.Counter.Increment() - 1;
            return availableDestinations[(offsetFallback & 0x7FFFFFFF) % availableDestinations.Count];
        }
        
        
        var counter = clusterState.Counter;
        var offset = counter.Increment() - 1;
        
        var weightedIndex = (offset & 0x7FFFFFFF) % clusterState.WeightedSequence.Count;
        var destinationIndex = clusterState.WeightedSequence[weightedIndex];

        var target = availableDestinations[destinationIndex];
        return target;
    }

}