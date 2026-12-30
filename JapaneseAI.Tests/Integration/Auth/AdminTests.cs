using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.Auth.Tests;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JapaneseAI.Tests.Integration.Auth;
[Collection("Auth")]
[Trait("Category", "Integration")]
public class AdminTests
{
    private const string Password = "AdminFixture!2026";
    private static HttpClient Client(AuthFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost"), AllowAutoRedirect = false });
    private static async Task<HttpResponseMessage> Write(HttpClient client, string path, object body, HttpMethod? method = null)
    {
        var token = await client.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        var request = new HttpRequestMessage(method ?? HttpMethod.Post, path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        return await client.SendAsync(request);
    }

    [AuthDatabaseFact]
    public async Task BootstrapIsCreateOnceAndAccountManagementRevokesSessions()
    {
        await using var factory = new AuthFactory();
        using var admin = Client(factory);
        using var learner = Client(factory);
        using var anonymous = Client(factory);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<JapaneseAIDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var service = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
        var suffix = Guid.NewGuid().ToString("N");
        var email = "admin-" + suffix + "@example.test";
        var learnerEmail = "learner-" + suffix + "@example.test";
        var bootstrap = new AdminBootstrapInput
        {
            Enabled = true,
            Email = email,
            DisplayName = "Admin fixture",
            Password = Password
        };
        try
        {
            await service.BootstrapAsync(bootstrap, default);
            await service.BootstrapAsync(new()
            {
                Enabled = true,
                Email = email,
                DisplayName = "Changed name",
                Password = "ChangedPassword!2026"
            }, default);
            var stored = await manager.FindByEmailAsync(email);
            Assert.NotNull(stored);
            Assert.Equal("Admin fixture", stored.DisplayName);
            Assert.True(await manager.CheckPasswordAsync(stored, Password));
            Assert.False(await manager.CheckPasswordAsync(stored, "ChangedPassword!2026"));
            Assert.True(await manager.IsInRoleAsync(stored, "Admin"));
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = learnerEmail,
                Email = learnerEmail,
                DisplayName = "Learner fixture",
                EmailConfirmed = true
            };
            Assert.True((await manager.CreateAsync(user, Password)).Succeeded);
            await manager.AddToRoleAsync(user, "User");
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.BootstrapAsync(new() { Enabled = true, Email = learnerEmail, DisplayName = "Admin", Password = Password }, default));
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/users")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Write(learner, "/api/auth/login", new
            {
                email = learnerEmail,
                password = Password
            })).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await learner.GetAsync("/api/admin/users")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await learner.GetAsync("/api/admin/translation-queue")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Write(admin, "/api/auth/login", new
            {
                email,
                password = Password
            })).StatusCode);
            var page = await admin.GetFromJsonAsync<JsonElement>("/api/admin/users?q=" + Uri.EscapeDataString(learnerEmail));
            Assert.Equal(1, page.GetProperty("total").GetInt32());
            var details = await admin.GetFromJsonAsync<AdminUserDto>("/api/admin/users/" + user.Id);
            Assert.NotNull(details);
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/admin/users/" + user.Id + "/status", new
            {
                isDisabled = true,
                version = details.Version
            })).StatusCode);
            var rename = await Write(admin, "/api/admin/users/" + user.Id, new
            {
                displayName = "Renamed",
                version = details.Version
            }, HttpMethod.Patch);
            Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
            details = await rename.Content.ReadFromJsonAsync<AdminUserDto>();
            var stale = await Write(admin, "/api/admin/users/" + user.Id, new
            {
                displayName = "Wrong",
                version = "stale"
            }, HttpMethod.Patch);
            Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
            var disable = await Write(admin, "/api/admin/users/" + user.Id + "/status", new
            {
                isDisabled = true,
                version = details!.Version
            }, HttpMethod.Put);
            Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
            details = await disable.Content.ReadFromJsonAsync<AdminUserDto>();
            Assert.Equal(HttpStatusCode.Unauthorized, (await learner.GetAsync("/api/auth/me")).StatusCode);
            db.ChangeTracker.Clear();
            user = (await manager.FindByEmailAsync(learnerEmail))!;
            Assert.True(user.IsDisabled);
            var token = await manager.GeneratePasswordResetTokenAsync(user);
            Assert.True((await manager.ResetPasswordAsync(user, token, Password)).Succeeded);
            Assert.True((await manager.FindByEmailAsync(learnerEmail))!.IsDisabled);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Write(learner, "/api/auth/login", new
            {
                email = learnerEmail,
                password = Password
            })).StatusCode);
            var enable = await Write(admin, "/api/admin/users/" + user.Id + "/status", new
            {
                isDisabled = false,
                version = (await admin.GetFromJsonAsync<AdminUserDto>("/api/admin/users/" + user.Id))!.Version
            }, HttpMethod.Put);
            Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Write(learner, "/api/auth/login", new
            {
                email = learnerEmail,
                password = Password
            })).StatusCode);
            var self = await admin.GetFromJsonAsync<AdminUserDto>("/api/admin/users/" + stored.Id);
            Assert.Equal(HttpStatusCode.BadRequest, (await Write(admin, "/api/admin/users/" + stored.Id + "/status", new
            {
                isDisabled = true,
                version = self!.Version
            }, HttpMethod.Put)).StatusCode);
            var overview = await admin.GetFromJsonAsync<JsonElement>("/api/admin/overview");
            Assert.True(overview.GetProperty("admins").GetInt32() > 0);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Users.Where(x => x.Email == email || x.Email == learnerEmail).ExecuteDeleteAsync();
        }
    }

    [AuthDatabaseFact]
    public async Task BootstrapValidatesConfigurationWithoutCreatingAccounts()
    {
        await using var factory = new AuthFactory();
        using var scope = factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IAdminUserService>();
        await service.BootstrapAsync(new()
        {
            Enabled = false
        }, default);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.BootstrapAsync(new() { Enabled = true }, default));
        var email = "invalid-bootstrap-" + Guid.NewGuid().ToString("N") + "@example.test";
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.BootstrapAsync(new() { Enabled = true, Email = email, DisplayName = "Admin", Password = "weak" }, default));
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await manager.FindByEmailAsync(email));
    }
}
