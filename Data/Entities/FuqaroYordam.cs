namespace SmartCity.Api.Data.Entities;

/// <summary>
/// "Norozi kayfiyat" (Yordam jurnali) — mahalla xodimi fuqarolarga ko'rsatgan
/// yordamni bir martalik voqea sifatida qayd etadi. Bitta fuqaroga bir necha
/// marta yozuv qo'shilishi mumkin — har biri alohida FuqaroYordam yozuvi.
/// </summary>
public class FuqaroYordam : BaseEntity
{
    public int    OrgId       { get; set; }   // qo'shgan xodimning tashkiloti
    public string IsmFamiliya { get; set; } = "";
    public int    MfyId       { get; set; }
    public string Kocha       { get; set; } = "";
    public string? TelRaqam   { get; set; }
    public string Tavsif      { get; set; } = "";

    public Mfy          Mfy { get; set; } = null!;
    public Organization Org { get; set; } = null!;
    public List<FuqaroYordamRasm> Rasmlar { get; set; } = new();
}
