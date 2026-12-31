using Chet.Admin.Authorization.Infrastructure;
using Chet.Admin.Authorization.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<AuthorizationDbContext>("authorization");
builder.Services.AddAuthorizationApplication();
builder.Services.AddAuthorizationInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "authorization";
    options.Title = "Chet.Admin Authorization Service";
    options.Description = "Authorization service: roles, menus, permissions and data scope.";
});

var app = builder.Build();

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<AuthorizationDbContext>();
await app.Services.SeedAuthorizationAsync();

app.Run();

public partial class Program;
