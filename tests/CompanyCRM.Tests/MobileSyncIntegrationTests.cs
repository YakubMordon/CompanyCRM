using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace CompanyCRM.Tests;

public class MobileSyncIntegrationTests : IClassFixture<CrmApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly CrmApiTestFixture _fixture;

    public MobileSyncIntegrationTests(CrmApiTestFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string role = "Employee")
    {
        var client = _fixture.CreateClient();
        var authRes = await client.PostAsync($"/api/auth/switch-persona/{role}", null);
        authRes.EnsureSuccessStatusCode();
        var auth = await authRes.Content.ReadFromJsonAsync<AuthResponseDto>(JsonOptions);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    [Fact]
    public async Task PullDelta_ReturnsProjectsWorkItemsAndPlans_ForAuthenticatedEmployee()
    {
        var client = await CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/api/mobile/sync/pull");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<MobileSyncPullResponseDto>(JsonOptions);
        payload.Should().NotBeNull();
        payload!.Projects.Should().NotBeEmpty();
        payload.WorkItems.Should().NotBeEmpty();
    }

    [Fact]
    public async Task PushMutations_IsIdempotent_WhenSameMutationIdReplayed()
    {
        var client = await CreateAuthenticatedClientAsync();
        var pull = await client.GetFromJsonAsync<MobileSyncPullResponseDto>("/api/mobile/sync/pull", JsonOptions);
        var workItem = pull!.WorkItems.First();

        var mutationId = Guid.NewGuid();
        var entryId = Guid.NewGuid();
        var request = new MobileSyncPushRequestDto(new[]
        {
            new OfflineMutationDto(
                MutationId: mutationId,
                EntityType: "TimeEntry",
                EntityId: entryId,
                Action: "LogTimeEntry",
                PayloadJson: JsonSerializer.Serialize(new
                {
                    workItemId = workItem.Id,
                    durationMinutes = 45,
                    isBillable = true,
                    notes = "Offline field work"
                }),
                ClientTimestamp: DateTimeOffset.UtcNow)
        });

        var firstPush = await client.PostAsJsonAsync("/api/mobile/sync/push", request);
        firstPush.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstResult = await firstPush.Content.ReadFromJsonAsync<MobileSyncPushResultDto>(JsonOptions);
        firstResult!.AppliedCount.Should().Be(1);
        firstResult.DuplicateCount.Should().Be(0);

        // Replay exact same mutation
        var secondPush = await client.PostAsJsonAsync("/api/mobile/sync/push", request);
        secondPush.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondResult = await secondPush.Content.ReadFromJsonAsync<MobileSyncPushResultDto>(JsonOptions);
        secondResult!.AppliedCount.Should().Be(0);
        secondResult.DuplicateCount.Should().Be(1);
    }

    [Fact]
    public async Task PushMutations_DetectsConflict_WhenExpectedUpdatedAtIsStale()
    {
        var client = await CreateAuthenticatedClientAsync();
        var pull = await client.GetFromJsonAsync<MobileSyncPullResponseDto>("/api/mobile/sync/pull", JsonOptions);
        var workItem = pull!.WorkItems.First(w =>
            w.Status == WorkItemStatus.Todo || w.Status == WorkItemStatus.InProgress);

        var request = new MobileSyncPushRequestDto(new[]
        {
            new OfflineMutationDto(
                MutationId: Guid.NewGuid(),
                EntityType: "WorkItem",
                EntityId: workItem.Id,
                Action: "UpdateWorkItemStatus",
                PayloadJson: JsonSerializer.Serialize(new { status = WorkItemStatus.InVerify }),
                ClientTimestamp: DateTimeOffset.UtcNow,
                ExpectedUpdatedAt: workItem.UpdatedAt.AddMinutes(-10))
        });

        var push = await client.PostAsJsonAsync("/api/mobile/sync/push", request);
        push.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await push.Content.ReadFromJsonAsync<MobileSyncPushResultDto>(JsonOptions);
        result!.ConflictCount.Should().Be(1);
        result.Results.Single().Status.Should().Be("Conflict");
    }
}
