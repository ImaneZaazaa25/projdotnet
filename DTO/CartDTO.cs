// DTOs/CartDTO.cs
namespace WebApplication1.DTO
{
    // Seul DTO nécessaire pour les items du panier
    public class CartItemDTO
    {
        public int Id { get; set; }
        public string Nom { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Prix { get; set; }
        public int Quantite { get; set; }

        // Propriété calculée (pas stockée en DB)
        public decimal TotalItem => Prix * Quantite;

        public string Image { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool EnStock { get; set; } = true;
        public int StockDisponible { get; set; }
        public int ProductId { get; set; } // Même que Id, mais plus explicite
    }

    // Pour les réponses API seulement (pas un DTO stocké)
    public class CartResponse
    {
        public List<CartItemDTO> Items { get; set; } = new();
        public decimal SubTotal { get; set; }
        public decimal Total { get; set; }
        public int ItemCount { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    // Optionnel: Pour les requêtes POST/PUT
    public class UpdateCartRequest
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }
}