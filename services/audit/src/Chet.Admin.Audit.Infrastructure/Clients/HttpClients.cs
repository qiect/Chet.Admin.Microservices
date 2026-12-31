using System.Net;
using System.Net.Http.Json;
using Chet.Admin.Audit.Application;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Contracts;

namespace Chet.Admin.Audit.Infrastructure.Clients;

public sealed class IdentityDirectoryClient : IIdentityDirectoryClient
{
    private readonly HttpClient _httpClient;

    public IdentityDirectoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<UserBasicDto?> GetUserBasicAsync(int userId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"internal/users/{userId}/basic", cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserBasicDto>(cancellationToken).ConfigureAwait(false);
    }

    public async Task<List<int>> GetUserIdsByFilterAsync(UserIdFilterRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("internal/users/ids-by-filter", request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<int>>(cancellationToken).ConfigureAwait(false) ?? [];
    }
}

public sealed class AuthorizationScopeClient : IAuthorizationScopeClient
{
    private readonly HttpClient _httpClient;

    public AuthorizationScopeClient(HttpClient httpClient)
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
