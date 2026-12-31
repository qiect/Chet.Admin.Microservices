using Chet.Admin.Audit.Application.Contracts;
using Chet.Admin.Audit.Domain;

namespace Chet.Admin.Audit.UnitTests;

public sealed class AuditLogTests
{
    [Fact]
    public void NewAuditLogHasSafeDefaults()
    {
        var log = new AuditLog();

        Assert.Equal(string.Empty, log.UserName);
        Assert.Equal(string.Empty, log.Action);
        Assert.Equal(string.Empty, log.Module);
        Assert.Equal(string.Empty, log.Description);
        Assert.Equal(string.Empty, log.HttpMethod);
        Assert.Equal(string.Empty, log.RequestPath);
        Assert.Equal(string.Empty, log.ClientIp);
        Assert.Equal(0, log.UserId);
        Assert.NotEqual(default, log.OperatedAt);
    }

    [Fact]
    public void AssignIdSetsIdentifier()
    {
        var log = new AuditLog();

        log.AssignId(42);

        Assert.Equal(42, log.Id);
    }

    [Fact]
    public void PagedRequestDefaultsAreApplied()
    {
        var request = new AuditLogPagedRequest();

        Assert.Equal(1, request.PageNumber);
        Assert.Equal(20, request.PageSize);
        Assert.Null(request.UserId);
        Assert.Null(request.Module);
        Assert.Null(request.Action);
        Assert.Null(request.StartTime);
        Assert.Null(request.EndTime);
    }
}
