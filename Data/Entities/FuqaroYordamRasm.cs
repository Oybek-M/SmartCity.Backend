namespace SmartCity.Api.Data.Entities;

public class FuqaroYordamRasm
{
    public int    Id             { get; set; }
    public int    FuqaroYordamId { get; set; }
    public string FilePath       { get; set; } = "";  // masalan: /uploads/norozi-kayfiyat/{guid}.jpg

    public FuqaroYordam FuqaroYordam { get; set; } = null!;
}
