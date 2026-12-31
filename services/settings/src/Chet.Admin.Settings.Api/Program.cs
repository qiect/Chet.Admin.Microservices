using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.Settings.Infrastructure;
using Chet.Admin.Settings.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<SettingsDbContext>("settings");
builder.Services.AddSettingsApplication();
builder.Services.AddSettingsInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "settings";
    options.Title = "Chet.Admin Settings Service";
    options.Description = "Settings service: dictionaries and dashboard aggregation.";
});

var app = builder.Build();

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<SettingsDbContext>();
await app.Services.SeedSettingsAsync();

app.Run();

public partial class Program;
