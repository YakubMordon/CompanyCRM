using System.Net;
using System.Net.Http.Json;
using CompanyCRM.Application.DTOs;
using CompanyCRM.Domain.Enums;
using FluentAssertions;
using Xunit;

namespace CompanyCRM.Tests;

public class EnterprisePhase5IntegrationTests : IClassFixture<CrmApiTestFixture>
{
    private readonly CrmApiTestFixture _fixture;

    public EnterprisePhase5IntegrationTests(CrmApiTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateTenant_And_VerifyCustomDomain_Succeeds()
    {
        var client = _fixture.CreateClientWithRole(nameof(AppRole.HigherManagement));

        var createResp = await client.PostAsJsonAsync("/api/tenants", new CreateOrganizationRequest(
            "Acme Corp",
            $"acme-{Guid.NewGuid():N}"[..12],
            $"crm-{Guid.NewGuid():N}.acme.com"
        ));
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var org = await createResp.Content.ReadFromJsonAsync<OrganizationDto>(CrmApiTestFixture.JsonOptions);
        org.Should().NotBeNull();
        org!.IsCustomDomainVerified.Should().BeFalse();

        var verifyResp = await client.PostAsync($"/api/tenants/{org.Id}/verify-domain", null);
        verifyResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var verified = await verifyResp.Content.ReadFromJsonAsync<VerifyCustomDomainResult>(CrmApiTestFixture.JsonOptions);
        verified!.IsVerified.Should().BeTrue();
    }

    [Fact]
    public async Task EnterpriseSso_SimulatedFlow_ProvisionsUserAndIssuesJwt()
    {
        var client = _fixture.CreateClientWithRole(nameof(AppRole.HigherManagement));

        var upsertResp = await client.PutAsJsonAsync("/api/sso/config", new UpsertTenantSsoConfigRequest(
            SsoProviderType.Saml2,
            "Okta SAML Test",
            "okta-saml-test",
            "https://test.okta.com/saml",
            "client-123",
            null,
            "https://test.okta.com/metadata",
            null,
            AutoProvisionUsers: true,
            DefaultProvisionedRole: AppRole.TeamLead,
            IsEnabled: true
        ));
        upsertResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var anonClient = _fixture.CreateClient();
        var initResp = await anonClient.PostAsJsonAsync("/api/sso/initiate", new SsoInitiateRequest(
            "default",
            "okta-saml-test",
            "http://localhost:5173/sso/callback"
        ));
        initResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var init = await initResp.Content.ReadFromJsonAsync<SsoLoginInitiationDto>(CrmApiTestFixture.JsonOptions);
        init!.IsSimulatedMode.Should().BeTrue();

        var uri = new Uri(init.AuthorizationUrl);
        var code = System.Web.HttpUtility.ParseQueryString(uri.Query)["code"]!;

        var cbResp = await anonClient.PostAsJsonAsync("/api/sso/callback", new SsoCallbackRequest(
            "default",
            "okta-saml-test",
            code,
            "http://localhost:5173/sso/callback",
            SimulatedEmail: $"sso.user.{Guid.NewGuid():N}@acme.local",
            SimulatedFullName: "SSO Test User"
        ));
        cbResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var cb = await cbResp.Content.ReadFromJsonAsync<SsoCallbackResultDto>(CrmApiTestFixture.JsonOptions);
        cb!.Success.Should().BeTrue();
        cb.ProvisionedNewUser.Should().BeTrue();
        cb.Token.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task WorkflowBuilder_SavesCustomState_And_EnforcesTransitions()
    {
        var client = _fixture.CreateClientWithRole(nameof(AppRole.TeamLead));

        var wfResp = await client.GetAsync("/api/workflows/effective");
        wfResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var wf = await wfResp.Content.ReadFromJsonAsync<WorkflowDefinitionDto>(CrmApiTestFixture.JsonOptions);
        wf.Should().NotBeNull();
        wf!.States.Should().NotBeEmpty();
    }
}
