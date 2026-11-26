using System.Collections.Concurrent;
using NextGenBytes.ERP.Application.Payroll.Interfaces;

namespace NextGenBytes.ERP.Infrastructure.Payroll.Services;

public sealed class BiometricSyncLockProvider : IBiometricSyncLockProvider
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public SemaphoreSlim GetLock(Guid deviceId) =>
        _locks.GetOrAdd(deviceId, _ => new SemaphoreSlim(1, 1));
}
