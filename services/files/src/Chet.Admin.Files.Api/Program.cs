using Chet.Admin.BuildingBlocks.Application.Security;
using Chet.Admin.BuildingBlocks.Infrastructure.Persistence;
using Chet.Admin.BuildingBlocks.Web;
using Chet.Admin.BuildingBlocks.Web.Responses;
using Chet.Admin.Files.Application;
using Chet.Admin.Files.Application.Configuration;
using Chet.Admin.Files.Application.Services;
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

app.UseChetApi();

// /uploads 静态托管：要求已认证（Authorization 头）或持有有效签名（expires+sig），
// 防止上传文件被任意匿名下载；签名场景用于 <img> 等无法携带请求头的浏览器加载。
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads")
        && context.User.Identity?.IsAuthenticated != true)
    {
        var storedName = Path.GetFileName(context.Request.Path.Value ?? string.Empty);
        var expires = context.Request.Query[UploadAccessToken.ExpiresQueryName].ToString();
        var signature = context.Request.Query[UploadAccessToken.SignatureQueryName].ToString();
        var jwt = context.RequestServices.GetRequiredService<IOptions<JwtOptions>>().Value;
        if (!UploadAccessToken.TryValidate(storedName, expires, signature, jwt.SecretKey))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(ApiResponse.Error("未授权访问，请先登录", StatusCodes.Status401Unauthorized));
            return;
        }
    }

    await next(context);
});

var storageOptions = app.Services.GetRequiredService<IOptions<FilesStorageOptions>>().Value;
Directory.CreateDirectory(storageOptions.UploadsPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(storageOptions.UploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff",
});

app.MapChetEndpoints();
app.MapControllers();

await app.Services.ApplyMigrationsAsync<FilesDbContext>();

app.Run();

public partial class Program;
