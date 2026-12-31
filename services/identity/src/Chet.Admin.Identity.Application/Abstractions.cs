using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Identity.Application;

/// <summary>
/// Identity 服务的持久化边界：仅拥有 users 表（角色/部门通过内部 API 关联）。
/// </summary>
public interface IIdentityDbContext : IUnitOfWork
{
    DbSet<Domain.User> Users { get; }
}
