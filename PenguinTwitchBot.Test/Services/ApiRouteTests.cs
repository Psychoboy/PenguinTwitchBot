using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using PenguinTwitchBot.Controllers.Api.V1;

namespace PenguinTwitchBot.Test.Services;

public class ApiRouteTests
{
    [Fact]
    public async Task RouteParameters_DoNotUseReservedMvcNames()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(HomepageController).Assembly.GetName().Name,
            EnvironmentName = "Production",
        });
        builder.Services.AddControllersWithViews();
        await using var app = builder.Build();
        app.MapControllers();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .ToList();
        Assert.NotEmpty(endpoints);

        // MVC pins these values, so {action} only matches the method's own name and every other request is a 404.
        var unreachable = endpoints
            .Where(endpoint => endpoint.RoutePattern.Parameters.Any(p => endpoint.RoutePattern.RequiredValues.ContainsKey(p.Name)))
            .Select(endpoint => endpoint.RoutePattern.RawText);
        Assert.Empty(unreachable);
    }
}
