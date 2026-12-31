using Chet.Admin.Audit.Infrastructure;
using Chet.Admin.Audit.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<AuditDbContext>("audit");
builder.Services.AddAuditApplication();
builder.Services.AddAuditInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "audit";
    options.Title = "Chet.Admin Audit Service";
    options.Description = "Audit service: consumes audit events, paged queries, cleanup and dashboard metrics.";
});

var app = builder.Build();

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<AuditDbContext>();
await app.Services.SeedAuditAsync();

app.Run();

public partial class Program;
