namespace Vetrino.Core.Events;

/// <summary>The kinds of problem the diagnosis recognizes. The order is the order of the report.</summary>
public enum EventTopic
{
    BlueScreen,
    UnexpectedShutdown,
    Disk,
    Hardware,
    Driver,
    Graphics,
    Service,
    Application,
    Update,
}

/// <summary>The most likely origin of a blue screen, in broad terms.</summary>
public enum StopCause
{
    Unknown,
    Driver,
    Memory,
    Disk,
    Graphics,
    Hardware,
    SystemFiles,
    Power,
    Manual,
}
