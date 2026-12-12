using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.WorkoutPlans;

public class WorkoutPlan : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Difficulty Difficulty { get; private set; }
    public int DurationWeeks { get; private set; }
    public int TrainingFrequencyDaysPerWeek { get; private set; }
    public Guid? NextPhasePlanId { get; private set; }
    public bool IsPublished { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    // Navigation property
    public IReadOnlyList<Workout> Workouts { get; private set; } = new List<Workout>();

    private WorkoutPlan() { }

    public static WorkoutPlan Create(
        string name,
        Difficulty difficulty,
        int durationWeeks,
        int trainingFrequencyDaysPerWeek,
        string? description = null,
        Guid? nextPhasePlanId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required", nameof(name));
        if (name.Length > 255)
            throw new ArgumentException("Name must not exceed 255 characters", nameof(name));
        if (durationWeeks < 1 || durationWeeks > 52)
            throw new ArgumentException("DurationWeeks must be between 1 and 52", nameof(durationWeeks));
        if (trainingFrequencyDaysPerWeek < 2 || trainingFrequencyDaysPerWeek > 5)
            throw new ArgumentException("TrainingFrequencyDaysPerWeek must be between 2 and 5", nameof(trainingFrequencyDaysPerWeek));

        return new WorkoutPlan
        {
            Name = name,
            Description = description,
            Difficulty = difficulty,
            DurationWeeks = durationWeeks,
            TrainingFrequencyDaysPerWeek = trainingFrequencyDaysPerWeek,
            NextPhasePlanId = nextPhasePlanId,
            IsPublished = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public static WorkoutPlan Reconstitute(
        Guid id,
        string name,
        string? description,
        Difficulty difficulty,
        int durationWeeks,
        int trainingFrequencyDaysPerWeek,
        Guid? nextPhasePlanId,
        IReadOnlyList<Workout> workouts,
        bool isPublished,
        DateTime createdAt,
        DateTime updatedAt)
    {
        if (isPublished && (workouts.Count == 0 || workouts.Any(workout => workout.Movements.Count == 0)))
            throw new InvalidOperationException("A published workout plan must contain at least one complete workout.");

        return new WorkoutPlan
        {
            Id = id,
            Name = name,
            Description = description,
            Difficulty = difficulty,
            DurationWeeks = durationWeeks,
            TrainingFrequencyDaysPerWeek = trainingFrequencyDaysPerWeek,
            NextPhasePlanId = nextPhasePlanId,
            Workouts = workouts.ToList(),
            IsPublished = isPublished,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };
    }

    public Workout AddWorkout(string name, int estimatedDurationMinutes, string? description = null)
    {
        if (IsPublished)
            throw new InvalidOperationException("Published plans cannot be modified.");

        var workout = Workout.Create(Id, name, Workouts.Count, estimatedDurationMinutes, description);
        var workouts = Workouts.ToList();
        workouts.Add(workout);
        Workouts = workouts;
        UpdatedAt = DateTime.UtcNow;
        return workout;
    }

    public void MoveWorkout(Guid workoutId, int direction)
    {
        if (IsPublished)
            throw new InvalidOperationException("Published plans cannot be reordered.");

        var ordered = Workouts.OrderBy(workout => workout.Order).ToList();
        var index = ordered.FindIndex(workout => workout.Id == workoutId);
        if (index < 0)
            throw new InvalidOperationException("Workout was not found in this plan.");

        var target = index + direction;
        if (target < 0 || target >= ordered.Count)
            return;

        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        ReorderWorkouts(ordered);
    }

    public void Publish()
    {
        if (Workouts.Count == 0 || Workouts.Any(workout => workout.Movements.Count == 0))
            throw new InvalidOperationException("Every workout plan must contain at least one workout with at least one movement before it can be published.");

        IsPublished = true;
        UpdatedAt = DateTime.UtcNow;
    }

    private void ReorderWorkouts(IReadOnlyList<Workout> ordered)
    {
        for (var index = 0; index < ordered.Count; index++)
            ordered[index].SetOrder(index);

        Workouts = ordered.ToList();
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetNextPhase(Guid? nextPlanId)
    {
        NextPhasePlanId = nextPlanId;
        UpdatedAt = DateTime.UtcNow;
    }
}
