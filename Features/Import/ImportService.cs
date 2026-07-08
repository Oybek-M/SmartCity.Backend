using ClosedXML.Excel;
using ExcelDataReader;
using SmartCity.Api.Services;
using System.Data;
using System.Globalization;
using System.Text;

namespace SmartCity.Api.Features.Import;

public class ImportService(ImportModuleRegistry registry)
{
    public async Task<PreviewResult> PreviewAsync(
        string moduleKey, Stream fileStream, string fileName, int? orgId = null, CancellationToken ct = default)
    {
        var module = registry.Get(moduleKey)
            ?? throw new KeyNotFoundException($"Import moduli topilmadi: '{moduleKey}'");

        var fields = await module.GetFieldsAsync(orgId, ct);
        var (headers, rows) = ParseFile(fileStream, fileName);
        var mapping = ColumnMapper.AutoMap(headers, fields);
        var detectedScript = DetectScript(headers, rows);

        var errors = new List<RowError>();
        var previewRows = rows.Take(50).ToList();

        for (int i = 0; i < previewRows.Count; i++)
        {
            var row = BuildMappedRow(previewRows[i], headers, mapping, fields, detectedScript);
            ValidateRow(i + 2, row, fields, errors);
        }

        return new PreviewResult(
            OriginalHeaders: headers,
            MappedTo: mapping,
            Rows: previewRows.Take(10)
                .Select(r => BuildMappedRow(r, headers, mapping, fields, detectedScript))
                .ToList(),
            TotalRows: rows.Count,
            Errors: errors,
            DetectedScript: detectedScript
        );
    }

    public async Task<CommitResult> CommitAsync(
        string moduleKey, Stream fileStream, string fileName,
        CommitOptions options, int orgId, CancellationToken ct = default)
    {
        var module = registry.Get(moduleKey)
            ?? throw new KeyNotFoundException($"Import moduli topilmadi: '{moduleKey}'");

        var fields = await module.GetFieldsAsync(orgId, ct);
        var (headers, rows) = ParseFile(fileStream, fileName);
        var errors = new List<RowError>();
        var validRows = new List<Dictionary<string, string?>>();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = BuildMappedRow(rows[i], headers, options.Mapping, fields, options.TargetScript);
            var rowErrors = new List<RowError>();
            ValidateRow(i + 2, row, fields, rowErrors);

            if (rowErrors.Count > 0 && !options.SkipErrors)
                errors.AddRange(rowErrors);
            else
                validRows.Add(row);
        }

        if (errors.Count > 0 && !options.SkipErrors)
            return new CommitResult(0, 0, rows.Count, errors);

