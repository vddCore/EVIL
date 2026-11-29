namespace EVIL.VM.VIK.Concurrency;

public enum FiberState
{
    Fresh,
    Running,
    Awaiting,
    Paused,
    Crashed,
    Finished
}