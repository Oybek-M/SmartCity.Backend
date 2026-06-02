namespace SmartCity.Api.Data.Entities;

public class KnowledgeResource : BaseEntity
{
    public string  Title         { get; set; } = string.Empty;
    public string? Description   { get; set; }
    public string? Category      { get; set; }   // Texnologiya | Qishloq xo'jaligi | Sog'liqni saqlash | Huquq | Iqtisodiyot | Boshqa
    public string? ResourceType  { get; set; }   // Kurs | Kitob | Maqola | Video | Seminar | Boshqa
    public string? Author        { get; set; }
    public int?    PublishedYear { get; set; }
    public string? Url           { get; set; }
    public string? Tags          { get; set; }   // comma-separated
}
