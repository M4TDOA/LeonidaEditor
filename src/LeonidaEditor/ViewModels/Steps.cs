namespace LeonidaEditor.ViewModels;

public enum StepState
{
    Upcoming,
    Current,
    Done,
}

/// <summary>One step of the Connect → Download → Edit → Send back flow.</summary>
public sealed class StepItem(int number, string title) : ObservableObject
{
    private StepState _state;

    public int Number { get; } = number;

    public string Title { get; } = title;

    public bool IsLast { get; init; }

    public StepState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsDone));
                OnPropertyChanged(nameof(IsCurrent));
                OnPropertyChanged(nameof(AccessibleName));
            }
        }
    }

    public bool IsDone => State == StepState.Done;

    public bool IsCurrent => State == StepState.Current;

    public string AccessibleName => $"Step {Number}, {Title}, " + State switch
    {
        StepState.Done => "done",
        StepState.Current => "current step",
        _ => "not started",
    };

    public static List<StepItem> Create(params string[] titles) =>
        titles.Select((t, i) => new StepItem(i + 1, t) { IsLast = i == titles.Length - 1 }).ToList();

    /// <summary>Marks steps before <paramref name="current"/> (1-based) done and it current.</summary>
    public static void Advance(IEnumerable<StepItem> steps, int current)
    {
        foreach (var step in steps)
        {
            step.State = step.Number < current ? StepState.Done
                : step.Number == current ? StepState.Current
                : StepState.Upcoming;
        }
    }
}
