using Microsoft.AspNetCore.Components.Server.Circuits;

namespace CompanyConnect.Web;

// Lets code running outside the circuit's DI scope (e.g. HttpClient message handlers)
// reach the services of the Blazor circuit that triggered the call.
public sealed class CircuitServicesAccessor
{
    private static readonly AsyncLocal<IServiceProvider> blazorServices = new();

    public IServiceProvider? Services
    {
        get => blazorServices.Value;
        set => blazorServices.Value = value!;
    }
}

public sealed class ServicesAccessorCircuitHandler(
    IServiceProvider services,
    CircuitServicesAccessor accessor) : CircuitHandler
{
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(
        Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            accessor.Services = services;
            await next(context);
            accessor.Services = null;
        };
}