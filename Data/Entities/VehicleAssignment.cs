namespace SmartCity.Api.Data.Entities;

// Toza hudud — chiqindi mashinasi (Wialon GPS orqali kuzatiladi) qaysi
// mahallaga (Mfy) qaysi kunda va soatda biriktirilganini bildiradi.
public class VehicleAssignment : BaseEntity
{
    public int    WialonVehicleId { get; set; }
    public string VehicleName     { get; set; } = ""; // Wialon'dan keshlangan nom (offline holat uchun)
    public int    MfyId           { get; set; }
    public int    Kun             { get; set; } = 0; // 0=Dushanba ... 6=Yakshanba
    public string Boshlanish      { get; set; } = "";
    public string Tugash          { get; set; } = "";
    public string? Izoh           { get; set; }

    public Mfy Mfy { get; set; } = null!;
}
