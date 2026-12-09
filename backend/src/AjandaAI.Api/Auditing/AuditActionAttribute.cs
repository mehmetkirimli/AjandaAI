// Bir action'ı "denetlenecek işlem" olarak işaretleyen etikettir; kendi başına hiçbir şey yapmaz.
// Etiketi AuditActionFilter okur (endpoint metadata) ve action bittikten sonra standart bir audit logu yazar.
// Attribute argümanları derleme zamanı sabiti olmak zorundadır; bu yüzden içine servis (ILogger vb.) verilemez.

namespace AjandaAI.Api.Auditing;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class AuditActionAttribute : Attribute
{
    public AuditActionAttribute(string action)
    {
        Action = action;
    }

    /// <summary>İşlemin sabit adı, örn. "activity.deactivate". Log'da {AuditAction} alanıdır.</summary>
    public string Action { get; }
}
