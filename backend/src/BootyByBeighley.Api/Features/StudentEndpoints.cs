using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.PlanEnrollment.Queries;
using BootyByBeighley.Application.Features.Users.Queries;
using BootyByBeighley.Application.Features.WorkoutLogging.Commands;
using BootyByBeighley.Application.Features.WorkoutLogging.Queries;
using BootyByBeighley.Application.Features.WorkoutScheduling.Queries;
using BootyByBeighley.Domain.PlanEnrollments;

namespace BootyByBeighley.Api.Features;

public static class StudentEndpoints
{
    public static void MapStudentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1")
            .WithTags("Student")
            .RequireAuthorization("Student");

        group.MapGet("/my/plans", GetMyPlans)
            .WithName("GetMyPlans")
            .Produces<List<StudentPlanDto>>();

        group.MapGet("/my/schedule", GetMySchedule)
            .WithName("GetMySchedule")
            .Produces<StudentScheduleDto>();

        group.MapGet("/my/schedule/week", GetMyWeekSchedule)
            .WithName("GetMyWeekSchedule")
            .Produces<StudentWeekScheduleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/my/plan-progression", GetMyPlanProgression)
            .WithName("GetMyPlanProgression")
            .Produces<List<PlanProgressionDto>>();

        group.MapPost("/my/plan-enrollments/{planEnrollmentId:guid}/progress", ProgressMyPlanEnrollment)
            .WithName("ProgressMyPlanEnrollment")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<PlanEnrollmentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/my/workout-history", GetMyWorkoutHistory)
            .WithName("GetMyWorkoutHistory")
            .Produces<List<WorkoutHistoryEntryDto>>();

