using Microsoft.Extensions.DependencyInjection;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Movements.Commands;
using BootyByBeighley.Application.Features.Movements.Queries;
using BootyByBeighley.Application.Features.Onboarding;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Application.Features.Onboarding.Queries;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.PlanEnrollment.Queries;
using BootyByBeighley.Application.Features.Users.Commands;
using BootyByBeighley.Application.Features.Users.Queries;
using BootyByBeighley.Application.Features.WorkoutLogging.Commands;
using BootyByBeighley.Application.Features.WorkoutLogging.Queries;
using BootyByBeighley.Application.Features.WorkoutScheduling.Queries;
using BootyByBeighley.Application.Features.WorkoutPlans.Commands;
using BootyByBeighley.Application.Features.WorkoutPlans.Queries;

namespace BootyByBeighley.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // User Commands
        services.AddScoped<ICommandHandler<RegisterStudentCommand, UserDto>, RegisterStudentCommandHandler>();
        services.AddScoped<ICommandHandler<LoginCommand, UserDto?>, LoginCommandHandler>();

        // User Queries
        services.AddScoped<IQueryHandler<GetStudentQuery, StudentDetailsDto?>, GetStudentQueryHandler>();
        services.AddScoped<IQueryHandler<GetCurrentUserQuery, CurrentUserDto?>, GetCurrentUserQueryHandler>();
        services.AddScoped<IQueryHandler<GetStudentsForCoachQuery, List<StudentRosterItemDto>>, GetStudentsForCoachQueryHandler>();

        // Workout Plan Commands
        services.AddScoped<ICommandHandler<CreateWorkoutPlanCommand, WorkoutPlanDto>, CreateWorkoutPlanCommandHandler>();
        services.AddScoped<ICommandHandler<PublishWorkoutPlanCommand, bool>, PublishWorkoutPlanCommandHandler>();
        services.AddScoped<ICommandHandler<AddWorkoutToPlanCommand, WorkoutDto>, AddWorkoutToPlanCommandHandler>();
        services.AddScoped<ICommandHandler<AddMovementToWorkoutCommand, WorkoutMovementDto>, AddMovementToWorkoutCommandHandler>();
        services.AddScoped<ICommandHandler<ReorderWorkoutCommand, bool>, ReorderWorkoutCommandHandler>();
        services.AddScoped<ICommandHandler<ReorderWorkoutMovementCommand, bool>, ReorderWorkoutMovementCommandHandler>();

        // Workout Plan Queries
        services.AddScoped<IQueryHandler<GetWorkoutPlanQuery, WorkoutPlanDetailDto?>, GetWorkoutPlanQueryHandler>();
        services.AddScoped<IQueryHandler<GetWorkoutPlansForCoachQuery, List<WorkoutPlanItemDto>>, GetWorkoutPlansForCoachQueryHandler>();

        // Movement Commands
        services.AddScoped<ICommandHandler<CreateMovementCommand, MovementDto>, CreateMovementCommandHandler>();
        services.AddScoped<ICommandHandler<UploadMovementVideoCommand, MovementVideoUploadDto>, UploadMovementVideoCommandHandler>();

        // Movement Queries
        services.AddScoped<IQueryHandler<GetMovementsQuery, List<MovementItemDto>>, GetMovementsQueryHandler>();

        // Onboarding Commands and Queries
        services.AddScoped<ICommandHandler<CreateMatchingRuleCommand, MatchingRuleDto>, CreateMatchingRuleCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateMatchingRuleCommand, MatchingRuleDto>, UpdateMatchingRuleCommandHandler>();
        services.AddScoped<ICommandHandler<DeactivateMatchingRuleCommand, bool>, DeactivateMatchingRuleCommandHandler>();
        services.AddScoped<ICommandHandler<SubmitOnboardingCommand, OnboardingSubmissionDto>, SubmitOnboardingCommandHandler>();
        services.AddScoped<ICommandHandler<AssignOnboardingReviewCommand, OnboardingReviewAssignmentDto>, AssignOnboardingReviewCommandHandler>();
        services.AddScoped<ICommandHandler<AcceptPhaseRecommendationCommand, PlanEnrollmentDto>, AcceptPhaseRecommendationCommandHandler>();
        services.AddScoped<IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>>, GetActiveQuestionnaireQueryHandler>();
        services.AddScoped<IQueryHandler<GetOnboardingStatusQuery, OnboardingStatusDto>, GetOnboardingStatusQueryHandler>();
        services.AddScoped<IQueryHandler<GetMatchingRulesQuery, List<MatchingRuleDto>>, GetMatchingRulesQueryHandler>();
        services.AddScoped<IQueryHandler<GetOnboardingReviewsQuery, List<OnboardingReviewDto>>, GetOnboardingReviewsQueryHandler>();

        // Plan Enrollment Commands
        services.AddScoped<ICommandHandler<EnrollStudentToPlanCommand, PlanEnrollmentDto>, EnrollStudentToPlanCommandHandler>();
        services.AddScoped<ICommandHandler<UpdateMyTrainingDaysCommand, PlanEnrollmentDto>, UpdateMyTrainingDaysCommandHandler>();
        services.AddScoped<ICommandHandler<PausePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>, PausePlanEnrollmentCommandHandler>();
        services.AddScoped<ICommandHandler<ResumePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>, ResumePlanEnrollmentCommandHandler>();
        services.AddScoped<ICommandHandler<CompletePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>, CompletePlanEnrollmentCommandHandler>();
        services.AddScoped<ICommandHandler<ArchivePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>, ArchivePlanEnrollmentCommandHandler>();
        services.AddScoped<ICommandHandler<SwapPlanEnrollmentCommand, PlanEnrollmentDto>, SwapPlanEnrollmentCommandHandler>();
        services.AddScoped<ICommandHandler<ProgressPlanEnrollmentCommand, PlanEnrollmentDto>, ProgressPlanEnrollmentCommandHandler>();

        // Plan Enrollment Queries
        services.AddScoped<IQueryHandler<GetStudentPlansQuery, List<StudentPlanDto>>, GetStudentPlansQueryHandler>();
        services.AddScoped<IQueryHandler<GetStudentPlanEnrollmentsQuery, List<StudentPlanEnrollmentDto>>, GetStudentPlanEnrollmentsQueryHandler>();
        services.AddScoped<IQueryHandler<GetPlanProgressionQuery, List<PlanProgressionDto>>, GetPlanProgressionQueryHandler>();

        // Workout Logging Commands
        services.AddScoped<ICommandHandler<LogWorkoutCompletionCommand, WorkoutLogEntryDto>, LogWorkoutCompletionCommandHandler>();
        services.AddScoped<ICommandHandler<MarkWorkoutMissedCommand, WorkoutLogEntryDto>, MarkWorkoutMissedCommandHandler>();
        services.AddScoped<ICommandHandler<SubmitWorkoutFeedbackCommand, WorkoutFeedbackDto>, SubmitWorkoutFeedbackCommandHandler>();

        // Workout Logging Queries
        services.AddScoped<IQueryHandler<GetStudentScheduleQuery, StudentScheduleDto>, GetStudentScheduleQueryHandler>();
        services.AddScoped<IQueryHandler<GetStudentWeekScheduleQuery, StudentWeekScheduleDto>, GetStudentWeekScheduleQueryHandler>();
        services.AddScoped<IQueryHandler<GetWorkoutExecutionQuery, WorkoutExecutionDto?>, GetWorkoutExecutionQueryHandler>();
        services.AddScoped<IQueryHandler<GetWorkoutHistoryQuery, List<WorkoutHistoryEntryDto>>, GetWorkoutHistoryQueryHandler>();
        services.AddScoped<IQueryHandler<GetStudentProgressQuery, StudentProgressDto>, GetStudentProgressQueryHandler>();
        services.AddScoped<IQueryHandler<GetRecentActivityQuery, List<ActivityItemDto>>, GetRecentActivityQueryHandler>();

        return services;
    }
}
