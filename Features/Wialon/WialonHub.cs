// backend/SmartCity.Api/Features/Wialon/WialonHub.cs
using Microsoft.AspNetCore.SignalR;

namespace SmartCity.Api.Features.Wialon;

public sealed class WialonHub(WialonService wialonService) : Hub
{
    // Yangi client ulanganda darhol mavjud mashinalarni yuborish
    // (poll siklini kutmasdan)
    public override async Task OnConnectedAsync()
    {
        var vehicles = await wialonService.GetVehiclesAsync();
        await Clients.Caller.SendAsync("ReceiveVehicles", vehicles);
        await base.OnConnectedAsync();
    }
}
