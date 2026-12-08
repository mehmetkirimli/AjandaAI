// Aktivite pasife alındığında / başlangıcı değiştiğinde hatırlatma senkronunu gerçek HTTP + PostgreSQL ile doğrular (ADR 0029).
// Senaryolar: REMSYNC-01..06, 10..17 (docs/hatirlatma-senkron-test-senaryolari.md); REMSYNC-07 Admin/AdminReminderSyncTests'te.
// "Silindi"/"değişmedi" iddiaları veritabanından okunarak kontrol edilir. Gönderilmiş (IsSent=true) hatırlatmalar
// API ile kurulamadığı için hatırlatmalar DB'ye doğrudan yazılır. Kullanıcıların saat dilimi Europe/Istanbul'dur.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AjandaAI.Domain.Entities;
using AjandaAI.Domain.Enums;
using AjandaAI.IntegrationTests.Auth;
using Microsoft.EntityFrameworkCore;

namespace AjandaAI.IntegrationTests.Activities;

public class ActivityReminderSyncTests : AuthTestBase, IClassFixture<AuthApiFactory>
{
    private static readonly TimeSpan Istanbul = TimeSpan.FromHours(3);

    public ActivityReminderSyncTests(AuthApiFactory factory) : base(factory) { }

    private sealed record TestUser(int Id, string Token);

