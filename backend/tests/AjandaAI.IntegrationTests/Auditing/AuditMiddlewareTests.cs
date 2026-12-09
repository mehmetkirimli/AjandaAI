// KARŞILAŞTIRMA (C): aynı AuditProbeController isteklerinde AuditMiddleware ne görüyor (AUDITMW-01..04)?
// AuditActionFilterTests'in birebir karşılığıdır; farklar her testin yorumunda.

using System.Net;
using System.Net.Http.Headers;
using AjandaAI.Api.Auditing;
using AjandaAI.IntegrationTests.Auth;
using Serilog.Events;

namespace AjandaAI.IntegrationTests.Auditing;

public class AuditMiddlewareTests : AuthTestBase, IClassFixture<AuthApiFactory>
{
    public AuditMiddlewareTests(AuthApiFactory factory) : base(factory) { }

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

    private List<LogEvent> LogsFor(string template, int resourceId) =>
        Factory.Logs.Events.Where(e =>
            e.MessageTemplate.Text == template &&
            e.Properties.TryGetValue("ResourceId", out var v) && v is ScalarValue { Value: string s } && s == resourceId.ToString())
        .ToList();

    private static string Prop(LogEvent e, string name) => ((ScalarValue)e.Properties[name]).Value!.ToString()!;

    // AUDITMW-01: başarı. Middleware de etiketi, kullanıcıyı ve route id'yi görür; ek olarak gerçek durum kodunu (200).
    [Fact]
    public async Task AUDITMW_01_Success_middleware_sees_label_user_route_id_and_status_200()
    {
        var (userId, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        await PostProbeAsync(token, resourceId, "ok");

        var log = Assert.Single(LogsFor(AuditMiddleware.Template, resourceId));
        Assert.Equal("probe.ok", Prop(log, "AuditAction"));
        Assert.Equal(userId.ToString(), Prop(log, "UserId"));
        Assert.Equal("200", Prop(log, "StatusCode"));
        Assert.Equal("Success", Prop(log, "Outcome"));
    }

    // AUDITMW-02: 404. Filter "NotFound" (ResultType, anlamlı ad) görür; middleware yalnızca sayıyı (404) görür.
    [Fact]
    public async Task AUDITMW_02_Failure_middleware_sees_only_the_number_filter_sees_the_result_type()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        await PostProbeAsync(token, resourceId, "not-found");

        var mw = Assert.Single(LogsFor(AuditMiddleware.Template, resourceId));
        var filter = Assert.Single(LogsFor(AuditActionFilter.Template, resourceId));
        Assert.Equal("404", Prop(mw, "StatusCode"));
        Assert.Equal("Failure", Prop(mw, "Outcome"));
        Assert.Equal("NotFound", Prop(filter, "Outcome"));
    }

    // AUDITMW-03 (tuzak): exception. İstemci 500 alır ama middleware yakaladığı anda durum kodu HÂLÂ 200'dür;
    // 500'ü dıştaki ExceptionHandlingMiddleware sonradan yazar. Sıra: filter (en içte) → AuditMw → dış middleware.
    [Fact]
    public async Task AUDITMW_03_Exception_client_gets_500_but_middleware_saw_200_at_catch_time()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        var response = await PostProbeAsync(token, resourceId, "throws");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var mw = Assert.Single(LogsFor(AuditMiddleware.Template, resourceId));
        Assert.Equal("Exception", Prop(mw, "Outcome"));
        Assert.Equal("200", Prop(mw, "StatusCode"));

        var events = Factory.Logs.Events.ToList();
        var filter = Assert.Single(LogsFor(AuditActionFilter.Template, resourceId));
        var outer = events.Single(e =>
            e.MessageTemplate.Text.StartsWith("Yakalanmamış exception") &&
            e.Exception?.Message == $"Probe {resourceId} bilerek patladı.");
        Assert.True(events.IndexOf(filter) < events.IndexOf(mw), "Filter, middleware'den daha içeride; önce o loglar.");
        Assert.True(events.IndexOf(mw) < events.IndexOf(outer), "AuditMw, ExceptionHandlingMiddleware'in içinde.");
    }

    // AUDITMW-04: etiketsiz action → middleware de şeffaftır.
    [Fact]
    public async Task AUDITMW_04_Unmarked_action_writes_no_middleware_audit_log()
    {
        var (_, token) = await NewUserAsync();
        var resourceId = NewResourceId();

        await PostProbeAsync(token, resourceId, "unmarked");

        Assert.Empty(LogsFor(AuditMiddleware.Template, resourceId));
    }
}
