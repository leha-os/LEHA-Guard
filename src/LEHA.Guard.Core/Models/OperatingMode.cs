namespace LEHA.Guard.Core.Models;

public enum OperatingMode
{
    Guard = 0,
    Awake = 1,
    Dark = 2
}

public enum ProtectionState
{
    Idle = 0,
    GracePeriod = 1,
    Protected = 2,
    AwakeOnly = 3,
    DisplayOff = 4
}
