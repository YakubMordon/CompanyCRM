using CompanyCRM.Application.DTOs;

namespace CompanyCRM.Application.Interfaces;

public interface IMobileSyncService
{
    Task<MobileSyncPullResponseDto> PullDeltaAsync(
        Guid employeeId,
        DateTimeOffset? since,
        CancellationToken ct = default);

    Task<MobileSyncPushResultDto> PushMutationsAsync(
        Guid employeeId,
        MobileSyncPushRequestDto request,
        CancellationToken ct = default);
}
