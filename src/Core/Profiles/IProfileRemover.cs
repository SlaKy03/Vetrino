namespace Vetrino.Core.Profiles;

/// <summary>Deletes a user profile the way Windows does. Tests use their own.</summary>
public interface IProfileRemover
{
    /// <summary>Removes the profile folder and its registry entries together. Throws when Windows refuses.</summary>
    void Delete(string sid);
}

/// <summary>Used where there are no Windows profiles: nothing can be deleted.</summary>
public sealed class UnavailableProfileRemover : IProfileRemover
{
    public void Delete(string sid) => throw new PlatformNotSupportedException();
}
