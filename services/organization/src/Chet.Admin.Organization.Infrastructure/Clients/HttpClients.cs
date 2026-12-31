using System.Net;
using System.Net.Http.Json;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Contracts;
using Chet.Admin.Organization.Application.Abstractions;

namespace Chet.Admin.Organization.Infrastructure.Clients;

public sealed class IdentityDirectoryClient : IIdentityDirectoryClient
{
    private readonly HttpClient _httpClient;

    public IdentityDirectoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<UserBasicDto?> GetUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"internal/users/{userId}/basic", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserBasicDto>(cancellationToken).ConfigureAwait(false);
    }
}

public sealed class AuthorizationAccessClient : IAuthorizationAccessClient
{
    private readonly HttpClient _httpClient;

    public AuthorizationAccessClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<DataScopeDto> ResolveDataScopeAsync(int userId, int? departmentId, CancellationToken cancellationToken = default)
    {
        var query = departmentId.HasValue ? $"?departmentId={departmentId.Value}" : string.Empty;
        using var response = await _httpClient.GetAsync($"internal/users/{userId}/data-scope{query}", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DataScopeDto>(cancellationToken).ConfigureAwait(false)
            ?? new DataScopeDto(false, true, []);
    }
}
