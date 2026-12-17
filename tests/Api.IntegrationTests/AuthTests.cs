using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using PharmaTrace.Infrastructure.Persistence;

namespace PharmaTrace.Api.IntegrationTests;

[Collection(SharedApi.Name)]
public sealed class AuthTests(ApiFixture api)
{
    private const string Login = "/api/v1/auth/login";
    private const string Refresh = "/api/v1/auth/refresh";
    private const string Logout = "/api/v1/auth/logout";
    private const string Me = "/api/v1/auth/me";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_with_the_right_password_gives_access()
    {
        using var client = api.CreateHttpsClient();

        using var response = await LoginAsync(client);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await AccessTokenAsync(response));
        var me = await client.GetFromJsonAsync<JsonElement>(Me, Token);

        Assert.Equal(ApiFixture.AdminEmail, me.GetProperty("email").GetString());
        Assert.Equal("Admin", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task A_wrong_password_and_an_unknown_email_get_the_same_answer()
    {
        using var client = api.CreateHttpsClient();

        using var wrongPassword = await LoginAsync(client, password: "wrong");
        using var unknownEmail = await LoginAsync(client, email: "nobody@pharmatrace.test");

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(await TitleAndDetailAsync(wrongPassword), await TitleAndDetailAsync(unknownEmail));
        Assert.False(wrongPassword.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task An_invalid_request_lists_the_errors()
    {
        using var client = api.CreateHttpsClient();

        using var response = await LoginAsync(client, email: "not-an-email", password: "");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task The_refresh_token_is_only_in_a_protected_cookie()
    {
        using var client = api.CreateHttpsClient(handleCookies: false);

        using var response = await LoginAsync(client);

        var setCookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", setCookie, StringComparison.OrdinalIgnoreCase);

        var value = CookieValue(response);
        Assert.DoesNotContain(value, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);

        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PharmaTraceDbContext>();
        Assert.False(await db.RefreshTokens.AnyAsync(token => token.TokenHash == value, Token));
    }

    [Fact]
    public async Task No_token_or_a_token_signed_with_another_key_is_refused()
    {
        using var client = api.CreateHttpsClient();

        using var noToken = await client.GetAsync(Me, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, noToken.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FakeToken());
        using var fakeToken = await client.GetAsync(Me, Token);
        Assert.Equal(HttpStatusCode.Unauthorized, fakeToken.StatusCode);
    }

    [Fact]
    public async Task Refresh_continues_the_login_and_without_a_cookie_does_nothing()
    {
        using var client = api.CreateHttpsClient();

        using var notLoggedIn = await client.PostAsync(Refresh, null, Token);
        Assert.Equal(HttpStatusCode.NoContent, notLoggedIn.StatusCode);

        using var login = await LoginAsync(client);
        using var first = await client.PostAsync(Refresh, null, Token);
        using var second = await client.PostAsync(Refresh, null, Token);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task A_used_refresh_token_ends_every_login_of_the_user()
    {
        using var client = api.CreateHttpsClient(handleCookies: false);
        using var login = await LoginAsync(client);
        var stolen = CookieValue(login);

        using var normal = await RefreshAsync(client, stolen);
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
        var current = CookieValue(normal);

        using var thief = await RefreshAsync(client, stolen);
        Assert.Equal(HttpStatusCode.Unauthorized, thief.StatusCode);

        using var afterwards = await RefreshAsync(client, current);
        Assert.Equal(HttpStatusCode.Unauthorized, afterwards.StatusCode);
    }

    [Fact]
    public async Task Two_refreshes_at_the_same_time_give_only_one_new_token()
    {
        using var client = api.CreateHttpsClient(handleCookies: false);
        using var login = await LoginAsync(client);
        var cookie = CookieValue(login);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RefreshAsync(client, cookie)));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Equal(7, responses.Count(response => response.StatusCode == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Logout_ends_this_login_but_not_another_device()
    {
        using var client = api.CreateHttpsClient(handleCookies: false);
        using var phoneLogin = await LoginAsync(client);
        using var computerLogin = await LoginAsync(client);

        using var logout = await PostWithCookieAsync(client, Logout, CookieValue(phoneLogin));
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var computer = await RefreshAsync(client, CookieValue(computerLogin));
        Assert.Equal(HttpStatusCode.OK, computer.StatusCode);

        using var phone = await RefreshAsync(client, CookieValue(phoneLogin));
        Assert.Equal(HttpStatusCode.Unauthorized, phone.StatusCode);
    }

    private static Task<HttpResponseMessage> LoginAsync(
        HttpClient client, string email = ApiFixture.AdminEmail, string password = ApiFixture.AdminPassword) =>
        client.PostAsJsonAsync(Login, new { email, password }, Token);

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string cookie) =>
        PostWithCookieAsync(client, Refresh, cookie);

    private static async Task<HttpResponseMessage> PostWithCookieAsync(HttpClient client, string url, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("Cookie", $"pt_refresh={cookie}");
        return await client.SendAsync(request, Token);
    }

    private static string CookieValue(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single().Split(';')[0].Split('=')[1];

    private static async Task<string> AccessTokenAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("accessToken").GetString()!;

    private static async Task<(string?, string?)> TitleAndDetailAsync(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        return (problem.GetProperty("title").GetString(), problem.GetProperty("detail").GetString());
    }

    private static string FakeToken()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("a-different-key-a-different-key-a-different"));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: "pharmatrace",
            audience: "pharmatrace",
            claims: [new("email", ApiFixture.AdminEmail), new("role", "Admin")],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));
    }
}
