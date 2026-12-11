namespace Vetrino.Core.Safety;

/// <summary>
/// A change that keeps no backup and cannot be undone, such as deleting a user profile. The confirmation shows
/// its warning apart from the list of changes, and the window asks for one more tick before it goes on.
/// </summary>
public interface IIrreversibleChange : IChange
{
    /// <summary>What is lost for good, in one or two plain sentences.</summary>
    string Warning { get; }
}
