namespace SmartCity.Api.Features.Import;

public class ImportModuleRegistry
{
    private readonly Dictionary<string, IImportModule> _modules = new();

    public void Register(IImportModule module) => _modules[module.Key] = module;

    public IImportModule? Get(string key) =>
        _modules.GetValueOrDefault(key);

    public IReadOnlyCollection<string> Keys => _modules.Keys;
}