        group.MapPut("/my/plan-enrollments/{planEnrollmentId:guid}/training-days", UpdateMyTrainingDays)
            .WithName("UpdateMyTrainingDays")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<PlanEnrollmentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/my/plan-enrollments/{planEnrollmentId:guid}/workouts/{workoutId:guid}", GetWorkoutExecution)
            .WithName("GetWorkoutExecution")
            .Produces<WorkoutExecutionDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/my/plan-enrollments/{planEnrollmentId:guid}/workouts/{workoutId:guid}/complete", CompleteWorkout)
            .WithName("CompleteWorkout")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<WorkoutLogEntryDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/my/plan-enrollments/{planEnrollmentId:guid}/workouts/{workoutId:guid}/missed", MarkWorkoutMissed)
            .WithName("MarkWorkoutMissed")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<WorkoutLogEntryDto>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/my/workout-logs/{workoutLogEntryId:guid}/feedback", SubmitWorkoutFeedback)
            .WithName("SubmitWorkoutFeedback")
            .WithParameterValidation()
            .RequireAntiforgery()
            .Produces<WorkoutFeedbackDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapGroup("/api/v1")
            .WithTags("Student")
            .MapGet("/students/{studentId:guid}", GetStudentDetails)
            .RequireAuthorization("Coach")
            .WithName("GetStudentDetails")
            .Produces<StudentDetailsDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> GetMyPlans(
        HttpContext http,
        IQueryHandler<GetStudentPlansQuery, List<StudentPlanDto>> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        var result = await handler.ExecuteAsync(
            new GetStudentPlansQuery(studentId), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetMySchedule(
        DateOnly date,
        HttpContext http,
        IQueryHandler<GetStudentScheduleQuery, StudentScheduleDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        var result = await handler.ExecuteAsync(
            new GetStudentScheduleQuery(studentId, date),
            http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetMyWeekSchedule(
        DateOnly startDate,
        DateOnly endDate,
        HttpContext http,
        IQueryHandler<GetStudentWeekScheduleQuery, StudentWeekScheduleDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new GetStudentWeekScheduleQuery(studentId, startDate, endDate),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(
                title: "Invalid schedule range",
                detail: ex.Message,
                instance: http.Request.Path,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }

    private static async Task<IResult> GetMyPlanProgression(
        DateOnly? date,
        HttpContext http,
        IQueryHandler<GetPlanProgressionQuery, List<PlanProgressionDto>> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        var today = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var result = await handler.ExecuteAsync(
            new GetPlanProgressionQuery(studentId, today),
            http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> ProgressMyPlanEnrollment(
        Guid planEnrollmentId,
        ProgressPlanEnrollmentRequest request,
        HttpContext http,
        ICommandHandler<ProgressPlanEnrollmentCommand, PlanEnrollmentDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new ProgressPlanEnrollmentCommand(
                    studentId,
                    planEnrollmentId,
                    request.OperationId,
                    request.Choice,
                    request.SelectedTrainingDays),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid plan progression");
        }
        catch (KeyNotFoundException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status404NotFound, "Plan progression not found");
        }
        catch (BootyByBeighley.Application.Common.Exceptions.PlanEnrollmentConflictException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status409Conflict, "Plan progression conflict");
        }
        catch (InvalidOperationException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status403Forbidden, "Plan progression unavailable");
        }
    }

    private static async Task<IResult> GetMyWorkoutHistory(
        HttpContext http,
        IQueryHandler<GetWorkoutHistoryQuery, List<WorkoutHistoryEntryDto>> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        var result = await handler.ExecuteAsync(
            new GetWorkoutHistoryQuery(studentId),
            http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> UpdateMyTrainingDays(
        Guid planEnrollmentId,
        UpdateMyTrainingDaysRequest request,
        HttpContext http,
        ICommandHandler<UpdateMyTrainingDaysCommand, PlanEnrollmentDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new UpdateMyTrainingDaysCommand(
                    studentId,
                    planEnrollmentId,
                    request.SelectedTrainingDays),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status400BadRequest, "Invalid training days");
        }
        catch (KeyNotFoundException ex)
        {
            return TrainingDaysProblem(http, ex.Message, StatusCodes.Status404NotFound, "Plan enrollment not found");
        }
        catch (InvalidOperationException ex)
        {
            var status = ex is BootyByBeighley.Application.Common.Exceptions.PlanEnrollmentConflictException
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status403Forbidden;
            return TrainingDaysProblem(http, ex.Message, status, "Training days could not be updated");
        }
    }

    private static IResult TrainingDaysProblem(
        HttpContext http,
        string detail,
        int statusCode,
        string title)
    {
        return Results.Problem(
            title: title,
            detail: detail,
            instance: http.Request.Path,
            statusCode: statusCode);
    }

    private static async Task<IResult> GetWorkoutExecution(
        Guid planEnrollmentId,
        Guid workoutId,
        HttpContext http,
        IQueryHandler<GetWorkoutExecutionQuery, WorkoutExecutionDto?> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        var result = await handler.ExecuteAsync(
            new GetWorkoutExecutionQuery(studentId, planEnrollmentId, workoutId),
            http.RequestAborted);

        return result is null
            ? Results.Problem(
                title: "Workout not found",
                detail: "The workout is not available for an active enrollment.",
                instance: http.Request.Path,
                statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(result);
    }

    private static async Task<IResult> CompleteWorkout(
        Guid planEnrollmentId,
        Guid workoutId,
        CompleteWorkoutRequest request,
        HttpContext http,
        ICommandHandler<LogWorkoutCompletionCommand, WorkoutLogEntryDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new LogWorkoutCompletionCommand(
                    studentId,
                    workoutId,
                    planEnrollmentId,
                    request.LoggedSets,
                    request.Notes,
                    request.CompletedAt,
                    request.OperationId,
                    request.ScheduledDate),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequestProblem(http, ex.Message);
        }
        catch (InvalidOperationException)
        {
            return ForbiddenProblem(http);
        }
    }

    private static async Task<IResult> MarkWorkoutMissed(
        Guid planEnrollmentId,
        Guid workoutId,
        MarkWorkoutMissedRequest request,
        HttpContext http,
        ICommandHandler<MarkWorkoutMissedCommand, WorkoutLogEntryDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new MarkWorkoutMissedCommand(
                    studentId,
                    planEnrollmentId,
                    workoutId,
                    request.Reason,
                    request.Notes,
                    request.OperationId,
                    request.ScheduledDate),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequestProblem(http, ex.Message);
        }
        catch (InvalidOperationException)
        {
            return ForbiddenProblem(http);
        }
    }

    private static async Task<IResult> SubmitWorkoutFeedback(
        Guid workoutLogEntryId,
        SubmitWorkoutFeedbackRequest request,
        HttpContext http,
        ICommandHandler<SubmitWorkoutFeedbackCommand, WorkoutFeedbackDto> handler)
    {
        if (!TryGetStudentId(http, out var studentId))
            return UnauthorizedProblem(http);

        try
        {
            var result = await handler.ExecuteAsync(
                new SubmitWorkoutFeedbackCommand(
                    studentId,
                    workoutLogEntryId,
                    request.DifficultyRating,
                    request.Comment),
                http.RequestAborted);
            return Results.Created(
                $"/api/v1/my/workout-logs/{workoutLogEntryId}/feedback",
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequestProblem(http, ex.Message);
        }
        catch (InvalidOperationException)
        {
            return ForbiddenProblem(http);
        }
    }

    private static async Task<IResult> GetStudentDetails(
        Guid studentId,
        IQueryHandler<GetStudentQuery, StudentDetailsDto?> handler,
        HttpContext http)
    {
        var result = await handler.ExecuteAsync(
            new GetStudentQuery(studentId), http.RequestAborted);

        return result is null
            ? Results.Problem(
                title: "Student not found",
                instance: http.Request.Path,
                statusCode: StatusCodes.Status404NotFound)
            : Results.Ok(result);
    }

    private static bool TryGetStudentId(HttpContext http, out Guid studentId) =>
        Guid.TryParse(http.User.FindFirst("sub")?.Value, out studentId);

    private static IResult UnauthorizedProblem(HttpContext http) => Results.Problem(
        title: "Authentication required",
        instance: http.Request.Path,
        statusCode: StatusCodes.Status401Unauthorized);

    private static IResult BadRequestProblem(HttpContext http, string detail) => Results.Problem(
        title: "Invalid workout log request",
        detail: detail,
        instance: http.Request.Path,
        statusCode: StatusCodes.Status400BadRequest);

    private static IResult ForbiddenProblem(HttpContext http) => Results.Problem(
        title: "Workout access denied",
        detail: "The requested workout operation is not permitted for this student.",
        instance: http.Request.Path,
        statusCode: StatusCodes.Status403Forbidden);
}

public sealed record CompleteWorkoutRequest(
    [Required, MinLength(1)] List<LoggedSetInput> LoggedSets,
    [StringLength(1000)] string? Notes,
    DateTime? CompletedAt,
    Guid OperationId,
    DateOnly ScheduledDate) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
            yield return new ValidationResult("An operation id is required.", [nameof(OperationId)]);

        if (ScheduledDate == default)
            yield return new ValidationResult("A scheduled date is required.", [nameof(ScheduledDate)]);

        if (CompletedAt is { } completedAt)
        {
            if (completedAt.Kind != DateTimeKind.Utc)
                yield return new ValidationResult("CompletedAt must be UTC.", [nameof(CompletedAt)]);
            else if (completedAt > DateTime.UtcNow)
                yield return new ValidationResult("CompletedAt cannot be in the future.", [nameof(CompletedAt)]);
        }
    }
}

public sealed record UpdateMyTrainingDaysRequest(
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays);

public sealed record ProgressPlanEnrollmentRequest(
    Guid OperationId,
    PlanProgressionChoice Choice,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays);

public sealed record MarkWorkoutMissedRequest(
    [StringLength(500)] string? Reason,
    [StringLength(1000)] string? Notes,
    Guid OperationId,
    DateOnly ScheduledDate) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
            yield return new ValidationResult("An operation id is required.", [nameof(OperationId)]);
        if (ScheduledDate == default)
            yield return new ValidationResult("A scheduled date is required.", [nameof(ScheduledDate)]);
    }
}

public sealed record SubmitWorkoutFeedbackRequest(
    [Range(1, 5)] int DifficultyRating,
    [StringLength(500)] string? Comment);
