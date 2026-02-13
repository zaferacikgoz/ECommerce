using System.Net.Http.Json;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Infrastructure.Services;

public class StockReserveService : IStockReserveService
{
    private readonly HttpClient _http;

    public StockReserveService(HttpClient http)
    {
        _http = http;
    }

    public async Task<(bool Success, IReadOnlyList<OrderItemDto>? FailedItems)> ReserveAsync(
        Guid orderId,
        string email,
        IReadOnlyList<OrderItemDto> items,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return (true, null);

        var request = new ReserveRequest(orderId, email, items.ToList(), phoneNumber);
        var response = await _http.PostAsJsonAsync("/api/stock/reserve", request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<ReserveResponse>(cancellationToken);
        return (result?.Success ?? false, result?.FailedItems);
    }

    private record ReserveRequest(Guid OrderId, string Email, List<OrderItemDto> Items, string? PhoneNumber);
    private record ReserveResponse(bool Success, List<OrderItemDto>? FailedItems);
}
