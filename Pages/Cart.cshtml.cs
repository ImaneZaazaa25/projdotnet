// Pages/CartModel.cshtml.cs - VERSION SIMPLIFIÉE
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Services;
using System.Text.Json;
using WebApplication1.DTO;

namespace WebApplication1.Pages
{
    public class CartModel : PageModel
    {
        private readonly ICartService _cartService;
        private readonly IProductService _productService;
        private readonly ILogger<CartModel> _logger;

        // Utilisez directement CartItem de votre service
        public List<CartItemDTO> CartItems { get; set; } = new();
        public decimal SubTotal { get; set; }
        public decimal Total { get; set; }
        public int ItemCount { get; set; }

        public CartModel(
            ICartService cartService,
            IProductService productService,
            ILogger<CartModel> logger)
        {
            _cartService = cartService;
            _productService = productService;
            _logger = logger;
        }

        public async Task<IActionResult> OnGetAsync()
        {
            await LoadCartData();
            return Page();
        }

        private async Task LoadCartData()
        {
            var userId = GetUserId();
            CartItems = await _cartService.GetCartAsync(userId);

            CalculateTotals();
        }

        private void CalculateTotals()
        {
            SubTotal = CartItems.Sum(item => item.Prix * item.Quantite);
            Total = SubTotal; // Ajoutez taxes/frais si besoin
            ItemCount = CartItems.Sum(item => item.Quantite);
        }

        /* private string GetUserId()
         {
             // Logique existante...
             return HttpContext.Session.Id;
         }*/
        // Pages/CartModel.cshtml.cs
        private string GetUserId()
        {
            try
            {
                // Version ultra-simple pour déboguer
                var cartId = Request.Cookies["cart_id"];

                if (string.IsNullOrEmpty(cartId))
                {
                    cartId = Guid.NewGuid().ToString();

                    // Cookie simple sans options complexes
                    Response.Cookies.Append("cart_id", cartId);
                }

                return $"cart:{cartId}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans GetUserId");
                return "error:default"; // Fallback
            }
        }

        // ============ HANDLERS ============

        public async Task<IActionResult> OnGetCartData()
        {
            try
            {
                await LoadCartData();

                return new JsonResult(new  // CartResponse n'est pas nécessaire
                {
                    success = true,
                    items = CartItems,      // Utilisez directement CartItem
                    subTotal = SubTotal,
                    total = Total,
                    count = ItemCount
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnGetCartData");
                return new JsonResult(new
                {
                    success = false,
                    error = "Erreur lors du chargement du panier"
                });
            }
        }

        public async Task<IActionResult> OnPostAddToCart([FromForm] int productId, [FromForm] int quantity = 1)
        {
            try
            {
                // 1. Récupérer le vrai produit
                var productDto = await _productService.GetProductByIdAsync(productId);
                if (productDto == null)
                {
                    return new JsonResult(new
                    {
                        success = false,
                        error = "Produit non trouvé"
                    });
                }

                // 2. Créer un CartItem avec les VRAIES données
                var cartItem = new CartItemDTO
                {
                    Id = productDto.Id,
                    Nom = productDto.Nom,            // Vrai nom
                    Prix = productDto.Prix,          // Vrai prix
                    Quantite = quantity,
                    Image = productDto.ImageUrl       // Vraie image
                };

                // 3. Ajouter au panier Redis
                var userId = GetUserId();
                await _cartService.AddToCartAsync(userId, cartItem);

                // 4. Retourner la réponse
                await LoadCartData(); // Recharger pour avoir les totaux à jour

                return new JsonResult(new
                {
                    success = true,
                    message = $"{productDto.Nom} ajouté au panier",
                    count = ItemCount,
                    productName = productDto.Nom
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnPostAddToCart");
                return new JsonResult(new
                {
                    success = false,
                    error = "Erreur lors de l'ajout au panier"
                });
            }
        }

        // AJOUTEZ CES HANDLERS MANQUANTS :

        public async Task<IActionResult> OnPostUpdateQuantity([FromForm] int productId, [FromForm] int quantity)
        {
            try
            {
                var userId = GetUserId();
                await _cartService.UpdateQuantityAsync(userId, productId, quantity);

                await LoadCartData();

                return new JsonResult(new
                {
                    success = true,
                    message = "Quantité mise à jour",
                    subTotal = SubTotal,
                    total = Total,
                    count = ItemCount
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnPostUpdateQuantity");
                return new JsonResult(new
                {
                    success = false,
                    error = "Erreur lors de la mise à jour"
                });
            }
        }

        public async Task<IActionResult> OnPostRemoveItem([FromForm] int productId)
        {
            try
            {
                var userId = GetUserId();
                await _cartService.RemoveFromCartAsync(userId, productId);

                await LoadCartData();

                return new JsonResult(new
                {
                    success = true,
                    message = "Article supprimé",
                    subTotal = SubTotal,
                    total = Total,
                    count = ItemCount
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnPostRemoveItem");
                return new JsonResult(new
                {
                    success = false,
                    error = "Erreur lors de la suppression"
                });
            }
        }

        public async Task<IActionResult> OnPostClearCart()
        {
            try
            {
                var userId = GetUserId();
                await _cartService.ClearCartAsync(userId);

                CartItems = new List<CartItemDTO>();
                CalculateTotals();

                return new JsonResult(new
                {
                    success = true,
                    message = "Panier vidé",
                    count = 0,
                    subTotal = 0m,
                    total = 0m
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnPostClearCart");
                return new JsonResult(new
                {
                    success = false,
                    error = "Erreur lors du vidage du panier"
                });
            }
        }
    }
}