using System.Net;
using System.Net.Http.Json;
using Chet.Admin.Authorization.Contracts;
using Chet.Admin.Identity.Application.Abstractions;
using Chet.Admin.Organization.Contracts;

namespace Chet.Admin.Identity.Infrastructure.Clients;

public sealed class AuthorizationDirectoryClient : IAuthorizationDirectoryClient
{
    private readonly HttpClient _httpClient;

    public AuthorizationDirectoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<UserAccessDto> GetUserAccessAsync(int userId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync($"internal/users/{userId}/access", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserAccessDto>(cancellationToken).ConfigureAwait(false)
            ?? new UserAccessDto([], []);
    }

    public async Task<List<RoleSummaryDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await _httpClient.GetFromJsonAsync<List<RoleSummaryDto>>("internal/roles", cancellationToken).ConfigureAwait(false);
        return roles ?? [];
    }

    public async Task<List<UserRolesDto>> GetUsersRolesAsync(IReadOnlyCollection<int> userIds, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PostAsJsonAsync("internal/users/roles/batch", userIds, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<UserRolesDto>>(cancellationToken).ConfigureAwait(false) ?? [];
    }

    public async Task AssignUserRolesAsync(int userId, IReadOnlyCollection<int> roleIds, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.PutAsJsonAsync($"internal/users/{userId}/roles", new AssignUserRolesRequest(roleIds.ToList()), cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    public async Task RemoveUserRolesAsync(int userId, CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.DeleteAsync($"internal/users/{userId}/roles", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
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

public sealed class OrganizationDirectoryClient : IOrganizationDirectoryClient
{
    private readonly HttpClient _httpClient;

    public OrganizationDirectoryClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<DepartmentInternalDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var departments = await _httpClient.GetFromJsonAsync<List<DepartmentInternalDto>>("internal/departments", cancellationToken).ConfigureAwait(false);
            return departments ?? [];
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            return [];
        }
    }
}
