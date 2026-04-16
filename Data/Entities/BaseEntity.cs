namespace SmartCity.Api.Data.Entities;

public abstract class BaseEntity
{
    public int Id { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; } = false;
    public int? CreatorId { get; set; }
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public int? EditorId { get; set; }
    public DateTime? EditedDate { get; set; }
    public int? DeletorId { get; set; }
    public DateTime? DeletedDate { get; set; }
}
