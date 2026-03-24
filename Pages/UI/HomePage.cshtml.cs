using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using WebApplication1.Models;
using WebApplication1.Service;

namespace WebApplication1.Pages.UI
{
    [IgnoreAntiforgeryToken]
    public class HomePageModel : PageModel
    {
        private readonly ApplicationDbContext _context;
        private readonly RagGoogleAIService _ragGoogleAIService;
        private readonly ProductVectorStoreService _productVectorStoreService;
        private readonly IConnectionMultiplexer _redis;
        private readonly IMemoryCache _cache;
        private readonly ILogger<HomePageModel> _logger;

        public HomePageModel(
            ApplicationDbContext context,
            RagGoogleAIService ragGoogleAIService,
            ProductVectorStoreService productVectorStoreService,
            IConnectionMultiplexer redis,
            IMemoryCache cache,
            ILogger<HomePageModel> logger)
        {
            _context = context;
            _ragGoogleAIService = ragGoogleAIService;
            _productVectorStoreService = productVectorStoreService;
            _redis = redis;
            _cache = cache;
            _logger = logger;
        }

        public List<Product> Products { get; set; }
        public List<Category> Categories { get; set; }

        // ------------------------
        // GET
        // ------------------------
        public async Task OnGetAsync(int? categoryId)
        {
            // Charger catégories
            Categories = await _cache.GetOrCreateAsync("CategoriesCache", async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
                return await _context.category.OrderBy(c => c.Name).ToListAsync();
            });

            // Charger produits
            string cacheKey = categoryId.HasValue && categoryId > 0
                ? $"ProductsCache_Category_{categoryId.Value}"
                : "ProductsCache_All";

            Products = await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                IQueryable<Product> query = _context.Products.Include(p => p.Category);

                if (categoryId.HasValue && categoryId > 0)
                    query = query.Where(p => p.CategoryId == categoryId.Value);

                return await query.OrderByDescending(p => p.Id).ToListAsync();
            });

            // ------------------------
            // Initialiser Redis si nécessaire
            // ------------------------
            try
            {
                var db = _redis.GetDatabase();
                var isInitializedValue = await db.StringGetAsync("products_vector_initialized");
                bool isInitialized = isInitializedValue.HasValue && isInitializedValue == "true";

                if (!isInitialized && Products != null && Products.Any())
                {
                    _logger.LogInformation("Initialisation du vector store Redis...");
                    await _productVectorStoreService.SaveProductsAsync(Products);
                    await db.StringSetAsync("products_vector_initialized", "true");
                    _logger.LogInformation("Vector store Redis initialisé.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Impossible de vérifier ou initialiser Redis.");
            }
        }

        // ------------------------
        // POST Chatbot
        // ------------------------
        public class ChatbotRequest
        {
            public string Message { get; set; }
        }

        [HttpPost]
        [Consumes("application/json")]
        public async Task<IActionResult> OnPostChat([FromBody] ChatbotRequest request)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Message))
                return BadRequest(new { error = "Message invalide" });

            // Vérifie Redis
            var db = _redis.GetDatabase();
            var isInitializedValue = await db.StringGetAsync("products_vector_initialized");
            bool isInitialized = isInitializedValue.HasValue && isInitializedValue == "true";

            if (!isInitialized)
            {
                // Charge TOUS les produits pour Redis
                var allProducts = await _context.Products.Include(p => p.Category).ToListAsync();
                if (allProducts.Any())
                {
                    _logger.LogInformation("Initialisation du vector store Redis pour tous les produits...");
                    await _productVectorStoreService.SaveProductsAsync(allProducts);
                    await db.StringSetAsync("products_vector_initialized", "true");
                    _logger.LogInformation("Vector store Redis initialisé pour tous les produits.");
                }
            }

            // Construire le contexte de la page
            var pageContext = BuildPageContext();

            // Utiliser le service RAG
            var reply = await _ragGoogleAIService.AskAsync(request.Message, pageContext);

            return new JsonResult(new
            {
                answer = reply,
                success = true
            });
        }

        // ------------------------
        // Contexte page
        // ------------------------
        private string BuildPageContext()
        {
            var context = new StringBuilder();

            context.AppendLine("L'utilisateur se trouve actuellement sur la page d'accueil de la boutique.");

            if (Categories != null && Categories.Any())
                context.AppendLine($"Catégories disponibles: {string.Join(", ", Categories.Select(c => c.Name))}");

            if (Products != null && Products.Any())
            {
                context.AppendLine($"Produits visibles sur cette page: {Products.Count}");
                context.AppendLine("Exemples de produits affichés:");

                foreach (var product in Products.Take(5))
                {
                    var stockStatus = product.Quantite > 0 ? "✓ En stock" : "✗ Épuisé";
                    context.AppendLine($"- {product.Nom} ({product.Prix:C}) - {stockStatus}");
                }
            }

            return context.ToString();
        }
    }
}
