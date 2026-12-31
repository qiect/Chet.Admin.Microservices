using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.Notification.Application;
using Chet.Admin.Notification.Infrastructure;
using Chet.Admin.Notification.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<NotificationDbContext>("notification");
builder.Services.AddNotificationApplication();
builder.Services.AddNotificationInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "notification";
    options.Title = "Chet.Admin Notification Service";
    options.Description = "Notification service: notifications, my notifications, unread count and user-registered event consumption.";
});

var app = builder.Build();

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<NotificationDbContext>();

app.Run();

/// <summary>
/// 供 WebApplicationFactory 集成测试引用。
/// </summary>
public partial class Program;
