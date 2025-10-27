# DWRR - Dynamic Weighted Round Robin Load Balancer

A high-performance reverse proxy with dynamic weighted round-robin load balancing built on top of [YARP (Yet Another Reverse Proxy)](https://microsoft.github.io/reverse-proxy/).

## Features

- **Weighted Round Robin (WRR)**: Static load balancing based on configured weights
- **Dynamic Weighted Round Robin (DWRR)**: Adaptive load balancing that adjusts weights based on backend server health metrics
- **Health-based Weight Adjustment**: Automatically adjusts traffic distribution based on:
  - Response time
  - Error rate
  - CPU load (simulated)
- **Thread-safe**: Concurrent request handling with atomic operations
- **YARP Integration**: Built on Microsoft's high-performance reverse proxy framework

## Architecture

The project consists of several key components:

### Load Balancing Policies

1. **WRRLoadBalancingPolicy**: Static weighted round-robin distribution
2. **DWRRLoadBalancingPolicy**: Dynamic weighted round-robin with automatic weight updates

### State Management

- **RoundRobinStateManager**: Centralized management of destination weights and versions
- **ClusterRoundRobinState**: Per-cluster state with weighted destination sequences
- **AtomicCounter**: Thread-safe request counter

### Background Workers

- **DynamicWeightWorker**: Continuously monitors backend health and adjusts weights every 10 seconds

## Getting Started

### Prerequisites

- .NET 9.0 SDK or later
- An IDE like Visual Studio, Rider, or VS Code

### Installation

1. Clone the repository:
```bash
git clone https://github.com/yourusername/DWRR.git
cd DWRR
```

2. Restore dependencies:
```bash
dotnet restore
```

3. Run the application:
```bash
dotnet run --project DWRR
```

### Configuration

Configure your reverse proxy settings in `appsettings.json`:

```json
{
  "ReverseProxy": {
    "Routes": {
      "route": {
        "ClusterId": "clusterA",
        "Match": {
          "Path": "{**catch-all}"
        }
      }
    },
    "Clusters": {
      "clusterA": {
        "Destinations": {
          "a1": { 
            "StartWeight": 5,
            "Address": "http://127.0.0.1:5080/"
          },
          "a2": {
            "StartWeight": 2,
            "Address": "http://127.0.0.1:5081/"
          }
        },
        "LoadBalancingPolicy": "DynamicWeightedRoundRobin"
      }
    }
  }
}
```

### Load Balancing Policies

You can choose between two policies:

- **`WeightedRoundRobin`**: Static weights (use for predictable traffic patterns)
- **`DynamicWeightedRoundRobin`**: Dynamic weights (use for adaptive load balancing)

## How It Works

### Weighted Round Robin (WRR)

Destinations are selected based on their configured weights. For example, with weights:
- Destination A: 5
- Destination B: 2

The selection pattern will be: A, A, A, A, A, B, B (repeating)

### Dynamic Weighted Round Robin (DWRR)

The system continuously monitors backend health and adjusts weights:

1. **Health Scoring**: Each destination receives a health score (0.0 - 1.0) based on:
   - Response time (50ms - 500ms)
   - Error rate (0% - 20%)
   - CPU load (20% - 90%)

2. **Weight Calculation**: 
   - Healthy servers can receive up to 2x their configured weight
   - Unhealthy servers drop to 0.2x their configured weight

3. **Smooth Adjustment**: Weights change gradually (30% per cycle) to prevent sudden traffic shifts

4. **Stability Drift**: A small drift back to start weights prevents the system from straying too far from the initial configuration

## Running Tests

The project includes comprehensive unit tests:

```bash
dotnet test
```

### Test Coverage

- ✅ AtomicCounter
- ✅ ClusterRoundRobinState  
- ✅ RoundRobinStateManager
- ✅ WRRLoadBalancingPolicy
- ✅ DWRRLoadBalancingPolicy

## Project Structure

```
DWRR/
├── DWRR/                           # Main application
│   ├── LoadBalancing/              # Load balancing policies
│   │   ├── DWRRLoadBalancingPolicy.cs
│   │   └── WRRLoadBalancingPolicy.cs
│   ├── RoundRobin/                 # State management
│   │   ├── ClusterRoundRobinState.cs
│   │   └── RoundRobinStateManager.cs
│   ├── Utilities/                  # Helper utilities
│   │   └── AtomicCounter.cs
│   ├── Workers/                    # Background services
│   │   └── HealthCheckWorker.cs
│   └── Program.cs                  # Application entry point
├── DWRR.Tests/                     # Unit tests
│   ├── LoadBalancing/
│   ├── RoundRobin/
│   └── Utilities/
└── SampleService/                  # Example backend service

```

## License

MIT License - feel free to use this project for any purpose.

## Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

## Acknowledgments

- Built with [YARP (Yet Another Reverse Proxy)](https://microsoft.github.io/reverse-proxy/)
- Inspired by various load balancing algorithms and health-checking systems

