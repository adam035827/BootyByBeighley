using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Movements.Commands;
using BootyByBeighley.Application.Features.Movements.Queries;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.PlanEnrollment.Queries;
using BootyByBeighley.Application.Features.Users.Queries;
using BootyByBeighley.Application.Features.WorkoutLogging.Queries;
using BootyByBeighley.Application.Features.WorkoutPlans.Commands;
using BootyByBeighley.Application.Features.WorkoutPlans.Queries;
using Microsoft.AspNetCore.Mvc;

namespace BootyByBeighley.Api.Features;

public static class CoachEndpoints
{
    public static void MapCoachEndpoints(this WebApplication app)
    {
        MapStudentsEndpoints(app);
        MapCoachDashboardDataEndpoints(app);
        MapWorkoutPlanEndpoints(app);
        MapMovementEndpoints(app);
        MapPlanEnrollmentEndpoints(app);
    }

    private static void MapStudentsEndpoints(WebApplication app)
    {
        var group = app.MapGroup("/api/v1/coach/students")
            .WithTags("Students")
            .RequireAuthorization("Coach");

        // GET /api/v1/coach/students
        group.MapGet("/", GetStudentsRoster)
            .WithName("GetStudentsRoster")
            .Produces<List<StudentRosterItemDto>>();
    }

    private static void MapCoachDashboardDataEndpoints(WebApplication app)
    {
        var group = app.MapGroup("/api/v1/coach")
            .WithTags("Coach Dashboard")
            .RequireAuthorization("Coach");

        // GET /api/v1/coach/plans
        group.MapGet("/plans", GetWorkoutPlans)
            .WithName("GetCoachWorkoutPlans")
            .Produces<List<WorkoutPlanItemDto>>();

        // GET /api/v1/coach/movements
        group.MapGet("/movements", GetMovements)
            .WithName("GetMovements")
            .Produces<List<MovementItemDto>>();

        // GET /api/v1/coach/activity
        group.MapGet("/activity", GetRecentActivity)
            .WithName("GetRecentActivity")
            .Produces<List<ActivityItemDto>>();
    }

