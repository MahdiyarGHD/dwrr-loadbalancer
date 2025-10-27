using DWRR.Utilities;
using Yarp.ReverseProxy.Model;

namespace DWRR.RoundRobin;

internal sealed class ClusterRoundRobinState
{
    public AtomicCounter Counter { get; } = new();
    public long WeightVersion { get; }
    
    // Example: if destination A has 3 and B has 2 weight, it might be:
    // [0, 0, 0, 1, 1]
    public IReadOnlyList<int>? WeightedSequence { get; }
    
    // list of destinations this state was built for
    public IReadOnlyList<DestinationState> Destinations { get; }
    public ClusterRoundRobinState(IReadOnlyList<DestinationState> destinations, IReadOnlyDictionary<string, float> weights, long weightVersion = 1)
    {
        Destinations = destinations;
        WeightVersion = weightVersion;
        
        if (destinations.Count == 0)
            return;

        List<int> sequence = [];
        for (var i = 0; i < destinations.Count; i++)
        {
            var destination = destinations[i];
            if(!weights.TryGetValue(destination.DestinationId, out var floatWeight))
                continue;

            var weight = (int)Math.Round(floatWeight);
            for (var j = 0; j < weight; j++)
                sequence.Add(i);
        }

        WeightedSequence = sequence.Count is not 0 ? sequence : Enumerable.Range(0, destinations.Count).ToList();
    }
}