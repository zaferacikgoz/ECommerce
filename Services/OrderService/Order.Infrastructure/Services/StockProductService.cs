using System.Net.Http.Json;
using ECommerce.Order.Application.Interfaces;

namespace ECommerce.Order.Infrastructure.Services;

public class StockProductService : IProductService
{
    private readonly HttpClient _http;

    public StockProductService(HttpClient http)
    {
        _http = http;
    }

    public async Task<bool> ExistsAsync(Guid productId)
    {
        var invalid = await GetInvalidProductIdsAsync([productId]);
        return invalid.Count == 0;
    }

    public async Task<IReadOnlyList<Guid>> GetInvalidProductIdsAsync(IReadOnlyList<Guid> productIds)
    {
        if (productIds.Count == 0)
            return [];

        var request = new { ProductIds = productIds.ToList() };
        var response = await _http.PostAsJsonAsync("/api/products/validate", request);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ValidateResponse>();
        return result?.InvalidIds ?? [];
    }

    private record ValidateResponse(List<Guid> InvalidIds);
}