    private static async Task<IResult> GetStudentsRoster(
        HttpContext http,
        [FromServices] IQueryHandler<GetStudentsForCoachQuery, List<StudentRosterItemDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetStudentsForCoachQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetWorkoutPlans(
        HttpContext http,
        [FromServices] IQueryHandler<GetWorkoutPlansForCoachQuery, List<WorkoutPlanItemDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetWorkoutPlansForCoachQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetMovements(
        HttpContext http,
        [FromServices] IQueryHandler<GetMovementsQuery, List<MovementItemDto>> handler)
    {
        var result = await handler.ExecuteAsync(new GetMovementsQuery(), http.RequestAborted);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetRecentActivity(
        int limitDays = 7,
        HttpContext? http = null,
        [FromServices] IQueryHandler<GetRecentActivityQuery, List<ActivityItemDto>>? handler = null)
    {
        if (handler == null || http == null)
            return Results.BadRequest("Handler or context not available");

        var result = await handler.ExecuteAsync(new GetRecentActivityQuery(limitDays), http.RequestAborted);
        return Results.Ok(result);
    }

    private static void MapWorkoutPlanEndpoints(WebApplication app)
    {
        var group = app.MapGroup("/api/v1/workout-plans")
            .WithTags("WorkoutPlans")
            .RequireAuthorization("Coach")
            .RequireAntiforgery();

        // POST /api/v1/workout-plans
        group.MapPost("/", CreateWorkoutPlan)
            .WithName("CreateWorkoutPlan")
            .WithParameterValidation()
            .Produces<WorkoutPlanDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // GET /api/v1/workout-plans/{planId}
        group.MapGet("/{planId:guid}", GetWorkoutPlan)
            .WithName("GetWorkoutPlan")
            .Produces<WorkoutPlanDetailDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{planId:guid}/workouts", AddWorkoutToPlan)
            .WithName("AddWorkoutToPlan")
            .WithParameterValidation()
            .Produces<WorkoutDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{planId:guid}/workouts/{workoutId:guid}/movements", AddMovementToWorkout)
            .WithName("AddMovementToWorkout")
            .WithParameterValidation()
            .Produces<WorkoutMovementDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{planId:guid}/workouts/{workoutId:guid}/order", ReorderWorkout)
            .WithName("ReorderWorkout")
            .WithParameterValidation()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{planId:guid}/workouts/{workoutId:guid}/movements/{workoutMovementId:guid}/order", ReorderWorkoutMovement)
            .WithName("ReorderWorkoutMovement")
            .WithParameterValidation()
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // PUT /api/v1/workout-plans/{planId}/publish
        group.MapPut("/{planId:guid}/publish", PublishWorkoutPlan)
            .WithName("PublishWorkoutPlan")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapMovementEndpoints(WebApplication app)
    {
        var group = app.MapGroup("/api/v1/movements")
            .WithTags("Movements")
            .RequireAuthorization("Coach")
            .RequireAntiforgery();

        // POST /api/v1/movements
        group.MapPost("/", CreateMovement)
            .WithName("CreateMovement")
            .WithParameterValidation()
            .Produces<MovementDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // POST /api/v1/movements/{movementId}/video
        group.MapPost("/{movementId:guid}/video", UploadMovementVideo)
            .WithName("UploadMovementVideo")
            .Produces<MovementVideoUploadDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // GET /api/v1/movements/{movementId}/video-url (public, requires auth)
        app.MapGroup("/api/v1/movements")
            .WithTags("Movements")
            .RequireAuthorization()
            .MapGet("/{movementId:guid}/video-url", GetMovementVideoUrl)
            .WithName("GetMovementVideoUrl")
            .Produces<VideoUrlDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapPlanEnrollmentEndpoints(WebApplication app)
    {
        var group = app.MapGroup("/api/v1/plan-enrollments")
            .WithTags("PlanEnrollment")
            .RequireAuthorization("Coach")
            .RequireAntiforgery();

        // POST /api/v1/plan-enrollments
        group.MapPost("/", EnrollStudentToPlan)
            .WithName("EnrollStudentToPlan")
            .WithParameterValidation()
            .Produces<PlanEnrollmentDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // GET /api/v1/students/{studentId}/plan-enrollments
        group.MapGet("/students/{studentId:guid}", GetStudentPlanEnrollments)
            .WithName("GetStudentPlanEnrollments")
            .Produces<List<StudentPlanEnrollmentDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/pause", PausePlanEnrollment)
            .WithName("PausePlanEnrollment")
            .Produces<PlanEnrollmentLifecycleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/resume", ResumePlanEnrollment)
            .WithName("ResumePlanEnrollment")
            .Produces<PlanEnrollmentLifecycleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/complete", CompletePlanEnrollment)
            .WithName("CompletePlanEnrollment")
            .Produces<PlanEnrollmentLifecycleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/{id:guid}/archive", ArchivePlanEnrollment)
            .WithName("ArchivePlanEnrollment")
            .Produces<PlanEnrollmentLifecycleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}/swap", SwapPlanEnrollment)
            .WithName("SwapPlanEnrollment")
            .WithParameterValidation()
            .Produces<PlanEnrollmentDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> CreateWorkoutPlan(
        CreateWorkoutPlanCommand cmd,
        ICommandHandler<CreateWorkoutPlanCommand, WorkoutPlanDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(cmd, http.RequestAborted);
            return Results.Created($"/api/v1/workout-plans/{result.Id}", result);
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid workout plan");
        }
    }

    private static async Task<IResult> GetWorkoutPlan(
        Guid planId,
        IQueryHandler<GetWorkoutPlanQuery, WorkoutPlanDetailDto?> handler,
        HttpContext http)
    {
        var result = await handler.ExecuteAsync(
            new GetWorkoutPlanQuery(planId), http.RequestAborted);

        return result == null
            ? Results.Problem(
                detail: $"Workout plan {planId} was not found.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Workout plan not found",
                instance: http.Request.Path)
            : Results.Ok(result);
    }

    private static async Task<IResult> AddWorkoutToPlan(
        Guid planId,
        AddWorkoutRequest request,
        ICommandHandler<AddWorkoutToPlanCommand, WorkoutDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new AddWorkoutToPlanCommand(
                    planId,
                    request.Name,
                    request.Description,
                    request.EstimatedDurationMinutes),
                http.RequestAborted);
            return Results.Created($"/api/v1/workout-plans/{planId}/workouts/{result.Id}", result);
        }
        catch (WorkoutPlanNotFoundException ex)
        {
            return NotFoundProblem(ex.Message, http.Request.Path);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequestProblem(ex.Message, http.Request.Path);
        }
    }

    private static async Task<IResult> AddMovementToWorkout(
        Guid planId,
        Guid workoutId,
        AddMovementRequest request,
        ICommandHandler<AddMovementToWorkoutCommand, WorkoutMovementDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new AddMovementToWorkoutCommand(
                    planId,
                    workoutId,
                    request.MovementId,
                    request.PrescribedSets,
                    request.PrescribedReps,
                    request.PrescribedRestSeconds),
                http.RequestAborted);
            return Results.Created($"/api/v1/workout-plans/{planId}/workouts/{workoutId}/movements/{result.Id}", result);
        }
        catch (Exception ex) when (ex is WorkoutPlanNotFoundException or WorkoutNotFoundException or MovementNotFoundException)
        {
            return NotFoundProblem(ex.Message, http.Request.Path);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequestProblem(ex.Message, http.Request.Path);
        }
    }

