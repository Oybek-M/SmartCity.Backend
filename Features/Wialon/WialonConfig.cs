// backend/SmartCity.Api/Features/Wialon/WialonConfig.cs
namespace SmartCity.Api.Features.Wialon;

public sealed class WialonConfig
{
    public string BaseUrl             { get; init; } = "https://2.wialon.uz";
    public string Username            { get; init; } = "";
    public string Password            { get; init; } = "";
    public int    PollIntervalSeconds { get; init; } = 10;

    /// <summary>
    /// Vaqtinchalik: brauzer sessiyasidan olingan eid.
    /// Agar to'ldirilsa — login o'tkazib yuboriladi, shu eid ishlatiladi.
    /// Muddati tugaganda yangi eid kerak (brauzer console: wialon.core.Session.getInstance().getId())
    /// </summary>
    public string ManualEid           { get; init; } = "";
}
