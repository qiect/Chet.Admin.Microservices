using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Chet.Admin.Files.IntegrationTests;

public sealed class FilesApiFactory : WebApplicationFactory<Program>
{
    public const string TestIssuer = "Chet.Admin.Tests";

    public const string TestAudience = "Chet.Admin.Tests";

    public const string TestSecret = "integration-test-secret-key-at-least-32-characters";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"chet-files-tests-{Guid.NewGuid():N}.db");

    private readonly string _uploadPath = Path.Combine(Path.GetTempPath(), $"chet-files-tests-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_databasePath}",
                ["Storage:UploadsPath"] = _uploadPath,
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:SecretKey"] = TestSecret,
                ["Messaging:Provider"] = "InMemory",
                ["Messaging:ServiceName"] = "files",
                ["Messaging:Outbox:PollIntervalSeconds"] = "3600",
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing)
        {
            return;
        }

        foreach (var suffix in new[] { string.Empty, "-wal", "-shm" })
        {
            TryDelete(_databasePath + suffix, file: true);
        }

        try
        {
            if (Directory.Exists(_uploadPath))
            {
                Directory.Delete(_uploadPath, recursive: true);
            }
        }
        catch (IOException)
        {
            // 忽略测试清理失败
        }
    }

    private static void TryDelete(string path, bool file)
    {
        try
        {
            if (file && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // 忽略测试清理失败
        }
    }
}
