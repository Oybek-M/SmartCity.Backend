// backend/SmartCity.Api/Features/Wialon/WialonModels.cs
namespace SmartCity.Api.Features.Wialon;

public sealed record WialonVehicle(
    long   Id,
    string Name,
    double Lat,
    double Lon,
    double Speed,
    string Status,    // "moving" | "stopped" | "offline"
    long   LastUpdate // Unix timestamp (seconds)
);

public sealed record WialonStatus(
    bool      IsConnected,
    string    EidMasked,
    DateTime? ExpiresAt,
    string    Source,
    bool      FileExists
);

public sealed record EidUpdateRequest(string Eid);
