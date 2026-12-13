using EShop.Api.DTO.Shipments;

namespace EShop.Api.Services.Interfaces;

public interface IShipmentService
{
    Task<ShipmentResponse> CreateAsync(string senderId, CreateShipmentRequest request);
    Task<List<ShipmentResponse>> GetMyShipmentsAsync(string userId);
    Task<ShipmentResponse?> GetByIdAsync(int id, string userId);
    Task<ShipmentResponse> MarkAsShippedAsync(int id, string senderId, string? trackingCode);
    Task<ShipmentResponse> SimulateArrivalAsync(int id, string userId);
    Task<ShipmentResponse> ConfirmReceivedAsync(int id, string currentUserId);
    Task CancelAsync(int id, string senderId);
}