
namespace CompanyCRM.Api.Modules.Notifications.Hubs;

public interface ICrmHubClient
{
    Task WorkItemUpdated(WorkItemDto workItem);
    Task ReviewQueueUpdated(ReviewQueueEventDto reviewEvent);
    Task SyncStatusChanged(SyncEventDto syncEvent);
    Task DailyPlanSubmitted(DailyPlanSubmittedDto planEvent);
}
