// Activity kayıtlarına okuma ve yazma erişim sözleşmesidir.
// Implementasyonu Infrastructure/Repositories/ActivityRepository.cs içindedir.
// Yazma metodları değişiklikleri kendi içinde kalıcı hale getirir (SaveChanges / transaction).
// Silme metodu yoktur: aktivite pasife alınır; pasife alma ve Start değişimi gönderilmemiş hatırlatmaları aynı işlemde senkronlar (ADR 0029).

using AjandaAI.Application.Activities.Dtos;
using AjandaAI.Application.Common;
using AjandaAI.Domain.Entities;

namespace AjandaAI.Application.Activities;

public interface IActivityRepository
{
    /// <summary>Yalnızca verilen kullanıcının aktif kayıtlarını filtreleyip sayfalar (önce count, sonra Skip/Take).</summary>
    Task<PagedResult<Activity>> GetPagedAsync(ActivityFilterDto filter, int userId, CancellationToken cancellationToken = default);

    /// <summary>Sahiplik koşulu sorgunun içindedir: WHERE id = @id AND user_id = @userId (ADR 0018).</summary>
    Task<Activity?> GetByIdForUserAsync(int id, int userId, CancellationToken cancellationToken = default);

    /// <summary>Kayıt var mı (sahibi önemsiz). Yalnızca yetkisiz erişim logu için, hata yolunda çağrılır.</summary>
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    Task AddAsync(Activity activity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Aktiviteyi kaydeder. startShift sıfır değilse gönderilmemiş hatırlatmalar o kadar kaydırılır, kaydırma
    /// sonrası RemindAt &lt;= now olanlar silinir; hepsi tek SaveChanges / tek transaction (ADR 0029 Karar 2–3).
    /// startShift sıfırsa hatırlatmalara dokunulmaz.
    /// </summary>
    Task UpdateAsync(Activity activity, TimeSpan startShift, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sahiplik koşullu (WHERE id AND user_id): aktif aktiviteyi pasife alır ve gönderilmemiş hatırlatmalarını
    /// aynı transaction'da hard delete eder (ADR 0029 Karar 1). Aktivite zaten pasifse hiçbir şey değişmez.
    /// </summary>
    Task DeactivateAsync(int id, int userId, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Seriyi ve oluşumlarını (varsa hatırlatmalarıyla) tek SaveChanges / tek transaction ile kaydeder (ADR 0022).</summary>
    Task AddSeriesAsync(ActivitySeries series, IReadOnlyList<Activity> activities, CancellationToken cancellationToken = default);

    /// <summary>Sahiplik sorgunun içindedir: WHERE id = @id AND user_id = @userId.</summary>
    Task<ActivitySeries?> GetSeriesForUserAsync(int seriesId, int userId, CancellationToken cancellationToken = default);

    /// <summary>Seri var mı (sahibi önemsiz). Yalnızca yetkisiz erişim logu için.</summary>
    Task<bool> SeriesExistsAsync(int seriesId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Serinin Start >= fromUtc olan aktif oluşumlarını pasife alır; etkilenen sayıyı döner.
    /// O oluşumların gönderilmemiş hatırlatmaları aynı transaction'da silinir (ADR 0029 Karar 1).
    /// </summary>
    Task<int> DeactivateSeriesFromAsync(int seriesId, int userId, DateTimeOffset fromUtc, DateTimeOffset now, CancellationToken cancellationToken = default);
}
