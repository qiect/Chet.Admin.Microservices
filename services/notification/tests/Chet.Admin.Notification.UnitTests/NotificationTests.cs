using Chet.Admin.Notification.Domain;
using NotificationEntity = Chet.Admin.Notification.Domain.Notification;

namespace Chet.Admin.Notification.UnitTests;

public sealed class NotificationTests
{
    [Fact]
    public void NewNotificationDefaultsToNormalPriorityAndNotificationType()
    {
        var notification = new NotificationEntity();

        Assert.Equal("Notification", notification.Type);
        Assert.Equal("Normal", notification.Priority);
        Assert.False(notification.IsGlobal);
        Assert.Null(notification.SenderId);
        Assert.NotEqual(default, notification.CreatedAt);
    }

    [Fact]
    public void NewRecipientStartsUnreadWithoutReadTimestamp()
    {
        var recipient = new NotificationRecipient { NotificationId = 5, UserId = 7 };

        Assert.False(recipient.IsRead);
        Assert.Null(recipient.ReadAt);
        Assert.Equal(5, recipient.NotificationId);
        Assert.Equal(7, recipient.UserId);
    }

    [Fact]
    public void NotificationDefaultsAreIndependentPerInstance()
    {
        var first = new NotificationEntity();
        first.Title = "Title A";
        first.IsGlobal = true;

        var second = new NotificationEntity();

        Assert.Equal(string.Empty, second.Title);
        Assert.False(second.IsGlobal);
    }
}
