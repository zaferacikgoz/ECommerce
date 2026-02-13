using System.Net.Http.Json;
using ECommerce.Order.Application.Interfaces;
using ECommerce.Shared.Contracts.Events;

namespace ECommerce.Order.Infrastructure.Services;

public class StockReleaseService : IStockReleaseService
{
    private readonly HttpClient _http;

    public StockReleaseService(HttpClient http)
    {
        _http = http;
    }

    public async Task ReleaseAsync(Guid orderId, IReadOnlyList<OrderItemDto> items, CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return;

        var request = new { OrderId = orderId, Items = items.ToList() };
        var response = await _http.PostAsJsonAsync("/api/stock/release", request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
