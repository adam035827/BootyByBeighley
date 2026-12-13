using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Onboarding;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Application.Features.Onboarding.Queries;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;

namespace BootyByBeighley.Api.Features;

public static class OnboardingEndpoints
{
    public static void MapOnboardingEndpoints(this WebApplication app)
    {
        var coach = app.MapGroup("/api/v1/coach")
            .WithTags("Onboarding")
            .RequireAuthorization("Coach");

        coach.MapGet("/questionnaire", GetActiveQuestionnaire)
            .WithName("GetActiveQuestionnaire")
            .Produces<List<QuestionnaireDto>>();

        coach.MapGet("/matching-rules", GetMatchingRules)
            .WithName("GetMatchingRules")
            .Produces<List<MatchingRuleDto>>();

        coach.MapPost("/matching-rules", CreateMatchingRule)
            .WithName("CreateMatchingRule")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<MatchingRuleDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        coach.MapPut("/matching-rules/{ruleId:guid}", UpdateMatchingRule)
            .WithName("UpdateMatchingRule")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<MatchingRuleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        coach.MapPost("/matching-rules/{ruleId:guid}/deactivate", DeactivateMatchingRule)
            .WithName("DeactivateMatchingRule")
            .RequireAntiforgery()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        coach.MapGet("/onboarding-reviews", GetOnboardingReviews)
            .WithName("GetOnboardingReviews")
            .Produces<List<OnboardingReviewDto>>();

        coach.MapPost("/onboarding-reviews/{submissionId:guid}/assign", AssignOnboardingReview)
            .WithName("AssignOnboardingReview")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<OnboardingReviewAssignmentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        var student = app.MapGroup("/api/v1/my/onboarding")
            .WithTags("Onboarding")
            .RequireAuthorization("Student");

        student.MapGet("", GetOnboardingStatus)
            .WithName("GetOnboardingStatus")
            .Produces<OnboardingStatusDto>();

        student.MapPost("/recommendations/{submissionId:guid}/accept", AcceptPhaseRecommendation)
            .WithName("AcceptPhaseRecommendation")
            .RequireAntiforgery()
            .Produces<PlanEnrollmentDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        student.MapPost("", SubmitOnboarding)
            .WithName("SubmitOnboarding")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<OnboardingSubmissionDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> GetActiveQuestionnaire(
        HttpContext http,
        IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetActiveQuestionnaireQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetMatchingRules(
        HttpContext http,
        IQueryHandler<GetMatchingRulesQuery, List<MatchingRuleDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetMatchingRulesQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> CreateMatchingRule(
        MatchingRuleRequest request,
        HttpContext http,
        ICommandHandler<CreateMatchingRuleCommand, MatchingRuleDto> handler)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new CreateMatchingRuleCommand(request.Priority, request.Conditions, request.TargetWorkoutPlanId),
                http.RequestAborted);
            return Results.Created($"/api/v1/coach/matching-rules/{result.Id}", result);
        }
        catch (ArgumentException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid matching rule");
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Workout plan not found");
        }
        catch (InvalidOperationException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status409Conflict, "Matching rule conflict");
        }
    }

    private static async Task<IResult> UpdateMatchingRule(
        Guid ruleId,
        MatchingRuleRequest request,
        HttpContext http,
        ICommandHandler<UpdateMatchingRuleCommand, MatchingRuleDto> handler)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new UpdateMatchingRuleCommand(ruleId, request.Priority, request.Conditions, request.TargetWorkoutPlanId),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid matching rule");
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Matching rule not found");
        }
        catch (InvalidOperationException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status409Conflict, "Matching rule conflict");
        }
    }

    private static async Task<IResult> DeactivateMatchingRule(
        Guid ruleId,
        HttpContext http,
        ICommandHandler<DeactivateMatchingRuleCommand, bool> handler)
    {
        try
        {
            await handler.ExecuteAsync(new DeactivateMatchingRuleCommand(ruleId), http.RequestAborted);
            return Results.NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Matching rule not found");
        }
    }

    private static async Task<IResult> GetOnboardingReviews(
        HttpContext http,
        IQueryHandler<GetOnboardingReviewsQuery, List<OnboardingReviewDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetOnboardingReviewsQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> AssignOnboardingReview(
        Guid submissionId,
        AssignOnboardingReviewRequest request,
        HttpContext http,
        ICommandHandler<AssignOnboardingReviewCommand, OnboardingReviewAssignmentDto> handler)
    {
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var coachId))
            return OnboardingProblem(http, "Authentication is required.", StatusCodes.Status401Unauthorized, "Authentication required");

        try
        {
            var result = await handler.ExecuteAsync(
                new AssignOnboardingReviewCommand(
                    submissionId,
                    coachId,
                    request.TargetWorkoutPlanId,
                    request.StartDate),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid review assignment");
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Review resource not found");
        }
        catch (InvalidOperationException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status409Conflict, "Review assignment conflict");
        }
    }

    private static async Task<IResult> AcceptPhaseRecommendation(
        Guid submissionId,
        HttpContext http,
        ICommandHandler<AcceptPhaseRecommendationCommand, PlanEnrollmentDto> handler)
    {
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var studentId))
            return OnboardingProblem(http, "Authentication is required.", StatusCodes.Status401Unauthorized, "Authentication required");

        try
        {
            var result = await handler.ExecuteAsync(
                new AcceptPhaseRecommendationCommand(studentId, submissionId),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid phase recommendation");
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Phase recommendation not found");
        }
        catch (InvalidOperationException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status403Forbidden, "Phase recommendation unavailable");
        }
    }

    private static async Task<IResult> GetOnboardingStatus(
        HttpContext http,
        IQueryHandler<GetOnboardingStatusQuery, OnboardingStatusDto> handler)
    {
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var studentId))
            return OnboardingProblem(http, "Authentication is required.", StatusCodes.Status401Unauthorized, "Authentication required");

        var result = await handler.ExecuteAsync(new GetOnboardingStatusQuery(studentId), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> SubmitOnboarding(
        SubmitOnboardingRequest request,
        HttpContext http,
        ICommandHandler<SubmitOnboardingCommand, OnboardingSubmissionDto> handler)
    {
        if (!Guid.TryParse(http.User.FindFirst("sub")?.Value, out var studentId))
            return OnboardingProblem(http, "Authentication is required.", StatusCodes.Status401Unauthorized, "Authentication required");

        try
        {
            var result = await handler.ExecuteAsync(
                new SubmitOnboardingCommand(
                    studentId,
                    request.OperationId,
                    request.Answers,
                    request.SelectedTrainingDays),
                http.RequestAborted);
            return Results.Created($"/api/v1/my/onboarding/{result.SubmissionId}", result);
        }
        catch (ArgumentException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid onboarding submission");
        }
        catch (KeyNotFoundException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status404NotFound, "Onboarding resource not found");
        }
        catch (InvalidOperationException ex)
        {
            return OnboardingProblem(http, ex.Message, StatusCodes.Status409Conflict, "Onboarding could not be completed");
        }
    }

    private static IResult OnboardingProblem(
        HttpContext http,
        string detail,
        int statusCode,
        string title) => Results.Problem(
            title: title,
            detail: detail,
            instance: http.Request.Path,
            statusCode: statusCode);
}

public sealed record MatchingRuleRequest(
    [Range(0, int.MaxValue)] int Priority,
    [Required, MinLength(1)] Dictionary<string, string> Conditions,
    Guid TargetWorkoutPlanId);

public sealed record AssignOnboardingReviewRequest(
    Guid TargetWorkoutPlanId,
    DateOnly StartDate) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (TargetWorkoutPlanId == Guid.Empty)
            yield return new ValidationResult("A workout plan id is required.", [nameof(TargetWorkoutPlanId)]);
        if (StartDate == default)
            yield return new ValidationResult("A start date is required.", [nameof(StartDate)]);
    }
}

public sealed record SubmitOnboardingRequest(
    Guid OperationId,
    [Required, MinLength(1)] Dictionary<string, string> Answers,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
            yield return new ValidationResult("An operation id is required.", [nameof(OperationId)]);
        if (SelectedTrainingDays?.Any(day => !Enum.IsDefined(day)) == true)
            yield return new ValidationResult("Only valid weekdays may be selected.", [nameof(SelectedTrainingDays)]);
        if (SelectedTrainingDays is not null &&
            SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
    }
}
