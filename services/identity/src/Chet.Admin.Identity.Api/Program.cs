using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.Identity.Api.Middleware;
using Chet.Admin.Identity.Application;
using Chet.Admin.Identity.Infrastructure;
using Chet.Admin.Identity.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<IdentityDbContext>("identity");
builder.Services.AddIdentityApplication();
builder.Services.AddIdentityInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "identity";
    options.Title = "Chet.Admin Identity Service";
    options.Description = "Identity service: captcha, login, refresh token, profile, users and online users.";
});
builder.Services.AddIdentityTokenValidation();

var app = builder.Build();

app.UseChetApi();
app.UseMiddleware<IdentityPasswordChangeRequiredMiddleware>();
app.UseMiddleware<OnlineUserTrackingMiddleware>();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<IdentityDbContext>();
await app.Services.SeedIdentityAsync();

app.Run();

public partial class Program;
