namespace SmartCity.Api.Data.Entities;

public class ObodonStatistic : BaseEntity
{
    public int     Year             { get; set; }
    public double? IrrigatedLandHa  { get; set; }
    public long?   TreeCount        { get; set; }
    public long?   FlowerCount      { get; set; }
    public int?    VehicleTotal     { get; set; }
    public int?    VehicleWorking   { get; set; }
}
