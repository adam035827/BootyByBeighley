using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.WorkoutPlans;

public class Workout : Entity
{
    public Guid WorkoutPlanId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int EstimatedDurationMinutes { get; private set; }
    public int Order { get; private set; }
    public DateTime CreatedAt { get; private set; }

    // Navigation property
    public IReadOnlyList<WorkoutMovement> Movements { get; private set; } = new List<WorkoutMovement>();

    private Workout() { }

    public static Workout Create(
        Guid workoutPlanId,
        string name,
        int order,
        int estimatedDurationMinutes,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Name is required", nameof(name));
        if (name.Length > 255)
            throw new ArgumentException("Name must not exceed 255 characters", nameof(name));
        if (estimatedDurationMinutes < 1 || estimatedDurationMinutes > 600)
            throw new ArgumentException("EstimatedDurationMinutes must be between 1 and 600", nameof(estimatedDurationMinutes));
        if (order < 0)
            throw new ArgumentException("Order must be non-negative", nameof(order));

        return new Workout
        {
            WorkoutPlanId = workoutPlanId,
            Name = name,
            Description = description,
            EstimatedDurationMinutes = estimatedDurationMinutes,
            Order = order,
            CreatedAt = DateTime.UtcNow
        };
    }

    public void AddMovement(
        Guid movementId,
        int prescribedSets,
        int prescribedReps,
        int? prescribedRestSeconds = null)
    {
        var movement = WorkoutMovement.Create(
            Id,
            movementId,
            Movements.Count,
            prescribedSets,
            prescribedReps,
            prescribedRestSeconds);
        var movements = Movements.ToList();
        movements.Add(movement);
        Movements = movements;
    }

    public void MoveMovement(Guid workoutMovementId, int direction)
    {
        var ordered = Movements.OrderBy(movement => movement.Order).ToList();
        var index = ordered.FindIndex(movement => movement.Id == workoutMovementId);
        if (index < 0)
            throw new InvalidOperationException("Movement was not found in this workout.");

        var target = index + direction;
        if (target < 0 || target >= ordered.Count)
            return;

        (ordered[index], ordered[target]) = (ordered[target], ordered[index]);
        for (var position = 0; position < ordered.Count; position++)
            ordered[position].SetOrder(position);

        Movements = ordered;
    }

    public void SetOrder(int order)
    {
        if (order < 0)
            throw new ArgumentException("Order must be non-negative", nameof(order));

        Order = order;
    }

    public static Workout Reconstitute(
        Guid id,
        Guid workoutPlanId,
        string name,
        string? description,
        int estimatedDurationMinutes,
        int order,
        IReadOnlyList<WorkoutMovement> movements,
        DateTime createdAt)
    {
        return new Workout
        {
            Id = id,
            WorkoutPlanId = workoutPlanId,
            Name = name,
            Description = description,
            EstimatedDurationMinutes = estimatedDurationMinutes,
            Order = order,
            Movements = movements.ToList(),
            CreatedAt = createdAt
        };
    }
}
