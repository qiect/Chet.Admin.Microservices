using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Chet.Admin.Organization.Application.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Organization.Application;

public interface IOrganizationDbContext : IUnitOfWork
{
    DbSet<Domain.Department> Departments { get; }
}

public static class DepartmentMappings
{
    public static DepartmentDto ToDto(this Domain.Department entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Code = entity.Code,
        Leader = entity.Leader,
        Phone = entity.Phone,
        Email = entity.Email,
        ParentId = entity.ParentId,
        Sort = entity.Sort,
        IsEnabled = entity.IsEnabled,
        CreatedAt = entity.CreatedAt,
    };

    public static DepartmentTreeDto ToTreeDto(this Domain.Department entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Code = entity.Code,
        Leader = entity.Leader,
        Phone = entity.Phone,
        Email = entity.Email,
        ParentId = entity.ParentId,
        Sort = entity.Sort,
        IsEnabled = entity.IsEnabled,
    };
}
