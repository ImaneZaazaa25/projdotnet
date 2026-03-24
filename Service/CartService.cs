using StackExchange.Redis;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Models;

namespace WebApplication1.Services
{
    public interface ICartService
    {
        Task<List<CartItemDTO>> GetCartAsync(string userId);
        Task AddToCartAsync(string userId, CartItemDTO item);
        Task UpdateQuantityAsync(string userId, int productId, int quantity);
        Task RemoveFromCartAsync(string userId, int productId);
        Task ClearCartAsync(string userId);
    }

    public class CartService : ICartService
    {
        private readonly IDatabase _redis;
        private readonly string _cartPrefix = "cart:";

        public CartService(IConnectionMultiplexer redis)
        {
            _redis = redis.GetDatabase();
        }

        public async Task<List<CartItemDTO>> GetCartAsync(string userId)
        {
            var key = $"{_cartPrefix}{userId}";
            var cartJson = await _redis.StringGetAsync(key);

            if (string.IsNullOrEmpty(cartJson))
                return new List<CartItemDTO>();

            return JsonSerializer.Deserialize<List<CartItemDTO>>(cartJson) ?? new List<CartItemDTO>();
        }

        public async Task AddToCartAsync(string userId, CartItemDTO newItem)
        {
            var cart = await GetCartAsync(userId);
            var existingItem = cart.FirstOrDefault(item => item.Id == newItem.Id);

            if (existingItem != null)
            {
                existingItem.Quantite += newItem.Quantite;
            }
            else
            {
                cart.Add(newItem);
            }

            await SaveCartAsync(userId, cart);
        }

        public async Task UpdateQuantityAsync(string userId, int productId, int quantity)
        {
            var cart = await GetCartAsync(userId);
            var item = cart.FirstOrDefault(item => item.Id == productId);

            if (item != null)
            {
                if (quantity <= 0)
                {
                    cart.Remove(item);
                }
                else
                {
                    item.Quantite = quantity;
                }
            }

            await SaveCartAsync(userId, cart);
        }

        public async Task RemoveFromCartAsync(string userId, int productId)
        {
            var cart = await GetCartAsync(userId);
            cart.RemoveAll(item => item.Id == productId);
            await SaveCartAsync(userId, cart);
        }

        public async Task ClearCartAsync(string userId)
        {
            var key = $"{_cartPrefix}{userId}";
            await _redis.KeyDeleteAsync(key);
        }

        private async Task SaveCartAsync(string userId, List<CartItemDTO> cart)
        {
            var key = $"{_cartPrefix}{userId}";
            var cartJson = JsonSerializer.Serialize(cart);

            // Expiration après 30 jours d'inactivité
            await _redis.StringSetAsync(key, cartJson, TimeSpan.FromDays(30));
        }

    
    }
}