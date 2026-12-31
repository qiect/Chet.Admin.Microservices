using Chet.Admin.BuildingBlocks.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Chet.Admin.Files.Application;

public interface IFilesDbContext : IUnitOfWork
{
    DbSet<Domain.FileEntity> Files { get; }
}
