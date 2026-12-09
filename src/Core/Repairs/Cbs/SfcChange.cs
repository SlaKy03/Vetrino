using Vetrino.Core.Localization;
using Vetrino.Core.Safety;

namespace Vetrino.Core.Repairs.Cbs;

/// <summary>
/// The System File Checker run, followed by a summary read from <c>CBS.log</c>: which files were repaired
/// and which could not be. The summary only reads the log. A log that cannot be read never makes the run fail.
/// </summary>
public sealed class SfcChange : IChange
{
    private const int MaxNames = 10;

    private readonly CommandChange _command;
    private readonly ICbsLogReader _log;
    private readonly TimeProvider _time;

    internal SfcChange(CommandChange command, ICbsLogReader log, TimeProvider time)
    {
        _command = command;
        _log = log;
        _time = time;
    }

    public ChangeKind Kind => _command.Kind;

    public string Target => _command.Target;

    public ChangeCheck Check() => _command.Check();

    public string? Apply()
    {
        // The log time is local; start a little earlier in case the clock and the file differ by a second.
        var start = _time.GetLocalNow().DateTime.AddSeconds(-2);
        string? detail;
        try
        {
            detail = _command.Apply();
        }
        catch (InvalidOperationException ex) when (ex.InnerException is null)
        {
            // SFC ended with an error code. When it found files it could not repair, the log says which:
            // that is the most useful part of the result, so it goes with the failure too.
            throw new InvalidOperationException($"{ex.Message} {Describe(start)}".TrimEnd(), ex);
        }

        return $"{detail} {Describe(start)}".TrimEnd();
    }

    private string Describe(DateTime start)
    {
        try
        {
            var summary = CbsLogParser.Parse(_log.ReadSince(start));
            return Format(summary);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Text.Format(TextKeys.CbsUnreadable, ex.Message);
        }
    }

    internal static string Format(CbsSummary summary)
    {
        if (summary.IsEmpty)
        {
            return Text.Get(TextKeys.CbsNothingListed);
        }

        var parts = new List<string>();
        if (summary.Repaired.Count > 0)
        {
            parts.Add(Text.Format(TextKeys.CbsRepaired, summary.Repaired.Count, Names(summary.Repaired)));
        }

        if (summary.NotRepaired.Count > 0)
        {
            parts.Add(Text.Format(TextKeys.CbsNotRepaired, summary.NotRepaired.Count, Names(summary.NotRepaired)));
        }

        return string.Join(' ', parts);
    }

    private static string Names(IReadOnlyList<string> names)
    {
        var text = string.Join(", ", names.Take(MaxNames));
        return names.Count > MaxNames ? text + ", " + Text.Format(TextKeys.CbsMore, names.Count - MaxNames) : text;
    }
}
