using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.Questionnaires;
using PlanEnrollmentEntity = BootyByBeighley.Domain.PlanEnrollments.PlanEnrollment;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record SubmitOnboardingCommand(
    Guid StudentId,
    Guid OperationId,
    [Required, MinLength(1)] Dictionary<string, string> Answers,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays) : ICommand<OnboardingSubmissionDto>;

public sealed record OnboardingSubmissionDto(
    Guid SubmissionId,
    Guid OperationId,
    DateTime AnsweredAt,
    List<Guid> ResponseIds,
    bool RequiresCoachReview,
    bool RequiresStudentAcceptance,
    MatchedPlanDto? MatchedPlan,
    PlanEnrollmentDto? Enrollment);

public sealed record MatchedPlanDto(
    Guid Id,
    string Name,
    int TrainingFrequencyDaysPerWeek);

public sealed class SubmitOnboardingCommandHandler(
    IQuestionnaireRepository questionnaireRepository,
    IMatchingRuleRepository ruleRepository,
    IWorkoutPlanRepository planRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutLogRepository workoutLogRepository,
    IUserRepository userRepository,
    IOnboardingRepository onboardingRepository)
    : ICommandHandler<SubmitOnboardingCommand, OnboardingSubmissionDto>
{
    public async Task<OnboardingSubmissionDto> ExecuteAsync(
        SubmitOnboardingCommand command,
        CancellationToken ct)
    {
        await ValidateStudentAsync(command.StudentId, userRepository, ct);
        ValidateRequest(command);
        var existingSubmission = await onboardingRepository.GetByOperationIdAsync(
            command.StudentId,
            command.OperationId,
            ct);
        if (existingSubmission is not null)
            return await ReplayAsync(existingSubmission, command, ct);

        var activeQuestions = await questionnaireRepository.GetActiveAsync(ct);
        var questionsByNumber = activeQuestions.ToDictionary(question => question.QuestionNumber);
        foreach (var definition in OnboardingQuestionCatalog.Questions)
        {
            if (!questionsByNumber.TryGetValue(definition.QuestionNumber, out var question) ||
                question.IsActive == false ||
                question.Question != definition.Question)
                throw new InvalidOperationException("The onboarding questionnaire is not configured correctly.");

            var answer = command.Answers[definition.Key];
            if (!definition.Options.Contains(answer, StringComparer.Ordinal))
                throw new ArgumentException($"'{answer}' is not a valid answer for '{definition.Key}'.", nameof(command.Answers));
        }

        var frequency = int.Parse(
            command.Answers[OnboardingQuestionCatalog.TrainingFrequency],
            System.Globalization.CultureInfo.InvariantCulture);
        if (command.SelectedTrainingDays.Count != frequency)
            throw new ArgumentException(
                $"The selected training day count must equal the selected frequency of {frequency}.",
                nameof(command.SelectedTrainingDays));

        var submittedAt = DateTime.UtcNow;
        var latestMatched = await onboardingRepository.GetLatestMatchedAsync(command.StudentId, ct);
        PlanEnrollmentEntity? priorEnrollment = null;
        if (latestMatched?.EnrollmentId is Guid enrollmentId)
            priorEnrollment = await enrollmentRepository.GetByIdAsync(enrollmentId, ct);

        var submission = OnboardingSubmission.Create(
            command.StudentId,
            command.OperationId,
            JsonSerializer.Serialize(command.Answers),
            JsonSerializer.Serialize(command.SelectedTrainingDays),
            submittedAt,
            priorEnrollment?.Id);
        var responses = OnboardingQuestionCatalog.Questions
            .Select(definition => QuestionnaireResponse.Create(
                submission.Id,
                command.StudentId,
                questionsByNumber[definition.QuestionNumber].Id,
                command.Answers[definition.Key],
                submittedAt))
            .ToList();

        var rules = await ruleRepository.GetActiveByPriorityAsync(ct);
        Domain.WorkoutPlans.WorkoutPlan? matchedPlan = null;
        Guid? matchedRuleId = null;
        foreach (var rule in rules.OrderBy(rule => rule.Priority))
        {
            Dictionary<string, string>? conditions;
            try
            {
                conditions = JsonSerializer.Deserialize<Dictionary<string, string>>(rule.RuleDefinition);
            }
            catch (JsonException)
            {
                continue;
            }

            if (conditions is null || conditions.Count == 0 ||
                !conditions.All(condition => command.Answers.TryGetValue(condition.Key, out var answer) &&
                    string.Equals(answer, condition.Value, StringComparison.Ordinal)))
                continue;

            var candidatePlan = await planRepository.GetByIdAsync(rule.TargetWorkoutPlanId, ct);
            if (candidatePlan is not { IsPublished: true } ||
                candidatePlan.TrainingFrequencyDaysPerWeek != frequency)
                continue;

            matchedPlan = candidatePlan;
            matchedRuleId = rule.Id;
            break;
        }

        var isPhaseRetake = priorEnrollment?.Status == PlanEnrollmentStatus.Active &&
            DateOnly.FromDateTime(priorEnrollment.PlannedEndDate).DayNumber -
                DateOnly.FromDateTime(submittedAt).DayNumber is >= 0 and <= 14;
        if (isPhaseRetake)
        {
            submission.RequestPhaseCoachApproval(matchedPlan?.Id, matchedRuleId);
            await onboardingRepository.SaveSubmissionAsync(
                submission,
                responses,
                null,
                null,
                null,
                null,
                ct);

            return new OnboardingSubmissionDto(
                submission.Id,
                submission.OperationId,
                submittedAt,
                responses.Select(response => response.Id).ToList(),
                true,
                false,
                matchedPlan is null
                    ? null
                    : new MatchedPlanDto(
                        matchedPlan.Id,
                        matchedPlan.Name,
                        matchedPlan.TrainingFrequencyDaysPerWeek),
                null);
        }

        PlanEnrollmentEntity? enrollmentToAdd = null;
        PlanEnrollmentEntity? enrollmentToRevise = null;
        PlanEnrollmentEntity? enrollmentToArchive = null;
        PlanEnrollmentEntity? replacementEnrollment = null;
        PlanEnrollmentEntity? currentEnrollment = null;

        if (matchedPlan is null)
        {
            if (priorEnrollment?.Status == PlanEnrollmentStatus.Active)
            {
                priorEnrollment.Archive();
                enrollmentToArchive = priorEnrollment;
            }
        }
        else
        {
            var ownedEnrollment = priorEnrollment is { Status: PlanEnrollmentStatus.Active } &&
                priorEnrollment.WorkoutPlanId == matchedPlan.Id
                    ? priorEnrollment
                    : null;

            if (priorEnrollment is { Status: PlanEnrollmentStatus.Active } &&
                priorEnrollment.WorkoutPlanId != matchedPlan.Id)
            {
                priorEnrollment.Archive();
                enrollmentToArchive = priorEnrollment;
            }

            currentEnrollment = ownedEnrollment ?? await enrollmentRepository.GetActiveByStudentAndPlanAsync(
                command.StudentId,
                matchedPlan.Id,
                ct);
            if (currentEnrollment is null)
            {
                currentEnrollment = PlanEnrollmentEntity.Create(
                    command.StudentId,
                    matchedPlan.Id,
                    command.SelectedTrainingDays,
                    matchedPlan.DurationWeeks,
                    DateOnly.FromDateTime(submittedAt).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                enrollmentToAdd = currentEnrollment;
            }
            else if (!currentEnrollment.GetSelectedTrainingDays().ToHashSet().SetEquals(command.SelectedTrainingDays))
            {
                if (currentEnrollment.Id != priorEnrollment?.Id)
                    throw new InvalidOperationException(
                        "The matched plan already has an active coach assignment with different training days.");

                var today = DateOnly.FromDateTime(submittedAt);
                var hasLogs = await workoutLogRepository.HasLogsForEnrollmentAsync(currentEnrollment.Id, ct);
                if (hasLogs || DateOnly.FromDateTime(currentEnrollment.StartDate) < today)
                {
                    enrollmentToArchive = currentEnrollment;
                    currentEnrollment.Archive();
                    currentEnrollment = PlanEnrollmentEntity.Create(
                        command.StudentId,
                        matchedPlan.Id,
                        command.SelectedTrainingDays,
                        matchedPlan.DurationWeeks,
                        today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
                    replacementEnrollment = currentEnrollment;
                }
                else
                {
                    currentEnrollment.Revise(
                        command.SelectedTrainingDays,
                        matchedPlan.DurationWeeks,
                        currentEnrollment.StartDate);
                    enrollmentToRevise = currentEnrollment;
                }
            }

            submission.MarkMatched(matchedPlan.Id, currentEnrollment.Id, matchedRuleId);
        }

        await onboardingRepository.SaveSubmissionAsync(
            submission,
            responses,
            enrollmentToAdd,
            enrollmentToRevise,
            enrollmentToArchive,
            replacementEnrollment,
            ct);

        return new OnboardingSubmissionDto(
            submission.Id,
            submission.OperationId,
            submittedAt,
            responses.Select(response => response.Id).ToList(),
            matchedPlan is null,
            false,
            matchedPlan is null
                ? null
                : new MatchedPlanDto(
                    matchedPlan.Id,
                    matchedPlan.Name,
                    matchedPlan.TrainingFrequencyDaysPerWeek),
            currentEnrollment is null ? null : ToDto(currentEnrollment));
    }

    private async Task<OnboardingSubmissionDto> ReplayAsync(
        OnboardingSubmission existing,
        SubmitOnboardingCommand command,
        CancellationToken ct)
    {
        var originalAnswers = JsonSerializer.Deserialize<Dictionary<string, string>>(existing.AnswersJson) ?? [];
        var originalDays = JsonSerializer.Deserialize<List<DayOfWeek>>(existing.SelectedTrainingDaysJson) ?? [];
        if (!originalAnswers.OrderBy(pair => pair.Key).SequenceEqual(
                command.Answers.OrderBy(pair => pair.Key)) ||
            !originalDays.ToHashSet().SetEquals(command.SelectedTrainingDays))
        {
            throw new InvalidOperationException("The operation id belongs to a different onboarding submission.");
        }

        Domain.WorkoutPlans.WorkoutPlan? matchedPlan = null;
        PlanEnrollmentEntity? enrollment = null;
        if (existing.MatchedPlanId is Guid matchedPlanId)
            matchedPlan = await planRepository.GetByIdAsync(matchedPlanId, ct);
        if (existing.EnrollmentId is Guid enrollmentId)
            enrollment = await enrollmentRepository.GetByIdAsync(enrollmentId, ct);

        return new OnboardingSubmissionDto(
            existing.Id,
            existing.OperationId,
            existing.SubmittedAt,
            await onboardingRepository.GetResponseIdsAsync(existing.Id, ct),
            existing.Status is OnboardingSubmissionStatus.CoachReview or
                OnboardingSubmissionStatus.PhaseCoachApproval,
            existing.Status == OnboardingSubmissionStatus.PhaseStudentAcceptance,
            matchedPlan is null
                ? null
                : new MatchedPlanDto(
                    matchedPlan.Id,
                    matchedPlan.Name,
                    matchedPlan.TrainingFrequencyDaysPerWeek),
            enrollment is null ? null : ToDto(enrollment));
    }

    private static void ValidateRequest(SubmitOnboardingCommand command)
    {
        if (command.OperationId == Guid.Empty)
            throw new ArgumentException("An operation id is required.", nameof(command.OperationId));
        if (command.Answers is null || command.Answers.Count != OnboardingQuestionCatalog.Questions.Count)
            throw new ArgumentException("All onboarding questions must be answered.", nameof(command.Answers));
        foreach (var definition in OnboardingQuestionCatalog.Questions)
            if (!command.Answers.TryGetValue(definition.Key, out var answer) || string.IsNullOrWhiteSpace(answer))
                throw new ArgumentException($"An answer is required for '{definition.Key}'.", nameof(command.Answers));

        if (command.SelectedTrainingDays is null || command.SelectedTrainingDays.Count == 0)
            throw new ArgumentException("At least one training day is required.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Any(day => !Enum.IsDefined(day)))
            throw new ArgumentException("Only valid weekdays may be selected.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Distinct().Count() != command.SelectedTrainingDays.Count)
            throw new ArgumentException("Selected training days must be distinct.", nameof(command.SelectedTrainingDays));
    }

    private static async Task ValidateStudentAsync(
        Guid studentId,
        IUserRepository userRepository,
        CancellationToken ct)
    {
        var student = await userRepository.GetByIdAsync(studentId, ct)
            ?? throw new KeyNotFoundException("The student was not found.");
        if (student.Role != UserRole.Student)
            throw new ArgumentException("Onboarding can only be submitted by a student.", nameof(studentId));
    }

    private static PlanEnrollmentDto ToDto(PlanEnrollmentEntity enrollment) => new(
        enrollment.Id,
        enrollment.UserId,
        enrollment.WorkoutPlanId,
        enrollment.StartDate,
        enrollment.PlannedEndDate,
        enrollment.GetSelectedTrainingDays().ToList(),
        enrollment.Status.ToString());
}
