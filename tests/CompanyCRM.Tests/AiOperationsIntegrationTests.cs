using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace CompanyCRM.Tests;

public class AiOperationsIntegrationTests(CrmApiTestFixture fixture) : IClassFixture<CrmApiTestFixture>
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private HttpClient CreateAuthenticatedClient(AppRole role) =>
        fixture.CreateClientWithEmployee(Guid.NewGuid(), $"{role}@company.com", role.ToString(), role);

    [Fact]
    public async Task EmployeeRole_IsForbiddenFromAiOperationsEndpoints()
    {
        using var client = CreateAuthenticatedClient(AppRole.Employee);

        var response = await client.GetAsync("/api/ai/standup-briefings");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var capResponse = await client.GetAsync("/api/ai/capacity-balancer/recommendations");
        capResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TeamLead_CanGenerateAndRetrieveStandupBriefing()
    {
        using var client = CreateAuthenticatedClient(AppRole.TeamLead);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var genResponse = await client.PostAsJsonAsync(
            "/api/ai/standup-briefings/generate",
            new GenerateStandupBriefingRequestDto(today, ProjectId: null, DispatchNotifications: false));

        genResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var briefing = await genResponse.Content.ReadFromJsonAsync<StandupBriefingDto>();
        briefing.Should().NotBeNull();
        briefing!.IsSimulated.Should().BeTrue();
        briefing.ExecutiveSummaryMarkdown.Should().NotBeNullOrWhiteSpace();
        briefing.TotalEmployees.Should().BeGreaterThan(0);

        var listResponse = await client.GetAsync("/api/ai/standup-briefings");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var briefings = await listResponse.Content.ReadFromJsonAsync<List<StandupBriefingDto>>();
        briefings.Should().NotBeNull();
        briefings!.Should().Contain(b => b.Id == briefing.Id);
    }

    [Fact]
    public async Task HigherManagement_CanAnalyzeSprintRetrospective()
    {
        using var client = CreateAuthenticatedClient(AppRole.HigherManagement);

        var projectsResponse = await client.GetAsync("/api/projects");
        projectsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var projects = await projectsResponse.Content.ReadFromJsonAsync<List<ProjectDto>>(JsonOpts);
        projects.Should().NotBeNullOrEmpty();

        var projectId = projects![0].Id;
        var retroResponse = await client.PostAsJsonAsync(
            "/api/ai/retrospective",
            new SprintRetrospectiveRequestDto(projectId));

        retroResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var retro = await retroResponse.Content.ReadFromJsonAsync<SprintRetrospectiveDto>(JsonOpts);
        retro.Should().NotBeNull();
        retro!.ProjectId.Should().Be(projectId);
        retro.SentimentScore.Should().BeInRange(-1.0m, 1.0m);
        retro.ActionItems.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TeamLead_CanGetCapacityRecommendationsAndAssignDeveloper()
    {
        using var setupClient = CreateAuthenticatedClient(AppRole.TeamLead);
        var empRes = await setupClient.GetAsync("/api/employees");
        empRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var employees = await empRes.Content.ReadFromJsonAsync<List<JsonElement>>(JsonOpts);
        var teamLead = employees!.First(e => e.GetProperty("role").GetString() == "TeamLead");
        var teamLeadId = teamLead.GetProperty("id").GetGuid();
        var teamLeadEmail = teamLead.GetProperty("email").GetString()!;
        var teamLeadName = teamLead.GetProperty("fullName").GetString()!;

        using var client = fixture.CreateClientWithEmployee(teamLeadId, teamLeadEmail, teamLeadName, AppRole.TeamLead);

        var recResponse = await client.GetAsync("/api/ai/capacity-balancer/recommendations?maxCandidates=3");
        recResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var recs = await recResponse.Content.ReadFromJsonAsync<List<WorkItemCapacityRecommendationDto>>(JsonOpts);
        recs.Should().NotBeNull();

        if (recs!.Count > 0 && recs[0].Candidates.Count > 0)
        {
            var targetItem = recs[0];
            var topCandidate = targetItem.Candidates[0];

            var assignResponse = await client.PostAsJsonAsync(
                "/api/ai/capacity-balancer/assign",
                new ApplyCapacityAssignmentRequestDto(targetItem.WorkItemId, topCandidate.EmployeeId));

            assignResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            var updated = await assignResponse.Content.ReadFromJsonAsync<WorkItemDto>(JsonOpts);
            updated.Should().NotBeNull();
            updated!.AssigneeId.Should().Be(topCandidate.EmployeeId);
        }
    }
}
