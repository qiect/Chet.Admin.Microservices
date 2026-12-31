using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Notification.Application;

public interface INotificationDbContext : IUnitOfWork
{
    DbSet<Domain.Notification> Notifications { get; }

    DbSet<Domain.NotificationRecipient> NotificationRecipients { get; }
}

public interface IIdentityUserClient
{
    Task<string?> GetUserNameAsync(int userId, CancellationToken cancellationToken = default);
}
