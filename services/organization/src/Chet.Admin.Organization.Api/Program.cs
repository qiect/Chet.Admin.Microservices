using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.Organization.Infrastructure;
using Chet.Admin.Organization.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<OrganizationDbContext>("organization");
builder.Services.AddOrganizationApplication();
builder.Services.AddOrganizationInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "organization";
    options.Title = "Chet.Admin Organization Service";
    options.Description = "Organization service: departments CRUD, tree queries and data-scope filtering.";
});

var app = builder.Build();

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<OrganizationDbContext>();
await app.Services.SeedOrganizationAsync();

app.Run();

public partial class Program;
