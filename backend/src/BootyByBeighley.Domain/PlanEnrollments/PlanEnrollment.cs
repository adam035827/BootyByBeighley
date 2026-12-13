using System.Text.Json;
using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.PlanEnrollments;

public class PlanEnrollment : Entity
{
    public Guid UserId { get; private set; }
    public Guid WorkoutPlanId { get; private set; }
    public Guid? ProgressedFromEnrollmentId { get; private set; }
    public Guid? ProgressionOperationId { get; private set; }
    public PlanProgressionChoice? ProgressionChoice { get; private set; }
    public DateTime EnrolledAt { get; private set; }
    public DateTime StartDate { get; private set; }
    public DateTime PlannedEndDate { get; private set; }
    public string SelectedTrainingDays { get; private set; } = string.Empty; // JSON array of DayOfWeek
    public PlanEnrollmentStatus Status { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    private PlanEnrollment() { }

    public static PlanEnrollment Create(
        Guid userId,
        Guid workoutPlanId,
        List<DayOfWeek> selectedTrainingDays,
        int durationWeeks,
        DateTime? startDate = null)
    {
        if (selectedTrainingDays == null || selectedTrainingDays.Count == 0)
            throw new ArgumentException("SelectedTrainingDays cannot be empty", nameof(selectedTrainingDays));
        if (durationWeeks < 1)
            throw new ArgumentException("DurationWeeks must be positive", nameof(durationWeeks));

        var enrollmentDate = startDate ?? DateTime.UtcNow;
        if (enrollmentDate.Kind != DateTimeKind.Utc)
            throw new ArgumentException("StartDate must be UTC", nameof(startDate));

        var selectedDaysJson = System.Text.Json.JsonSerializer.Serialize(selectedTrainingDays);

        return new PlanEnrollment
        {
            UserId = userId,
            WorkoutPlanId = workoutPlanId,
            EnrolledAt = enrollmentDate,
            StartDate = enrollmentDate,
            PlannedEndDate = enrollmentDate.AddDays(durationWeeks * 7),
            SelectedTrainingDays = selectedDaysJson,
            Status = PlanEnrollmentStatus.Active,
            CompletedAt = null
        };
    }

    public static PlanEnrollment Reconstitute(
        Guid id,
        Guid userId,
        Guid workoutPlanId,
        DateTime enrolledAt,
        DateTime startDate,
        DateTime plannedEndDate,
        string selectedTrainingDays,
        PlanEnrollmentStatus status,
        DateTime? completedAt)
    {
        return new PlanEnrollment
        {
            Id = id,
            UserId = userId,
            WorkoutPlanId = workoutPlanId,
            EnrolledAt = enrolledAt,
            StartDate = startDate,
            PlannedEndDate = plannedEndDate,
            SelectedTrainingDays = selectedTrainingDays,
            Status = status,
            CompletedAt = completedAt
        };
    }

    public IReadOnlyList<DayOfWeek> GetSelectedTrainingDays()
    {
        return JsonSerializer.Deserialize<List<DayOfWeek>>(SelectedTrainingDays) ?? [];
    }

    public int? GetScheduledWorkoutIndex(DateOnly scheduledDate, int workoutCount)
    {
        if (workoutCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(workoutCount));

        var trainingDays = GetSelectedTrainingDays().ToHashSet();
        var startDate = DateOnly.FromDateTime(StartDate);
        var plannedEndDate = DateOnly.FromDateTime(PlannedEndDate);
        if (scheduledDate < startDate ||
            scheduledDate > plannedEndDate ||
            !trainingDays.Contains(scheduledDate.DayOfWeek))
            return null;

        var occurrenceCount = 0;
        for (var date = startDate; date <= scheduledDate; date = date.AddDays(1))
        {
            if (trainingDays.Contains(date.DayOfWeek))
                occurrenceCount++;
        }

        return (occurrenceCount - 1) % workoutCount;
    }

    public DateOnly? GetNextTrainingDate(DateOnly fromDate)
    {
        var trainingDays = GetSelectedTrainingDays().ToHashSet();
        if (trainingDays.Count == 0)
            throw new InvalidOperationException("The plan enrollment has no selected training days.");

        var startDate = DateOnly.FromDateTime(StartDate);
        var plannedEndDate = DateOnly.FromDateTime(PlannedEndDate);
        var candidate = fromDate < startDate ? startDate : fromDate;
        while (candidate <= plannedEndDate && !trainingDays.Contains(candidate.DayOfWeek))
            candidate = candidate.AddDays(1);

        return candidate <= plannedEndDate ? candidate : null;
    }

    public bool HasSameSchedule(
        IReadOnlyCollection<DayOfWeek> selectedTrainingDays,
        int durationWeeks,
        DateTime startDate)
    {
        if (durationWeeks < 1)
            throw new ArgumentOutOfRangeException(nameof(durationWeeks));

        var selectedDays = GetSelectedTrainingDays();
        return StartDate == startDate &&
               PlannedEndDate == startDate.AddDays(durationWeeks * 7) &&
               selectedDays.Count == selectedTrainingDays.Count &&
               selectedDays.ToHashSet().SetEquals(selectedTrainingDays);
    }

    public void Revise(
        IReadOnlyCollection<DayOfWeek> selectedTrainingDays,
        int durationWeeks,
        DateTime startDate)
    {
        if (Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active plan enrollment can be revised.");
        if (selectedTrainingDays.Count == 0)
            throw new ArgumentException("SelectedTrainingDays cannot be empty", nameof(selectedTrainingDays));
        if (durationWeeks < 1)
            throw new ArgumentException("DurationWeeks must be positive", nameof(durationWeeks));
        if (startDate.Kind != DateTimeKind.Utc)
            throw new ArgumentException("StartDate must be UTC", nameof(startDate));

        SelectedTrainingDays = JsonSerializer.Serialize(selectedTrainingDays);
        StartDate = startDate;
        PlannedEndDate = startDate.AddDays(durationWeeks * 7);
        CompletedAt = null;
    }

    public void Pause()
    {
        if (Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active plan enrollment can be paused.");

        Status = PlanEnrollmentStatus.Paused;
    }

    public void Resume()
    {
        Resume(DateTime.UtcNow);
    }

    public void Resume(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("The current time must be UTC.", nameof(utcNow));
        if (Status != PlanEnrollmentStatus.Paused)
            throw new InvalidOperationException("Only a paused plan enrollment can be resumed.");
        if (DateOnly.FromDateTime(PlannedEndDate) < DateOnly.FromDateTime(utcNow))
            throw new InvalidOperationException("An expired plan enrollment cannot be resumed.");

        Status = PlanEnrollmentStatus.Active;
    }

    public void MarkProgression(
        Guid sourceEnrollmentId,
        Guid operationId,
        PlanProgressionChoice choice)
    {
        if (sourceEnrollmentId == Guid.Empty)
            throw new ArgumentException("A source enrollment id is required.", nameof(sourceEnrollmentId));
        if (operationId == Guid.Empty)
            throw new ArgumentException("A progression operation id is required.", nameof(operationId));
        if (!Enum.IsDefined(choice))
            throw new ArgumentException("A valid progression choice is required.", nameof(choice));

        ProgressedFromEnrollmentId = sourceEnrollmentId;
        ProgressionOperationId = operationId;
        ProgressionChoice = choice;
    }

    public void Complete()
    {
        if (Status is not (PlanEnrollmentStatus.Active or PlanEnrollmentStatus.Paused))
            throw new InvalidOperationException("Only an active or paused plan enrollment can be completed.");

        Status = PlanEnrollmentStatus.Completed;
        CompletedAt = DateTime.UtcNow;
    }

    public void Archive()
    {
        if (Status is not (PlanEnrollmentStatus.Active or PlanEnrollmentStatus.Paused))
            throw new InvalidOperationException("Only an active or paused plan enrollment can be archived.");

        Status = PlanEnrollmentStatus.Archived;
    }
}
