namespace SmartCity.Api.Features.Import;

public enum FieldType { Text, Number, Gps, Date }

public record FieldDef(
    string Key,
    string[] Aliases,
    FieldType Type,
    bool Required
);

public record RowError(int RowIndex, string Field, string Message, string? Suggestion = null);

public record PreviewResult(
    IReadOnlyList<string> OriginalHeaders,
    IReadOnlyList<string?> MappedTo,
    IReadOnlyList<Dictionary<string, string?>> Rows,
    int TotalRows,
    IReadOnlyList<RowError> Errors,
    string DetectedScript
);

public record CommitOptions(
    IReadOnlyList<string?> Mapping,
    string TargetScript,
    bool SkipErrors
);

public record CommitResult(int Inserted, int Updated, int Skipped, IReadOnlyList<RowError> Errors);

public interface IImportModule
{
    string Key { get; }
    IReadOnlyList<FieldDef> Fields { get; }
    Task<CommitResult> CommitAsync(
        IReadOnlyList<Dictionary<string, string?>> rows,
        CommitOptions options,
        int orgId,
        CancellationToken ct = default);

    // Tashkilot turiga (sector) qarab maydonlar to'plamini moslashtirish uchun.
    // Standart holatda barcha modullar Fields'ni o'zgarishsiz qaytaradi.
    Task<IReadOnlyList<FieldDef>> GetFieldsAsync(int? orgId, CancellationToken ct = default)
        => Task.FromResult(Fields);
}
