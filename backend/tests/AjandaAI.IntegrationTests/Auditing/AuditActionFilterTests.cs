// [AuditAction] + AuditActionFilter davranışı (AUDIT-01..04), AuditProbeController üzerinden.
// Her test rastgele bir route id kullanır; log satırları bu id ile ayıklanır.

using System.Net;
using System.Net.Http.Headers;
using AjandaAI.Api.Auditing;
using AjandaAI.IntegrationTests.Auth;
using Serilog.Events;

namespace AjandaAI.IntegrationTests.Auditing;

public class AuditActionFilterTests : AuthTestBase, IClassFixture<AuthApiFactory>
{
    public AuditActionFilterTests(AuthApiFactory factory) : base(factory) { }

    private async Task<(int UserId, string Token)> NewUserAsync()
    {
        var email = NewEmail();
        var id = await RegisterAndVerifyAsync(email);
        var (access, _) = await LoginOkAsync(email);
        return (id, access);
    }

    private Task<HttpResponseMessage> PostProbeAsync(string token, int id, string action)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/test-audit-probe/{id}/{action}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return Client.SendAsync(request);
    }

    private static int NewResourceId() => Random.Shared.Next(1_000_000, int.MaxValue);

    private List<LogEvent> AuditLogsFor(int resourceId) =>
        Factory.Logs.Events.Where(e =>
            e.MessageTemplate.Text == AuditActionFilter.Template &&
            e.Properties.TryGetValue("ResourceId", out var v) && v is ScalarValue { Value: string s } && s == resourceId.ToString())
        .ToList();

    private static string Prop(LogEvent e, string name) => ((ScalarValue)e.Properties[name]).Value!.ToString()!;

    // AUDIT-01: etiketli action başarılı → tek audit logu: işlem adı, kullanıcı, kayıt id, Outcome=Success.
    [Fact]
    public async Task AUDIT_01_Marked_action_success_writes_one_audit_log_with_user_and_resource()
    {
        var (userId, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        var response = await PostProbeAsync(token, resourceId, "ok");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var log = Assert.Single(AuditLogsFor(resourceId));
        Assert.Equal(LogEventLevel.Information, log.Level);
        Assert.Equal("probe.ok", Prop(log, "AuditAction"));
        Assert.Equal(userId.ToString(), Prop(log, "UserId"));
        Assert.Equal("Success", Prop(log, "Outcome"));
    }

    // AUDIT-02: etiketli action başarısız sonuç döner (404) → yine loglanır, Outcome sonucu taşır.
    [Fact]
    public async Task AUDIT_02_Marked_action_failure_result_is_logged_with_its_outcome()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        var response = await PostProbeAsync(token, resourceId, "not-found");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var log = Assert.Single(AuditLogsFor(resourceId));
        Assert.Equal("probe.not-found", Prop(log, "AuditAction"));
        Assert.Equal("NotFound", Prop(log, "Outcome"));
    }

    // AUDIT-03: action exception fırlatır → filter'ın "sonra" kısmı YİNE çalışır (Outcome=Exception);
    // exception yutulmaz: ExceptionHandlingMiddleware 500 döner ve kendi logunu audit logundan SONRA yazar.
    [Fact]
    public async Task AUDIT_03_Exception_in_action_still_runs_after_part_and_exception_reaches_middleware()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        var response = await PostProbeAsync(token, resourceId, "throws");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var audit = Assert.Single(AuditLogsFor(resourceId));
        Assert.Equal("Exception", Prop(audit, "Outcome"));

        var events = Factory.Logs.Events.ToList();
        var middlewareLog = events.Single(e =>
            e.MessageTemplate.Text.StartsWith("Yakalanmamış exception") &&
            e.Exception?.Message == $"Probe {resourceId} bilerek patladı.");
        Assert.True(events.IndexOf(audit) < events.IndexOf(middlewareLog),
            "Audit logu (filter, içeride) middleware logundan (dışarıda) önce yazılmalı.");
    }

    // AUDIT-04: etiketsiz action → filter şeffaftır, audit logu yok.
    [Fact]
    public async Task AUDIT_04_Unmarked_action_writes_no_audit_log()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        var response = await PostProbeAsync(token, resourceId, "unmarked");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(AuditLogsFor(resourceId));
    }
}