    private async Task<TestUser> NewUserAsync()
    {
        var email = NewEmail();
        var id = await RegisterAndVerifyAsync(email);
        var (access, _) = await LoginOkAsync(email);
        return new TestUser(id, access);
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: Json);
        return Client.SendAsync(request);
    }

    // Saniyeye yuvarlanmış "şimdi": PostgreSQL mikrosaniye saklar, karşılaştırmalar birebir eşit kalsın.
    private static DateTimeOffset NowSeconds()
    {
        var now = DateTimeOffset.UtcNow;
        return new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero);
    }

    private Task<int> SeedActivityAsync(int userId, DateTimeOffset start, string title = "Senkron aktivitesi") =>
        Factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var activity = new Activity
            {
                UserId = userId, CategoryId = 1, Title = title, Description = "Açıklama",
                Status = ActivityStatus.Planned, Priority = Priority.Medium, EnergyLevel = EnergyLevel.Low,
                Start = start, End = start.AddHours(1), EstimatedBudget = 0m, CreatedAt = now, UpdatedAt = now
            };
            db.Activities.Add(activity);
            await db.SaveChangesAsync();
            return activity.Id;
        });

    private Task<int> SeedReminderAsync(int activityId, DateTimeOffset remindAt, bool isSent = false, string? note = null) =>
        Factory.WithDbAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var reminder = new Reminder
            {
                ActivityId = activityId, RemindAt = remindAt, IsSent = isSent, SentAt = isSent ? now : null,
                Note = note, CreatedAt = now
            };
            db.Reminders.Add(reminder);
            await db.SaveChangesAsync();
            return reminder.Id;
        });

    private Task<List<Reminder>> RemindersOfAsync(int activityId) =>
        Factory.WithDbAsync(db => db.Reminders.AsNoTracking()
            .Where(r => r.ActivityId == activityId).OrderBy(r => r.Id).ToListAsync());

    private Task<Reminder?> FindReminderAsync(int reminderId) =>
        Factory.WithDbAsync(db => db.Reminders.AsNoTracking().SingleOrDefaultAsync(r => r.Id == reminderId));

    private Task<Activity> ActivityAsync(int activityId) =>
        Factory.WithDbAsync(db => db.Activities.AsNoTracking().SingleAsync(a => a.Id == activityId));

    private static Dictionary<string, object?> UpdateBody(
        DateTimeOffset start, DateTimeOffset? end = null, string title = "Senkron aktivitesi", int categoryId = 1) => new()
    {
        ["CategoryId"] = categoryId, ["Title"] = title, ["Description"] = "Açıklama", ["Status"] = "Planned",
        ["Priority"] = "Medium", ["EnergyLevel"] = "Low", ["Start"] = start, ["End"] = end ?? start.AddHours(1),
        ["IsAllDay"] = false, ["IsFlexible"] = false, ["EstimatedBudget"] = 0m
    };

    private static void AssertSameReminders(IReadOnlyList<Reminder> expected, IReadOnlyList<Reminder> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected[i].Id, actual[i].Id);
            Assert.Equal(expected[i].RemindAt, actual[i].RemindAt);
            Assert.Equal(expected[i].IsSent, actual[i].IsSent);
            Assert.Equal(expected[i].SentAt, actual[i].SentAt);
            Assert.Equal(expected[i].Note, actual[i].Note);
        }
    }

    // ---------- Pasife alma (Karar 1) ----------

    // REMSYNC-01
    [Fact]
    public async Task REMSYNC_01_Delete_activity_hard_deletes_its_two_unsent_reminders()
    {
        var user = await NewUserAsync();
        var start = NowSeconds().AddDays(5);
        var activityId = await SeedActivityAsync(user.Id, start);
        var r1 = await SeedReminderAsync(activityId, start.AddMinutes(-15));
        var r2 = await SeedReminderAsync(activityId, start.AddDays(-1));

        var response = await SendAsync(HttpMethod.Delete, $"/api/activities/{activityId}", user.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ActivityAsync(activityId)).IsActive);
        Assert.Empty(await RemindersOfAsync(activityId));
        Assert.Null(await FindReminderAsync(r1));
        Assert.Null(await FindReminderAsync(r2));

        var list = await SendAsync(HttpMethod.Get, "/api/reminders?pageSize=100", user.Token);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var ids = (await ReadDataAsync(list)).GetProperty("items").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToList();
        Assert.DoesNotContain(r1, ids);
        Assert.DoesNotContain(r2, ids);

        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/reminders/{r1}", user.Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(HttpMethod.Get, $"/api/reminders/{r2}", user.Token)).StatusCode);
    }

    // REMSYNC-02
    [Fact]
    public async Task REMSYNC_02_Delete_activity_keeps_sent_reminder_and_deletes_unsent()
    {
        var user = await NewUserAsync();
        var start = NowSeconds().AddDays(5);
        var activityId = await SeedActivityAsync(user.Id, start);
        var sent = await SeedReminderAsync(activityId, start.AddDays(-2), isSent: true, note: "gitti");
        var unsent = await SeedReminderAsync(activityId, start.AddMinutes(-30));
        var sentBefore = await FindReminderAsync(sent);

        var response = await SendAsync(HttpMethod.Delete, $"/api/activities/{activityId}", user.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await FindReminderAsync(unsent));
        var remaining = Assert.Single(await RemindersOfAsync(activityId));
        AssertSameReminders(new[] { sentBefore! }, new[] { remaining });
        Assert.True(remaining.IsSent);
    }

    // REMSYNC-03
    [Fact]
    public async Task REMSYNC_03_Delete_activity_does_not_touch_reminders_of_users_other_activity()
    {
        var user = await NewUserAsync();
        var start = NowSeconds().AddDays(5);
        var deletedId = await SeedActivityAsync(user.Id, start);
        var keptId = await SeedActivityAsync(user.Id, start.AddHours(3), "Kalan aktivite");
        await SeedReminderAsync(deletedId, start.AddMinutes(-10));
        await SeedReminderAsync(keptId, start.AddHours(2), note: "kalsın");
        await SeedReminderAsync(keptId, start.AddDays(-1), isSent: true);
        var before = await RemindersOfAsync(keptId);

        var response = await SendAsync(HttpMethod.Delete, $"/api/activities/{deletedId}", user.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await RemindersOfAsync(deletedId));
        Assert.True((await ActivityAsync(keptId)).IsActive);
        AssertSameReminders(before, await RemindersOfAsync(keptId));
    }

    // REMSYNC-04
    [Fact]
    public async Task REMSYNC_04_Delete_already_inactive_activity_returns_200_and_changes_nothing()
    {
        var user = await NewUserAsync();
        var start = NowSeconds().AddDays(5);
        var activityId = await SeedActivityAsync(user.Id, start);
        var otherId = await SeedActivityAsync(user.Id, start.AddDays(1), "Diğer");
        await SeedReminderAsync(activityId, start.AddDays(-1), isSent: true);
        await SeedReminderAsync(activityId, start.AddMinutes(-5));
        await SeedReminderAsync(otherId, start.AddHours(20));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Delete, $"/api/activities/{activityId}", user.Token)).StatusCode);
        var ownAfterFirst = await RemindersOfAsync(activityId);
        var otherBefore = await RemindersOfAsync(otherId);
        var activityAfterFirst = await ActivityAsync(activityId);

        var again = await SendAsync(HttpMethod.Delete, $"/api/activities/{activityId}", user.Token);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.True((await ReadRootAsync(again)).GetProperty("success").GetBoolean());
        Assert.Single(ownAfterFirst); // yalnızca gönderilmiş kaldı
        AssertSameReminders(ownAfterFirst, await RemindersOfAsync(activityId));
        AssertSameReminders(otherBefore, await RemindersOfAsync(otherId));
        var activityAfterSecond = await ActivityAsync(activityId);
        Assert.False(activityAfterSecond.IsActive);
        Assert.Equal(activityAfterFirst.UpdatedAt, activityAfterSecond.UpdatedAt);
    }

    // REMSYNC-05
    [Fact]
    public async Task REMSYNC_05_Deleting_other_users_activity_returns_404_and_keeps_their_reminders()
    {
        var a = await NewUserAsync();
        var b = await NewUserAsync();
        var start = NowSeconds().AddDays(5);
        var bActivity = await SeedActivityAsync(b.Id, start);
        await SeedReminderAsync(bActivity, start.AddMinutes(-15));
        await SeedReminderAsync(bActivity, start.AddDays(-1), isSent: true);
        var before = await RemindersOfAsync(bActivity);

        var response = await SendAsync(HttpMethod.Delete, $"/api/activities/{bActivity}", a.Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await ActivityAsync(bActivity)).IsActive);
        AssertSameReminders(before, await RemindersOfAsync(bActivity));
    }

    // REMSYNC-06
    [Fact]
    public async Task REMSYNC_06_Series_deactivate_from_middle_deletes_unsent_reminders_from_that_day_on()
    {
        var user = await NewUserAsync();
        var first = new DateTimeOffset(2030, 5, 1, 21, 0, 0, Istanbul);
        var create = await SendAsync(HttpMethod.Post, "/api/activities/series", user.Token, new Dictionary<string, object?>
        {
            ["CategoryId"] = 1, ["Title"] = "Krem sür", ["Description"] = "Her akşam", ["Status"] = "Planned",
            ["Priority"] = "Medium", ["EnergyLevel"] = "Low", ["Start"] = first, ["End"] = first.AddMinutes(10),
            ["IsAllDay"] = false, ["IsFlexible"] = false, ["EstimatedBudget"] = 0m,
            ["Recurrence"] = new Dictionary<string, object?> { ["Frequency"] = "Daily", ["DaysOfWeek"] = Array.Empty<int>(), ["Until"] = "2030-05-05" },
            ["ReminderMinutesBefore"] = 15
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var seriesId = (await ReadDataAsync(create)).GetProperty("seriesId").GetInt32();
        var ids = await Factory.WithDbAsync(db => db.Activities.AsNoTracking()
            .Where(a => a.SeriesId == seriesId).OrderBy(a => a.Start).Select(a => a.Id).ToListAsync());
        Assert.Equal(5, ids.Count);
        // 4. günün oluşumuna ayrıca gönderilmiş bir hatırlatma: durdurmadan sonra kalmalı.
        var sentOnDay4 = await SeedReminderAsync(ids[3], first.AddDays(3).AddHours(-2), isSent: true);
        var keptBefore = new List<List<Reminder>> { await RemindersOfAsync(ids[0]), await RemindersOfAsync(ids[1]) };
        Assert.All(keptBefore, list => Assert.Single(list));

        var response = await SendAsync(HttpMethod.Post, $"/api/activities/series/{seriesId}/deactivate?from=2030-05-03", user.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, (await ReadDataAsync(response)).GetProperty("deactivatedCount").GetInt32());
        // 1. ve 2. gün: hatırlatmalar birebir aynı.
        AssertSameReminders(keptBefore[0], await RemindersOfAsync(ids[0]));
        AssertSameReminders(keptBefore[1], await RemindersOfAsync(ids[1]));
        // 3. ve 5. gün: gönderilmemiş hatırlatma silindi.
        Assert.Empty(await RemindersOfAsync(ids[2]));
        Assert.Empty(await RemindersOfAsync(ids[4]));
        // 4. gün: gönderilmemiş silindi, gönderilmiş kaldı.
        var day4 = Assert.Single(await RemindersOfAsync(ids[3]));
        Assert.Equal(sentOnDay4, day4.Id);
        Assert.True(day4.IsSent);
    }

    // ---------- Başlangıç değişimi (Karar 2–3) ----------

    // REMSYNC-10
    [Fact]
    public async Task REMSYNC_10_Start_moved_two_hours_earlier_shifts_reminder_by_same_amount()
    {
        var user = await NewUserAsync();
        var start = new DateTimeOffset(2030, 6, 10, 14, 0, 0, Istanbul);
        var activityId = await SeedActivityAsync(user.Id, start);
        var reminderId = await SeedReminderAsync(activityId, new DateTimeOffset(2030, 6, 10, 13, 45, 0, Istanbul), note: "not");
        var newStart = new DateTimeOffset(2030, 6, 10, 12, 0, 0, Istanbul);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token, UpdateBody(newStart));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(newStart, (await ActivityAsync(activityId)).Start);
        var reminder = Assert.Single(await RemindersOfAsync(activityId));
        Assert.Equal(reminderId, reminder.Id);
        Assert.Equal(new DateTimeOffset(2030, 6, 10, 11, 45, 0, Istanbul), reminder.RemindAt);
        Assert.False(reminder.IsSent);
        Assert.Equal("not", reminder.Note);
    }

    // REMSYNC-11
    [Fact]
    public async Task REMSYNC_11_Start_moved_two_days_later_shifts_both_reminders_keeping_relative_offsets()
    {
        var user = await NewUserAsync();
        var start = new DateTimeOffset(2030, 6, 10, 14, 0, 0, Istanbul);
        var activityId = await SeedActivityAsync(user.Id, start);
        await SeedReminderAsync(activityId, start.AddDays(-1));
        await SeedReminderAsync(activityId, start.AddMinutes(-15));
        var newStart = start.AddDays(2);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token, UpdateBody(newStart));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reminders = await RemindersOfAsync(activityId);
        Assert.Equal(2, reminders.Count);
        Assert.Equal(start.AddDays(1), reminders[0].RemindAt);
        Assert.Equal(newStart.AddDays(-1), reminders[0].RemindAt);
        Assert.Equal(newStart.AddMinutes(-15), reminders[1].RemindAt);
    }

    // REMSYNC-12
    [Fact]
    public async Task REMSYNC_12_Shift_into_the_past_deletes_that_reminder_and_shifts_the_other()
    {
        var user = await NewUserAsync();
        var now = NowSeconds();
        var start = now.AddHours(2);
        var activityId = await SeedActivityAsync(user.Id, start);
        var toPast = await SeedReminderAsync(activityId, now.AddHours(1));               // 1,5 sa geri -> şimdi − 30 dk
        var stays = await SeedReminderAsync(activityId, now.AddHours(1).AddMinutes(50)); // 1,5 sa geri -> şimdi + 20 dk
        var newStart = start.AddMinutes(-90);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token, UpdateBody(newStart));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await FindReminderAsync(toPast));
        var remaining = Assert.Single(await RemindersOfAsync(activityId));
        Assert.Equal(stays, remaining.Id);
        Assert.Equal(now.AddMinutes(20), remaining.RemindAt);
        Assert.True(remaining.RemindAt > DateTimeOffset.UtcNow);
    }

    // REMSYNC-13
    [Fact]
    public async Task REMSYNC_13_Start_change_does_not_move_sent_reminder()
    {
        var user = await NewUserAsync();
        var start = new DateTimeOffset(2030, 6, 10, 14, 0, 0, Istanbul);
        var activityId = await SeedActivityAsync(user.Id, start);
        var sentId = await SeedReminderAsync(activityId, start.AddHours(-1), isSent: true);
        var unsentId = await SeedReminderAsync(activityId, start.AddMinutes(-30));
        var sentBefore = await FindReminderAsync(sentId);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token, UpdateBody(start.AddHours(3)));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sentAfter = await FindReminderAsync(sentId);
        AssertSameReminders(new[] { sentBefore! }, new[] { sentAfter! });
        Assert.Equal(start.AddHours(-1), sentAfter!.RemindAt);
        // Kaydırmanın gerçekten çalıştığının kanıtı: gönderilmemiş olan kaydı.
        Assert.Equal(start.AddHours(3).AddMinutes(-30), (await FindReminderAsync(unsentId))!.RemindAt);
    }

    // REMSYNC-14
    [Fact]
    public async Task REMSYNC_14_Title_end_and_category_change_with_same_start_leaves_reminders_identical()
    {
        var user = await NewUserAsync();
        var start = NowSeconds().AddDays(3);
        var activityId = await SeedActivityAsync(user.Id, start);
        await SeedReminderAsync(activityId, start.AddMinutes(-15), note: "aynı kalsın");
        await SeedReminderAsync(activityId, start.AddDays(-1), isSent: true);
        // Zamanı geçmiş ama gönderilmemiş: Start değişmediği için "geçmişe düşen silinir" kuralı da çalışmamalı.
        await SeedReminderAsync(activityId, NowSeconds().AddHours(-1));
        var before = await RemindersOfAsync(activityId);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token,
            UpdateBody(start, end: start.AddHours(4), title: "Yeni başlık", categoryId: 3));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var activity = await ActivityAsync(activityId);
        Assert.Equal("Yeni başlık", activity.Title);
        Assert.Equal(3, activity.CategoryId);
        Assert.Equal(start.AddHours(4), activity.End);
        AssertSameReminders(before, await RemindersOfAsync(activityId));
    }

    // REMSYNC-15
    [Fact]
    public async Task REMSYNC_15_Rejected_update_with_changed_start_leaves_reminders_and_activity_unchanged()
    {
        var user = await NewUserAsync();
        var start = new DateTimeOffset(2030, 6, 10, 14, 0, 0, Istanbul);
        var activityId = await SeedActivityAsync(user.Id, start);
        await SeedReminderAsync(activityId, start.AddMinutes(-15));
        await SeedReminderAsync(activityId, start.AddDays(-1));
        var before = await RemindersOfAsync(activityId);

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token,
            UpdateBody(start.AddDays(-2), title: ""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(start, (await ActivityAsync(activityId)).Start);
        AssertSameReminders(before, await RemindersOfAsync(activityId));
    }

    // REMSYNC-16
    [Fact]
    public async Task REMSYNC_16_Moving_one_series_occurrence_shifts_only_its_reminder()
    {
        var user = await NewUserAsync();
        var first = new DateTimeOffset(2030, 7, 1, 21, 0, 0, Istanbul);
        var create = await SendAsync(HttpMethod.Post, "/api/activities/series", user.Token, new Dictionary<string, object?>
        {
            ["CategoryId"] = 1, ["Title"] = "Krem sür", ["Description"] = "Her akşam", ["Status"] = "Planned",
            ["Priority"] = "Medium", ["EnergyLevel"] = "Low", ["Start"] = first, ["End"] = first.AddMinutes(10),
            ["IsAllDay"] = false, ["IsFlexible"] = false, ["EstimatedBudget"] = 0m,
            ["Recurrence"] = new Dictionary<string, object?> { ["Frequency"] = "Daily", ["DaysOfWeek"] = Array.Empty<int>(), ["Until"] = "2030-07-03" },
            ["ReminderMinutesBefore"] = 15
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var seriesId = (await ReadDataAsync(create)).GetProperty("seriesId").GetInt32();
        var ids = await Factory.WithDbAsync(db => db.Activities.AsNoTracking()
            .Where(a => a.SeriesId == seriesId).OrderBy(a => a.Start).Select(a => a.Id).ToListAsync());
        Assert.Equal(3, ids.Count);
        var siblings0 = await RemindersOfAsync(ids[0]);
        var siblings2 = await RemindersOfAsync(ids[2]);
        var moved = first.AddDays(1).AddHours(1); // 2 Temmuz 22:00

        var response = await SendAsync(HttpMethod.Put, $"/api/activities/{ids[1]}", user.Token,
            UpdateBody(moved, end: moved.AddMinutes(10), title: "Krem sür"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var movedReminder = Assert.Single(await RemindersOfAsync(ids[1]));
        Assert.Equal(moved.AddMinutes(-15), movedReminder.RemindAt);
        AssertSameReminders(siblings0, await RemindersOfAsync(ids[0]));
        AssertSameReminders(siblings2, await RemindersOfAsync(ids[2]));
        Assert.Equal(first.AddMinutes(-15), Assert.Single(siblings0).RemindAt);
    }

    // REMSYNC-17
    [Fact]
    public async Task REMSYNC_17_After_each_shift_every_unsent_reminder_is_at_or_before_new_start()
    {
        var user = await NewUserAsync();
        var start = new DateTimeOffset(2030, 8, 20, 18, 0, 0, Istanbul);
        var activityId = await SeedActivityAsync(user.Id, start);
        await SeedReminderAsync(activityId, start);                    // tam başlangıçta
        await SeedReminderAsync(activityId, start.AddMinutes(-5));
        await SeedReminderAsync(activityId, start.AddHours(-1));
        await SeedReminderAsync(activityId, start.AddDays(-1));

        foreach (var newStart in new[] { start.AddHours(-6), start.AddDays(3).AddMinutes(17), start.AddDays(-1) })
        {
            var response = await SendAsync(HttpMethod.Put, $"/api/activities/{activityId}", user.Token, UpdateBody(newStart));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var activity = await ActivityAsync(activityId);
            Assert.Equal(newStart, activity.Start);
            var unsent = (await RemindersOfAsync(activityId)).Where(r => !r.IsSent).ToList();
            Assert.Equal(4, unsent.Count); // hepsi gelecekte kaldı, hiçbiri silinmedi
            Assert.All(unsent, r => Assert.True(r.RemindAt <= activity.Start, $"{r.RemindAt:o} > {activity.Start:o}"));
            Assert.Equal(new[] { TimeSpan.Zero, TimeSpan.FromMinutes(5), TimeSpan.FromHours(1), TimeSpan.FromDays(1) },
                unsent.Select(r => activity.Start - r.RemindAt).ToArray());
        }
    }
}
