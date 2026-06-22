namespace SmartCity.Api.Features.Import.Modules;

// FAZA 2 da to'ldiriladi — Cemetery entity yaratilgandan keyin real CommitAsync yoziladi
public class QabristonImportModule : IImportModule
{
    public string Key => "qabriston";

    public IReadOnlyList<FieldDef> Fields { get; } =
    [
        new("nomi",      ["Nomi", "Nom", "Название", "name"],                             FieldType.Text,   true),
        new("tuman",     ["Tuman", "Район", "district"],                                  FieldType.Text,   true),
        new("gps",       ["GPS", "Koordinata", "Координаты", "lat_lon", "location"],       FieldType.Gps,    false),
        new("maydoni",   ["Maydoni (ga)", "Maydon", "Площадь", "area"],                    FieldType.Number, false),
        new("qabrlar",   ["Qabrlar soni", "Qabrlar", "Количество могил", "graves"],        FieldType.Number, false),
        new("mas_ism",   ["Mas'ul ismi", "Mas'ul", "Ответственный", "manager"],            FieldType.Text,   false),
        new("mas_tel",   ["Mas'ul telefon", "Telefon", "Телефон", "phone"],                FieldType.Text,   false),
        new("izoh",      ["Izoh", "Eslatma", "Примечание", "note"],                        FieldType.Text,   false),
    ];

    public Task<CommitResult> CommitAsync(
        IReadOnlyList<Dictionary<string, string?>> rows,
        CommitOptions options,
        CancellationToken ct = default)
    {
        // FAZA 2: Cemetery entity va DbContext integratsiyasi bu yerga qo'shiladi
        throw new NotImplementedException(
            "Qabriston import FAZA 2 da implement qilinadi (Cemetery entity kerak).");
    }
}
