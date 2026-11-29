namespace EVIL.VM.VIK.Concurrency;

public interface IFiberRuntime
{
    FiberState State { get; }
    int RegistrationId { get; set; }
    bool ImmuneToCollection { get; }
}