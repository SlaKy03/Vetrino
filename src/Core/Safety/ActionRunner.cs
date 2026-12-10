using Vetrino.Core.Safety.Logging;

namespace Vetrino.Core.Safety;

/// <summary>
/// The only way to run changes. It applies the same rules to every action:
/// simulation touches nothing, a real run asks for confirmation after showing
/// the full list, every change is checked again right before it runs, and
/// every outcome is written to the action log.
/// </summary>
public sealed class ActionRunner
{
    private readonly IActionLog _log;
    private readonly IConfirmationPrompt _prompt;
    private readonly TimeProvider _time;

    public ActionRunner(IActionLog log, IConfirmationPrompt prompt, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(prompt);

        _log = log;
        _prompt = prompt;
        _time = time ?? TimeProvider.System;
    }

    public RunReport Run(ActionPlan plan, ExecutionMode mode)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var runId = Guid.NewGuid().ToString("N")[..12];
        var preview = plan.Preview();
        var results = new List<ChangeResult>(preview.Count);

        void Record(IChange change, ChangeOutcome outcome, string? detail)
        {
            results.Add(new ChangeResult(change.Kind, change.Target, outcome, detail));
            _log.Write(new ActionLogEntry(
                _time.GetLocalNow(), runId, plan.Title, mode, change.Kind, change.Target, outcome, detail));
        }

        var anyReady = preview.Any(p => p.Check.IsReady);
        var confirmed = mode == ExecutionMode.Apply && anyReady && _prompt.Confirm(plan.Title, preview);

        foreach (var (change, check) in preview)
        {
            if (!check.IsReady)
            {
                Record(change, check.SkipOutcome!.Value, check.Reason);
            }
            else if (mode == ExecutionMode.Simulate)
            {
                Record(change, ChangeOutcome.Simulated, null);
            }
            else if (!confirmed)
            {
                Record(change, ChangeOutcome.Cancelled, null);
            }
            else
            {
                Execute(change, Record);
            }
        }

        return new RunReport(plan.Title, mode, results);
    }

    private static void Execute(IChange change, Action<IChange, ChangeOutcome, string?> record)
    {
        // The system may have changed since the user saw the list: check again.
        var recheck = ActionPlan.SafeCheck(change);
        if (!recheck.IsReady)
        {
            record(change, recheck.SkipOutcome!.Value, recheck.Reason);
            return;
        }

        ChangeOutcome outcome;
        string? detail;
        try
        {
            detail = change.Apply();
            outcome = ChangeOutcome.Applied;
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            outcome = ChangeOutcome.Failed;
        }

        // Recorded outside the try: a log that cannot be written stops the run instead of
        // being reported as a failure of a change that was in fact made.
        record(change, outcome, detail);
    }
}