        return await module.CommitAsync(validRows, options, orgId, ct);
    }

    public async Task<byte[]> GenerateTemplateAsync(string moduleKey, int? orgId = null, CancellationToken ct = default)
    {
        var module = registry.Get(moduleKey)
            ?? throw new KeyNotFoundException($"Import moduli topilmadi: '{moduleKey}'");

        var fields = await module.GetFieldsAsync(orgId, ct);

        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Import");

        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            var cell = ws.Cell(1, i + 1);
            cell.Value = field.Aliases.FirstOrDefault() ?? field.Key;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightBlue;

            // Type hint in row 2
            ws.Cell(2, i + 1).Value = field.Type switch
            {
                FieldType.Gps    => "40.123456,72.654321",
                FieldType.Number => "0",
                FieldType.Date   => "2026-01-01",
                _                => ""
            };
            ws.Cell(2, i + 1).Style.Font.Italic = true;
            ws.Cell(2, i + 1).Style.Font.FontColor = XLColor.Gray;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private static (List<string> Headers, List<List<string?>> Rows) ParseFile(Stream stream, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => ParseXlsx(stream),
            ".xls"  => ParseXls(stream),
            _       => throw new NotSupportedException($"Fayl formati qo'llab-quvvatlanmaydi: {ext}. Faqat .xlsx yoki .xls")
        };
    }

    private static (List<string>, List<List<string?>>) ParseXlsx(Stream stream)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheet(1);
        var allRows = ws.RangeUsed()?.RowsUsed().ToList();
        if (allRows == null || allRows.Count == 0) return ([], []);

        var headers = allRows[0].Cells()
            .Select(c => c.GetValue<string>().Trim())
            .ToList();

        var data = allRows.Skip(1).Select(row =>
            Enumerable.Range(1, headers.Count)
                .Select(col =>
                {
                    var v = row.Cell(col).GetValue<string>().Trim();
                    return string.IsNullOrEmpty(v) ? null : v;
                })
                .ToList() as List<string?>
        ).ToList();

        return (headers, data);
    }

    private static (List<string>, List<List<string?>>) ParseXls(Stream stream)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var reader = ExcelReaderFactory.CreateBinaryReader(stream);
        var ds = reader.AsDataSet(new ExcelDataSetConfiguration
        {
            ConfigureDataTable = _ => new ExcelDataTableConfiguration { UseHeaderRow = true }
        });

        if (ds.Tables.Count == 0) return ([], []);
        var table = ds.Tables[0];

        var headers = table.Columns.Cast<DataColumn>()
            .Select(c => c.ColumnName.Trim()).ToList();

        var rows = table.Rows.Cast<DataRow>()
            .Select(r => headers.Select(h =>
            {
                var v = r[h]?.ToString()?.Trim();
                return string.IsNullOrEmpty(v) ? null : v;
            }).ToList() as List<string?>)
            .ToList();

        return (headers, rows);
    }

    private static Dictionary<string, string?> BuildMappedRow(
        List<string?> rawRow,
        List<string> headers,
        IReadOnlyList<string?> mapping,
        IReadOnlyList<FieldDef> fields,
        string targetScript)
    {
        var row = new Dictionary<string, string?>();

        for (int i = 0; i < Math.Min(rawRow.Count, mapping.Count); i++)
        {
            var fieldKey = mapping[i];
            if (fieldKey == null) continue;

            var field = fields.FirstOrDefault(f => f.Key == fieldKey);
            var value = rawRow[i];

            if (value != null && field?.Type == FieldType.Text)
            {
                value = UzTransliterator.NormalizeApostrophes(value);
                if (targetScript == "latin" && UzTransliterator.HasCyrillic(value))
                    value = UzTransliterator.CyrToLat(value);
                else if (targetScript == "cyrillic" && UzTransliterator.HasLatin(value))
                    value = UzTransliterator.LatToCyr(value);
            }

            row[fieldKey] = value;
        }

        return row;
    }

    private static void ValidateRow(
        int rowIndex,
        Dictionary<string, string?> row,
        IReadOnlyList<FieldDef> fields,
        List<RowError> errors)
    {
        foreach (var field in fields)
        {
            row.TryGetValue(field.Key, out var value);

            if (string.IsNullOrWhiteSpace(value))
            {
                if (field.Required)
                    errors.Add(new RowError(rowIndex, field.Key, "Majburiy maydon bo'sh"));
                continue;
            }

            switch (field.Type)
            {
                case FieldType.Gps when GpsParser.TryParse(value) == null:
                    errors.Add(new RowError(rowIndex, field.Key,
                        $"GPS format noto'g'ri: '{value}'", "Misol: 40.782345,72.360123"));
                    break;

                case FieldType.Number when !double.TryParse(value,
                    NumberStyles.Any, CultureInfo.InvariantCulture, out _):
                    errors.Add(new RowError(rowIndex, field.Key, $"Raqam kutilmoqda: '{value}'"));
                    break;

                case FieldType.Date when !DateTime.TryParse(value, out _):
                    errors.Add(new RowError(rowIndex, field.Key, $"Sana formati noto'g'ri: '{value}'"));
                    break;
            }
        }
    }

    private static string DetectScript(List<string> headers, List<List<string?>> rows)
    {
        int cyr = 0, lat = 0;

        foreach (var h in headers)
        {
            if (UzTransliterator.HasCyrillic(h)) cyr++;
            else if (UzTransliterator.HasLatin(h)) lat++;
        }

        foreach (var row in rows.Take(5))
        foreach (var cell in row.Where(c => c != null))
        {
            if (UzTransliterator.HasCyrillic(cell!)) cyr++;
            else if (UzTransliterator.HasLatin(cell!)) lat++;
        }

        return cyr > lat ? "cyrillic" : "latin";
    }
}
