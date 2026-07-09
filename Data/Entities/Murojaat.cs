namespace SmartCity.Api.Data.Entities;

/// <summary>
/// 24/7 Murojaat — fuqarolardan Telegram Bot orqali keladigan murojaatlar.
/// Bot integratsiyasi keyinchalik qo'shiladi; hozir manual CRUD ishlaydi.
/// </summary>
public class Murojaat
{
    public int      Id           { get; set; }

    // ── Yuboruvchi ────────────────────────────────────────────────────
    /// <summary>Telegram chat ID (bot integratsiyasida to'ldiriladi)</summary>
    public long?    BotChatId    { get; set; }
    public string   IsmFamiliya  { get; set; } = "";
    public string?  Telefon      { get; set; }

    // ── Murojaat tafsiloti ────────────────────────────────────────────
    public string   Matn         { get; set; } = "";
    public string   Kategoriya   { get; set; } = "Boshqa";   // Yo'l, Suv, Elektr, Uy-joy, Kommunal, Boshqa
    public string   Holat        { get; set; } = "Kutilmoqda"; // Kutilmoqda | Ko'rib chiqilmoqda | Hal qilindi | Rad etildi

    // ── Javob ─────────────────────────────────────────────────────────
    public string?  JavobMatni   { get; set; }
    public DateTime?JavobVaqti   { get; set; }
    public int?     JavobBerganId{ get; set; }

    // ── MFY va Tashkilot ─────────────────────────────────────────────
    public int?      MfyId         { get; set; }
    public string?   MfyNomi       { get; set; }
    public int?      TashkilotId   { get; set; }
    public string?   TashkilotNomi { get; set; }
    public DateTime? Deadline      { get; set; }

    // ── Meta ──────────────────────────────────────────────────────────
    public DateTime KirimVaqti   { get; set; } = DateTime.UtcNow;
    public bool     IsDeleted    { get; set; } = false;

    public Mfy?          Mfy          { get; set; }
    public Organization? Tashkilot    { get; set; }
}
