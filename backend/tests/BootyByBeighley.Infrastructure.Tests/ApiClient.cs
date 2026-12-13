using System.Net.Http.Json;
using System.Text.Json;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.Users.Commands;
using BootyByBeighley.Application.Features.WorkoutLogging.Commands;

namespace BootyByBeighley.Infrastructure.Tests;

public sealed class ApiClient(HttpClient httpClient) : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private string? _csrfToken;

    public HttpClient HttpClient => httpClient;

    public async Task RefreshCsrfAsync()
    {
        using var response = await httpClient.GetAsync("/api/v1/auth/csrf");
        response.EnsureSuccessStatusCode();
        var token = await ReadAsync<CsrfTokenResponse>(response);
        _csrfToken = token.RequestToken;
    }

    public async Task<UserDto> RegisterAndLoginAsync(
        string? email = null,
        string password = "Student!Integration123")
    {
        email ??= $"student-{Guid.NewGuid():N}@example.com";
        await RefreshCsrfAsync();

        using var registration = await PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterStudentCommand(email, password, "Integration", "Student"),
            includeCsrf: true);
        registration.EnsureSuccessStatusCode();
        var user = await ReadAsync<UserDto>(registration);

        using var login = await PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginCommand(email, password),
            includeCsrf: true);
        login.EnsureSuccessStatusCode();
        await RefreshCsrfAsync();
        return user;
    }

    public async Task<UserDto> LoginCoachAsync()
    {
        await RefreshCsrfAsync();
        using var login = await PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginCommand(
                ApiIntegrationTestFixture.CoachEmail,
                ApiIntegrationTestFixture.CoachPassword),
            includeCsrf: true);
        login.EnsureSuccessStatusCode();
        var coach = await ReadAsync<UserDto>(login);
        await RefreshCsrfAsync();
        return coach;
    }

    public Task<HttpResponseMessage> GetAsync(string path) => httpClient.GetAsync(path);

    public Task<HttpResponseMessage> PostAsJsonAsync(
        string path,
        object? value,
        bool includeCsrf = true) =>
        SendJsonAsync(HttpMethod.Post, path, value, includeCsrf);

    public Task<HttpResponseMessage> PutAsJsonAsync(
        string path,
        object value,
        bool includeCsrf = true) =>
        SendJsonAsync(HttpMethod.Put, path, value, includeCsrf);

    public async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<T>(JsonOptions)
        ?? throw new InvalidOperationException($"The response body did not contain {typeof(T).Name}.");

    private async Task<HttpResponseMessage> SendJsonAsync(
        HttpMethod method,
        string path,
        object? value,
        bool includeCsrf)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = value is null ? null : JsonContent.Create(value, options: JsonOptions)
        };
        if (includeCsrf)
        {
            if (_csrfToken is null)
                await RefreshCsrfAsync();
            request.Headers.Add("X-CSRF-TOKEN", _csrfToken);
        }

        return await httpClient.SendAsync(request);
    }

    public void Dispose() => httpClient.Dispose();

    private sealed record CsrfTokenResponse(string HeaderName, string RequestToken);
}
