namespace NextGenBytes.ERP.Application.Payroll.Interfaces;

public interface IBiometricSyncLockProvider
{
    SemaphoreSlim GetLock(Guid deviceId);
}
