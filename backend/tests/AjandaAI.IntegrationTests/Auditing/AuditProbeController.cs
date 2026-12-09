// YALNIZCA testlerde (AuthApiFactory application part'ı ile) eklenen yardımcı controller.
// [AuditAction] filter'ının davranışını gerçek iş kodundan bağımsız doğrular: başarı, başarısız sonuç,
// action içinde exception ve etiketsiz action (AUDIT-01..04).

using AjandaAI.Api.Auditing;
using AjandaAI.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace AjandaAI.IntegrationTests.Auditing;

[ApiController]
[Route("test-audit-probe/{id:int}")]
public class AuditProbeController : ControllerBase
{
    [AuditAction("probe.ok")]
    [HttpPost("ok")]
    public ApiResponse<int> Ok(int id) => ApiResponse<int>.Ok(id);

    [AuditAction("probe.not-found")]
    [HttpPost("not-found")]
    public ApiResponse<int> Missing(int id) => ApiResponse<int>.NotFound($"Probe {id} bulunamadı.");

    [AuditAction("probe.throws")]
    [HttpPost("throws")]
    public ApiResponse<int> Throws(int id) => throw new InvalidOperationException($"Probe {id} bilerek patladı.");

    [HttpPost("unmarked")]
    public ApiResponse<int> Unmarked(int id) => ApiResponse<int>.Ok(id);
}
