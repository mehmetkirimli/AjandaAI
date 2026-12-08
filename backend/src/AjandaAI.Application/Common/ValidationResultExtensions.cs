// FluentValidation sonucundan istemciye dönecek hata mesajlarını çıkarır.
// Validator yine serviste elle çağrılır (ADR 0010); bu yalnızca sonucu listeye çevirme tekrarını kaldırır.
// Hata yanıtı ApiResponse<T>.ValidationFailed ile üretilir; log satırları bağlamları farklı olduğu için serviste kalır.

using FluentValidation.Results;

namespace AjandaAI.Application.Common;

public static class ValidationResultExtensions
{
    public static List<string> ErrorMessages(this ValidationResult result) =>
        result.Errors.Select(e => e.ErrorMessage).ToList();
}