    private static async Task<IResult> ReorderWorkout(
        Guid planId,
        Guid workoutId,
        ReorderRequest request,
        ICommandHandler<ReorderWorkoutCommand, bool> handler,
        HttpContext http)
    {
        try
        {
            await handler.ExecuteAsync(
                new ReorderWorkoutCommand(planId, workoutId, request.Direction),
                http.RequestAborted);
            return Results.NoContent();
        }
        catch (Exception ex) when (ex is WorkoutPlanNotFoundException or WorkoutNotFoundException)
        {
            return NotFoundProblem(ex.Message, http.Request.Path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequestProblem(ex.Message, http.Request.Path);
        }
    }

    private static async Task<IResult> ReorderWorkoutMovement(
        Guid planId,
        Guid workoutId,
        Guid workoutMovementId,
        ReorderRequest request,
        ICommandHandler<ReorderWorkoutMovementCommand, bool> handler,
        HttpContext http)
    {
        try
        {
            await handler.ExecuteAsync(
                new ReorderWorkoutMovementCommand(planId, workoutId, workoutMovementId, request.Direction),
                http.RequestAborted);
            return Results.NoContent();
        }
        catch (Exception ex) when (ex is WorkoutPlanNotFoundException or WorkoutNotFoundException)
        {
            return NotFoundProblem(ex.Message, http.Request.Path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequestProblem(ex.Message, http.Request.Path);
        }
    }

    private static IResult NotFoundProblem(string detail, PathString instance) =>
        Results.Problem(detail, instance, StatusCodes.Status404NotFound, "Resource not found");

    private static IResult BadRequestProblem(string detail, PathString instance) =>
        Results.Problem(detail, instance, StatusCodes.Status400BadRequest, "Invalid request");

    private static async Task<IResult> PublishWorkoutPlan(
        Guid planId,
        ICommandHandler<PublishWorkoutPlanCommand, bool> handler,
        HttpContext http)
    {
        try
        {
            var published = await handler.ExecuteAsync(new PublishWorkoutPlanCommand(planId), http.RequestAborted);
            return published
                ? Results.NoContent()
                : Results.Problem(
                    detail: "Every workout in the plan must contain at least one movement before the plan can be published.",
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Plan is incomplete");
        }
        catch (WorkoutPlanNotFoundException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status404NotFound,
                title: "Workout plan not found",
                instance: http.Request.Path);
        }
    }

    private static async Task<IResult> CreateMovement(
        CreateMovementCommand cmd,
        ICommandHandler<CreateMovementCommand, MovementDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(cmd, http.RequestAborted);
            return Results.Created($"/api/v1/movements/{result.Id}", result);
        }
        catch (ArgumentException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid movement");
        }
    }

    private static async Task<IResult> UploadMovementVideo(
        Guid movementId,
        HttpRequest request,
        ICommandHandler<UploadMovementVideoCommand, MovementVideoUploadDto> handler,
        HttpContext http)
    {
        try
        {
            var form = await request.ReadFormAsync(http.RequestAborted);
            var videoFile = form.Files["videoFile"];
            var caption = form["caption"].ToString();

            if (videoFile == null || videoFile.Length == 0)
                return Results.Problem(
                    detail: "Video file is required",
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Missing video file");

            if (string.IsNullOrWhiteSpace(caption))
                return Results.Problem(
                    detail: "Caption is required",
                    statusCode: StatusCodes.Status400BadRequest,
                    title: "Missing caption");

            using var stream = videoFile.OpenReadStream();
            var cmd = new UploadMovementVideoCommand(
                movementId, caption, stream, videoFile.FileName);

            var result = await handler.ExecuteAsync(cmd, http.RequestAborted);
            return Results.Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                statusCode: StatusCodes.Status404NotFound,
                title: "Movement not found");
        }
    }

    private static async Task<IResult> GetMovementVideoUrl(
        Guid movementId,
        IMovementRepository movementRepository,
        IBlobStorageService blobStorage,
        HttpContext http)
    {
        var movement = await movementRepository.GetByIdAsync(movementId, http.RequestAborted);
        if (movement?.VideoUrl == null)
            return Results.NotFound("No video available for this movement");

        try
        {
            // For now, return the existing URL if it's already a signed URL,
            // or generate a new signed URL if needed
            var uri = new Uri(movement.VideoUrl);
            var blobName = uri.LocalPath.Trim('/').Split('/').Last();
            var signedUrl = await blobStorage.GetSignedUrlAsync(
                "movement-videos", blobName, 60, http.RequestAborted);

            return Results.Ok(new VideoUrlDto(signedUrl.ToString()));
        }
        catch (Exception)
        {
            // Return the original URL if we can't generate a signed URL
            return Results.Ok(new VideoUrlDto(movement.VideoUrl));
        }
    }

    private static async Task<IResult> EnrollStudentToPlan(
        EnrollStudentToPlanCommand cmd,
        ICommandHandler<EnrollStudentToPlanCommand, PlanEnrollmentDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(cmd, http.RequestAborted);
            return Results.Created($"/api/v1/plan-enrollments/{result.Id}", result);
        }
        catch (ArgumentException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status400BadRequest, "Invalid enrollment request");
        }
        catch (KeyNotFoundException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status404NotFound, "Enrollment resource not found");
        }
        catch (InvalidOperationException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status409Conflict, "Enrollment conflict");
        }
    }

    private static async Task<IResult> GetStudentPlanEnrollments(
        Guid studentId,
        IQueryHandler<GetStudentPlanEnrollmentsQuery, List<StudentPlanEnrollmentDto>> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new GetStudentPlanEnrollmentsQuery(studentId), http.RequestAborted);
            return Results.Ok(result);
        }
        catch (ArgumentException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status400BadRequest, "Invalid enrollment request");
        }
        catch (KeyNotFoundException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status404NotFound, "Enrollment resource not found");
        }
        catch (InvalidOperationException ex)
        {
            return EnrollmentProblem(ex, StatusCodes.Status409Conflict, "Enrollment conflict");
        }
    }

    private static async Task<IResult> PausePlanEnrollment(
        Guid id,
        ICommandHandler<PausePlanEnrollmentCommand, PlanEnrollmentLifecycleDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new PausePlanEnrollmentCommand(id), http.RequestAborted);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            return EnrollmentLifecycleProblem(ex, http.Request.Path);
        }
    }

    private static async Task<IResult> ResumePlanEnrollment(
        Guid id,
        ICommandHandler<ResumePlanEnrollmentCommand, PlanEnrollmentLifecycleDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new ResumePlanEnrollmentCommand(id), http.RequestAborted);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            return EnrollmentLifecycleProblem(ex, http.Request.Path);
        }
    }

    private static async Task<IResult> CompletePlanEnrollment(
        Guid id,
        ICommandHandler<CompletePlanEnrollmentCommand, PlanEnrollmentLifecycleDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new CompletePlanEnrollmentCommand(id), http.RequestAborted);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            return EnrollmentLifecycleProblem(ex, http.Request.Path);
        }
    }

    private static async Task<IResult> ArchivePlanEnrollment(
        Guid id,
        ICommandHandler<ArchivePlanEnrollmentCommand, PlanEnrollmentLifecycleDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new ArchivePlanEnrollmentCommand(id), http.RequestAborted);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            return EnrollmentLifecycleProblem(ex, http.Request.Path);
        }
    }

    private static async Task<IResult> SwapPlanEnrollment(
        Guid id,
        SwapPlanEnrollmentRequest request,
        ICommandHandler<SwapPlanEnrollmentCommand, PlanEnrollmentDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(
                new SwapPlanEnrollmentCommand(
                    id,
                    request.WorkoutPlanId,
                    request.SelectedTrainingDays,
                    request.StartDate),
                http.RequestAborted);
            return Results.Ok(result);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException)
        {
            return EnrollmentLifecycleProblem(ex, http.Request.Path);
        }
    }

    private static IResult EnrollmentLifecycleProblem(Exception exception, PathString instance)
    {
        var statusCode = exception switch
        {
            ArgumentException => StatusCodes.Status400BadRequest,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            PlanEnrollmentConflictException => StatusCodes.Status409Conflict,
            InvalidOperationException => StatusCodes.Status409Conflict,
            _ => throw exception
        };

        return Results.Problem(
            detail: exception.Message,
            instance: instance,
            statusCode: statusCode,
            title: statusCode switch
            {
                StatusCodes.Status400BadRequest => "Invalid enrollment request",
                StatusCodes.Status404NotFound => "Enrollment resource not found",
                _ => "Enrollment conflict"
            });
    }

    private static IResult EnrollmentProblem(Exception exception, int statusCode, string title)
    {
        return Results.Problem(
            detail: exception.Message,
            statusCode: statusCode,
            title: title);
    }
}

public sealed record SwapPlanEnrollmentRequest(
    Guid WorkoutPlanId,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays,
    DateOnly StartDate) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (WorkoutPlanId == Guid.Empty)
            yield return new ValidationResult("A workout plan id is required.", [nameof(WorkoutPlanId)]);
        if (SelectedTrainingDays?.Any(day => !Enum.IsDefined(day)) == true)
            yield return new ValidationResult("Only valid weekdays may be selected.", [nameof(SelectedTrainingDays)]);
        if (SelectedTrainingDays is not null && SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
        if (StartDate == default)
            yield return new ValidationResult("A start date is required.", [nameof(StartDate)]);
    }
}

public record VideoUrlDto(string VideoUrl);
