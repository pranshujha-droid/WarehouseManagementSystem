using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Enums;
using Xunit;

namespace PharmaWms.IntegrationTests;

public sealed class AuthAndGxPWorkflowTests : IClassFixture<PharmaWmsWebAppFactory>
{
    private readonly HttpClient _client;

    public AuthAndGxPWorkflowTests(PharmaWmsWebAppFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<string> LoginAsync(string username, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        return auth!.AccessToken;
    }

    [Fact]
    public async Task UnauthenticatedRequest_Returns401()
    {
        var resp = await _client.GetAsync("/api/dashboard/summary");
        resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OperatorCannotPerformQaDisposition_Returns403()
    {
        var token = await LoginAsync("operator1", "Pharma@2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var batches = await _client.GetFromJsonAsync<List<BatchLotDto>>("/api/batches?status=Quarantine");
        batches.Should().NotBeNullOrEmpty();

        var req = new QaDispositionRequest(
            DispositionAction.ReleaseToApproved,
            "Attempt by operator",
            null,
            new ESignatureVerificationDto("Pharma@2026!", "Testing RBAC"));

        var resp = await _client.PostAsJsonAsync($"/api/batches/{batches![0].Id}/disposition", req);
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task QaOfficerWithValidESignature_ReleasesQuarantineBatch()
    {
        var token = await LoginAsync("qa.officer", "Pharma@2026!");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var batches = await _client.GetFromJsonAsync<List<BatchLotDto>>("/api/batches?status=Quarantine");
        batches.Should().NotBeNullOrEmpty();
        var target = batches![0];

        // Wrong e-sign password -> 401
        var badReq = new QaDispositionRequest(
            DispositionAction.ReleaseToApproved,
            "COA verified",
            null,
            new ESignatureVerificationDto("WrongPassword!", "COA passed"));
        var badResp = await _client.PostAsJsonAsync($"/api/batches/{target.Id}/disposition", badReq);
        badResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Valid e-sign password -> 200
        var goodReq = new QaDispositionRequest(
            DispositionAction.ReleaseToApproved,
            "COA verified and QC passed",
            null,
            new ESignatureVerificationDto("Pharma@2026!", "COA verified"));
        var goodResp = await _client.PostAsJsonAsync($"/api/batches/{target.Id}/disposition", goodReq);
        goodResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Login_UpdatePassword_And_Logout_RevokesRefreshToken()
    {
        var loginResp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("qc.analyst", "Pharma@2026!"));
        loginResp.EnsureSuccessStatusCode();
        var auth = await loginResp.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        // Update password
        var updateResp = await _client.PostAsJsonAsync(
            "/api/auth/update-password",
            new UpdatePasswordRequest("Pharma@2026!", "NewPharma@2026!"));
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Old refresh token should now be revoked -> 401
        var oldRefreshResp = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(auth.RefreshToken));
        oldRefreshResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Login with new password -> 200
        var newLoginResp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("qc.analyst", "NewPharma@2026!"));
        newLoginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var newAuth = await newLoginResp.Content.ReadFromJsonAsync<AuthResponse>();

        // Logout -> revokes new refresh token
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", newAuth!.AccessToken);
        var logoutResp = await _client.PostAsJsonAsync("/api/auth/logout", new LogoutRequest(newAuth.RefreshToken));
        logoutResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var revokedRefreshResp = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(newAuth.RefreshToken));
        revokedRefreshResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PublicSignup_CreatesWarehouseOperator_AndIssuesToken()
    {
        var signupResp = await _client.PostAsJsonAsync("/api/auth/signup", new SignupRequest(
            "new.operator",
            "new.operator@pharmawms.local",
            "New Operator",
            "StrongPass@2026!",
            "Warehouse Operations"));

        signupResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await signupResp.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        auth!.User.Role.Should().Be("WarehouseOperator");
        auth.AccessToken.Should().NotBeNullOrWhiteSpace();
    }
}
