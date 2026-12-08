using Vetrino.Core.Safety;

namespace Vetrino.Core.Tests.Safety;

/// <summary>A change that records whether it was applied, for runner tests.</summary>
internal sealed class FakeChange(string target, ChangeCheck? check = null) : IChange
{
    public ChangeKind Kind => ChangeKind.DeleteFile;

    public string Target { get; } = target;

    /// <summary>Result of the next checks, in order; the last one repeats.</summary>
    public Queue<ChangeCheck> Checks { get; } = new([check ?? ChangeCheck.Ready]);

    public Exception? Failure { get; init; }

    public int ApplyCount { get; private set; }

    public ChangeCheck Check() => Checks.Count > 1 ? Checks.Dequeue() : Checks.Peek();

    public string? Apply()
    {
        ApplyCount++;
        if (Failure is not null)
        {
            throw Failure;
        }

        return "done " + Target;
    }
}

/// <summary>A prompt with a fixed answer that remembers what it was shown.</summary>
internal sealed class FakePrompt(bool answer) : IConfirmationPrompt
{
    public int Calls { get; private set; }

    public IReadOnlyList<PlannedChange> Shown { get; private set; } = [];

    public bool Confirm(string title, IReadOnlyList<PlannedChange> changes)
    {
        Calls++;
        Shown = changes;
        return answer;
    }
}
