using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.Files.Application;
using Chet.Admin.Files.Application.Configuration;
using Chet.Admin.Files.Infrastructure;
using Chet.Admin.Files.Infrastructure.Persistence;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.AddChetServiceDefaults<FilesDbContext>("files");
builder.Services.AddFilesApplication();
builder.Services.AddFilesInfrastructure(builder.Configuration);
builder.Services.AddChetApi(builder.Configuration, options =>
{
    options.ServiceName = "files";
    options.Title = "Chet.Admin Files Service";
    options.Description = "Files service: upload validation, file list/detail/download/delete and static /uploads hosting.";
});

var app = builder.Build();

var storageOptions = app.Services.GetRequiredService<IOptions<FilesStorageOptions>>().Value;
Directory.CreateDirectory(storageOptions.UploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storageOptions.UploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff",
});

app.UseChetApi();
app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<FilesDbContext>();

app.Run();

public partial class Program;
