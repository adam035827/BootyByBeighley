using System.Net;
using System.Text.Json;

namespace BootyByBeighley.Infrastructure.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class SecurityAndOpenApiIntegrationTests(ApiIntegrationTestFixture fixture)
    : ApiIntegrationTestBase(fixture)
{
    [DockerFact]
    public async Task GetCoachPlans__WhenAnonymous__ShouldReturnUnauthorized()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync("/api/v1/coach/plans");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [DockerFact]
    public async Task GetCoachPlans__WhenStudentAuthenticated__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.RegisterAndLoginAsync();

        using var response = await client.GetAsync("/api/v1/coach/plans");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task GetMyPlans__WhenCoachAuthenticated__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.LoginCoachAsync();

        using var response = await client.GetAsync("/api/v1/my/plans");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task Login__WhenCsrfHeaderMissing__ShouldReturnBadRequest()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.RefreshCsrfAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { Email = ApiIntegrationTestFixture.CoachEmail, Password = "invalid" },
            includeCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [DockerFact]
    public async Task GetMatchingRules__WhenStudentAuthenticated__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.RegisterAndLoginAsync();

        using var response = await client.GetAsync("/api/v1/coach/matching-rules");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task GetOnboardingReviews__WhenStudentAuthenticated__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.RegisterAndLoginAsync();

        using var response = await client.GetAsync("/api/v1/coach/onboarding-reviews");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task SubmitOnboarding__WhenCsrfHeaderMissing__ShouldReturnBadRequest()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();
        await client.RegisterAndLoginAsync();

        using var response = await client.PostAsJsonAsync(
            "/api/v1/my/onboarding",
            new
            {
                OperationId = Guid.NewGuid(),
                Answers = IntegrationScenarioData.Answers(),
                SelectedTrainingDays = IntegrationScenarioData.TrainingDays(3, true)
            },
            includeCsrf: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [DockerFact]
    public async Task GetOpenApi__WhenAnonymous__ShouldDescribeSecuredMutationBoundary()
    {
        await PrepareAsync();
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync("/openapi/v1.json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.True(
            document.RootElement.GetProperty("paths")
                .TryGetProperty("/api/v1/auth/login", out var login) &&
            login.TryGetProperty("post", out _));
    }
}
