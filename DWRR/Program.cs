using DWRR.LoadBalancing;
using DWRR.Workers;
using DWRR.RoundRobin;
using Yarp.ReverseProxy.LoadBalancing;

var builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddSingleton<RoundRobinStateManager>();
builder.Services.AddSingleton<ILoadBalancingPolicy, WRRLoadBalancingPolicy>();
builder.Services.AddSingleton<ILoadBalancingPolicy, DWRRLoadBalancingPolicy>();

builder.Services.AddHostedService<DynamicWeightWorker>();

var app = builder.Build();

app.MapReverseProxy();
app.Run();
