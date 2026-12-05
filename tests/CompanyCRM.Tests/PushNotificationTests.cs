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

public class PushNotificationTests : IClassFixture<CrmApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly CrmApiTestFixture _fixture;

    public PushNotificationTests(CrmApiTestFixture fixture)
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
    public async Task Subscribe_TestPush_And_Unsubscribe_WorksInSimulatorMode()
    {
        var client = await CreateAuthenticatedClientAsync();
        var deviceId = $"test-device-{Guid.NewGuid():N}";

        var subRes = await client.PostAsJsonAsync("/api/notifications/push/subscribe",
            new RegisterPushSubscriptionDto(deviceId, PushPlatform.Expo, $"sim-expo-{deviceId}"));
        subRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var sub = await subRes.Content.ReadFromJsonAsync<PushSubscriptionDto>(JsonOptions);
        sub!.DeviceId.Should().Be(deviceId);
        sub.IsActive.Should().BeTrue();

        var testRes = await client.PostAsync("/api/notifications/push/test", null);
        testRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var testPayload = await testRes.Content.ReadFromJsonAsync<SendPushNotificationResultDto>(JsonOptions);
        testPayload!.Success.Should().BeTrue();
        testPayload.IsSimulated.Should().BeTrue();

        var logs = await client.GetFromJsonAsync<List<PushNotificationLogDto>>("/api/notifications/push/logs", JsonOptions);
        logs.Should().NotBeNull();
        logs!.Should().Contain(l => l.Category == "Test" && l.IsSimulated);

        var unsubRes = await client.DeleteAsync($"/api/notifications/push/subscribe/{deviceId}");
        unsubRes.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }
}
