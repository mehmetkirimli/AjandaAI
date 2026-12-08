// Admin aktivite moderasyonunun (DELETE /api/admin/activities/{id}) hatırlatma senkronunu doğrular (ADR 0029 Karar 1).
// Senaryo: REMSYNC-07 (docs/hatirlatma-senkron-test-senaryolari.md). İddialar veritabanından okunarak kontrol edilir.
// Admin kullanıcı: kayıt + doğrulama, DB'de Role = Admin, tekrar login (AdminEndpointTests ile aynı desen).

using System.Net;
using System.Net.Http.Headers;
using AjandaAI.Domain.Entities;
using AjandaAI.Domain.Enums;
using AjandaAI.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;

namespace AjandaAI.IntegrationTests.Admin;

public class AdminReminderSyncTests : AuthTestBase, IClassFixture<AuthApiFactory>
{
    public AdminReminderSyncTests(AuthApiFactory factory) : base(factory) { }

    private async Task<(int Id, string AccessToken)> NewUserAsync(UserRole role = UserRole.User)
    {
        var email = NewEmail();
        var id = await RegisterAndVerifyAsync(email);
        if (role == UserRole.Admin)
            await UpdateDbAsync(db => db.Users.Where(u => u.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Admin)));
        var (access, _) = await LoginOkAsync(email);
        return (id, access);
    }

    private Task<int> SeedActivityAsync(int userId, DateTimeOffset start) =>
        Factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var activity = new Activity
            {
                UserId = userId, CategoryId = 1, Title = "Moderasyon", Description = "x",
                Status = ActivityStatus.Planned, Priority = Priority.Medium, EnergyLevel = EnergyLevel.Low,
                Start = start, End = start.AddHours(1), CreatedAt = now, UpdatedAt = now
            };
            db.Activities.Add(activity);
            await db.SaveChangesAsync();
            return activity.Id;
        });

    private Task<int> SeedReminderAsync(int activityId, DateTimeOffset remindAt, bool isSent = false) =>
        Factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var reminder = new Reminder
            {
                ActivityId = activityId, RemindAt = remindAt, IsSent = isSent, SentAt = isSent ? now : null, CreatedAt = now
            };
            db.Reminders.Add(reminder);
            await db.SaveChangesAsync();
            return reminder.Id;
        });

    private Task<List<Reminder>> RemindersOfAsync(int activityId) =>
        Factory.WithDbAsync(db => db.Reminders.AsNoTracking()
            .Where(r => r.ActivityId == activityId).OrderBy(r => r.Id).ToListAsync());

    // REMSYNC-07
    [Fact]
    public async Task REMSYNC_07_Admin_deactivate_deletes_unsent_reminders_and_keeps_sent_ones()
    {
        var admin = await NewUserAsync(UserRole.Admin);
        var owner = await NewUserAsync();
        var start = new DateTimeOffset(2030, 9, 1, 9, 0, 0, TimeSpan.Zero);
        var activityId = await SeedActivityAsync(owner.Id, start);
        var otherActivityId = await SeedActivityAsync(owner.Id, start.AddDays(1));
        var unsent1 = await SeedReminderAsync(activityId, start.AddMinutes(-15));
        var unsent2 = await SeedReminderAsync(activityId, start.AddDays(-1));
        var sent = await SeedReminderAsync(activityId, start.AddDays(-2), isSent: true);
        var otherUnsent = await SeedReminderAsync(otherActivityId, start.AddHours(20));
        var otherBefore = await RemindersOfAsync(otherActivityId);

        var request = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/activities/{activityId}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        var response = await Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var activity = await Factory.WithDbAsync(db => db.Activities.AsNoTracking().SingleAsync(a => a.Id == activityId));
        Assert.False(activity.IsActive);

        var remaining = await RemindersOfAsync(activityId);
        var kept = Assert.Single(remaining);
        Assert.Equal(sent, kept.Id);
        Assert.True(kept.IsSent);
        Assert.Equal(start.AddDays(-2), kept.RemindAt);
        Assert.DoesNotContain(remaining, r => r.Id == unsent1 || r.Id == unsent2);
        Assert.Equal(0, await Factory.WithDbAsync(db => db.Reminders.CountAsync(r => r.Id == unsent1 || r.Id == unsent2)));

        // Aynı kullanıcının başka aktivitesi etkilenmez.
        var otherAfter = Assert.Single(await RemindersOfAsync(otherActivityId));
        Assert.Equal(otherUnsent, otherAfter.Id);
        Assert.Equal(otherBefore[0].RemindAt, otherAfter.RemindAt);
        Assert.False(otherAfter.IsSent);
    }
}
