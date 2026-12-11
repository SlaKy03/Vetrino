using Vetrino.Core.Localization;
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
    private readonly LogStamp _stamp;

    public ActionRunner(IActionLog log, IConfirmationPrompt prompt, TimeProvider? time = null, LogStamp? stamp = null)
    {
        _stamp = stamp ?? LogStamp.Current;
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
                _time.GetLocalNow(), runId, plan.Title, mode, change.Kind, change.Target, outcome, detail, _stamp.User, _stamp.Computer, _stamp.Version));
        }

        var anyReady = preview.Any(p => p.Check.IsReady);
        var confirmed = mode == ExecutionMode.Apply && anyReady && _prompt.Confirm(plan.Title, preview);

        var failed = false;
        var index = 0;
        try
        {
            for (; index < preview.Count; index++)
            {
                var (change, check) = preview[index];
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
                else if (failed && plan.StopsAtFirstFailure && !IsRestore(change))
                {
                    Record(change, ChangeOutcome.Blocked, Text.Get(TextKeys.SafetyReasonEarlierStepFailed));
                }
                else
                {
                    failed |= Execute(change, Record) == ChangeOutcome.Failed;
                }
            }
        }
        catch when (confirmed)
        {
            // The log could not be written, so the run stops here. What the plan stopped is still started again.
            PutBack(preview.Skip(index + 1).Select(p => p.Change));
            throw;
        }

        return new RunReport(plan.Title, mode, results);
    }

    private static bool IsRestore(IChange change) => change is IRestoreStep { PutsBack: true };

    // Best effort and silent: the run is already failing with the reason that matters, and the log is the thing that broke.
    private static void PutBack(IEnumerable<IChange> remaining)
    {
        foreach (var change in remaining.Where(IsRestore))
        {
            try
            {
                if (ActionPlan.SafeCheck(change).IsReady)
                {
                    change.Apply();
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Nothing more can be done for this step; the next ones are still tried.
            }
        }
    }

    private static ChangeOutcome Execute(IChange change, Action<IChange, ChangeOutcome, string?> record)
    {
        // The system may have changed since the user saw the list: check again.
        var recheck = ActionPlan.SafeCheck(change);
        if (!recheck.IsReady)
        {
            record(change, recheck.SkipOutcome!.Value, recheck.Reason);
            return recheck.SkipOutcome!.Value;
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
        return outcome;
    }
}
