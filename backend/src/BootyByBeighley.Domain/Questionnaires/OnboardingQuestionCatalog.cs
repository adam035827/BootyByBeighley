namespace BootyByBeighley.Domain.Questionnaires;

public static class OnboardingQuestionCatalog
{
    public const string FitnessLevel = "fitness_level";
    public const string PrimaryGoal = "primary_goal";
    public const string TrainingFrequency = "training_frequency";
    public const string Limitations = "limitations";
    public const string Equipment = "equipment";

    public static IReadOnlyList<OnboardingQuestionDefinition> Questions { get; } =
    [
        new(1, FitnessLevel, "Current fitness/experience level", ["Beginner", "Intermediate", "Advanced"]),
        new(2, PrimaryGoal, "Primary goal", ["Tone up", "Lose weight", "Build strength", "Improve endurance"]),
        new(3, TrainingFrequency, "How many days per week can you train?", ["2", "3", "4", "5"]),
        new(4, Limitations, "Any injuries or limitations?", ["None", "Upper body", "Lower body", "Back", "Multiple"]),
        new(5, Equipment, "Equipment available", ["No equipment", "Resistance bands", "Dumbbells", "Full gym"])
    ];

    public static OnboardingQuestionDefinition? FindByKey(string key) =>
        Questions.FirstOrDefault(question => question.Key == key);
}

public sealed record OnboardingQuestionDefinition(
    int QuestionNumber,
    string Key,
    string Question,
    IReadOnlyList<string> Options);
