using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using WebApplication1.Models;

namespace WebApplication1.Service
{
    public class GoogleAIService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _config;
        private readonly ILogger<GoogleAIService> _logger;
        private readonly ApplicationDbContext _context;

        public GoogleAIService(
            HttpClient httpClient,
            IConfiguration config,
            ILogger<GoogleAIService> logger,
            ApplicationDbContext context)
        {
            _httpClient = httpClient;
            _config = config;
            _logger = logger;
            _context = context;
        }

        public async Task<string> AskAsync(string prompt, string additionalContext = null)
        {
            try
            {
                var apiKey = _config["GoogleAI:ApiKey"];
                var modelName = _config["GoogleAI:ModelName"] ?? "gemini-2.0-flash";

                var url = $"https://generativelanguage.googleapis.com/v1beta/models/{modelName}:generateContent?key={apiKey}";

                // ======= RÉCUPÉRATION DES DONNÉES DE LA BDD =======
                var dbContext = await GetDatabaseContextAsync();

                // Construction du prompt enrichi
                var enrichedPrompt = BuildEnrichedPrompt(prompt, dbContext, additionalContext);

                _logger?.LogInformation("Prompt enrichi avec contexte BDD ({Length} caractères)", enrichedPrompt.Length);

                var requestBody = new
                {
                    contents = new[]
                    {
                        new
                        {
                            parts = new[]
                            {
                                new { text = enrichedPrompt }
                            }
                        }
                    },
                    generationConfig = new
                    {
                        temperature = 0.7,
                        maxOutputTokens = 1500,
                        topP = 0.95,
                        topK = 40
                    },
                    safetySettings = new[]
                    {
                        new { category = "HARM_CATEGORY_HARASSMENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                        new { category = "HARM_CATEGORY_HATE_SPEECH", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                        new { category = "HARM_CATEGORY_SEXUALLY_EXPLICIT", threshold = "BLOCK_MEDIUM_AND_ABOVE" },
                        new { category = "HARM_CATEGORY_DANGEROUS_CONTENT", threshold = "BLOCK_MEDIUM_AND_ABOVE" }
                    }
                };

                var response = await _httpClient.PostAsJsonAsync(url, requestBody);

                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger?.LogError("Erreur Gemini API: {StatusCode} - {Content}", response.StatusCode, errorContent);

                    try
                    {
                        using var errorDoc = JsonDocument.Parse(errorContent);
                        if (errorDoc.RootElement.TryGetProperty("error", out var error))
                        {
                            var message = error.GetProperty("message").GetString();
                            var status = error.GetProperty("status").GetString();
                            return $"Erreur API: {status} - {message}";
                        }
                    }
                    catch (JsonException) { }

                    return "Erreur de connexion au service AI. Veuillez réessayer.";
                }

                var jsonResponse = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(jsonResponse);

                // Extraction de la réponse
                var candidates = doc.RootElement.GetProperty("candidates");
                if (candidates.GetArrayLength() == 0)
                {
                    return "Désolé, je n'ai pas pu générer de réponse.";
                }

                var firstCandidate = candidates[0];

                // Vérifier si bloqué pour sécurité
                if (firstCandidate.TryGetProperty("finishReason", out var finishReason))
                {
                    var reason = finishReason.GetString();
                    if (reason == "SAFETY" || reason == "RECITATION")
                    {
                        return "Je ne peux pas répondre à cette question pour des raisons de sécurité.";
                    }
                }

                var content = firstCandidate.GetProperty("content");
                var parts = content.GetProperty("parts");
                var answer = parts[0].GetProperty("text").GetString();

                return answer?.Trim() ?? "Désolé, je n'ai pas de réponse pour le moment.";
            }
            catch (HttpRequestException ex)
            {
                _logger?.LogError(ex, "Erreur HTTP dans AskAsync");
                return "Le service AI est temporairement indisponible.";
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Erreur dans AskAsync");
                return $"Erreur: {ex.Message}";
            }
        }

        // ======= MÉTHODES PRIVÉES POUR LE CONTEXTE BDD =======

        private async Task<DatabaseContext> GetDatabaseContextAsync()
        {
            try
            {
                // Catégories avec produits
                var categories = await _context.category
                    .Include(c => c.Products)
                    .OrderBy(c => c.Name)
                    .ToListAsync();

                // Tous les produits avec catégories
                var allProducts = await _context.Products
                    .Include(p => p.Category)
                    .OrderByDescending(p => p.Id)
                    .ToListAsync();

                // Produits en stock
                var inStockProducts = allProducts
                    .Where(p => p.Quantite > 0)
                    .Take(10)
                    .ToList();

                // Produits épuisés
                var outOfStockProducts = allProducts
                    .Where(p => p.Quantite == 0)
                    .Take(5)
                    .ToList();

                return new DatabaseContext
                {
                    Categories = categories,
                    AllProducts = allProducts,
                    InStockProducts = inStockProducts,
                    OutOfStockProducts = outOfStockProducts,
                    TotalProducts = allProducts.Count,
                    TotalCategories = categories.Count,
                    TotalInStock = allProducts.Count(p => p.Quantite > 0),
                    TotalOutOfStock = allProducts.Count(p => p.Quantite == 0),

                    // Produits par prix
                    CheapestProducts = allProducts
                        .OrderBy(p => p.Prix)
                        .Take(5)
                        .ToList(),

                    MostExpensiveProducts = allProducts
                        .OrderByDescending(p => p.Prix)
                        .Take(5)
                        .ToList(),

                    // Produits récents (basé sur ID)
                    RecentProducts = allProducts
                        .OrderByDescending(p => p.Id)
                        .Take(10)
                        .ToList()
                };
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Erreur lors de la récupération des données BDD");
                return new DatabaseContext();
            }
        }

        private string BuildEnrichedPrompt(string userPrompt, DatabaseContext dbContext, string additionalContext)
        {
            var promptBuilder = new StringBuilder();

            // ======= RÔLE =======
            promptBuilder.AppendLine("Tu es un assistant commercial expert pour une boutique en ligne.");
            promptBuilder.AppendLine("Tu as accès aux données réelles de la boutique pour répondre précisément.");

            // ======= CONTEXTE SUPPLÉMENTAIRE =======
            if (!string.IsNullOrEmpty(additionalContext))
            {
                promptBuilder.AppendLine("\n[CONTEXTE SUPPLÉMENTAIRE DE LA PAGE]");
                promptBuilder.AppendLine(additionalContext);
            }

            // ======= STATISTIQUES GÉNÉRALES =======
            promptBuilder.AppendLine("\n[STATISTIQUES DE LA BOUTIQUE]");
            promptBuilder.AppendLine($"• Total produits: {dbContext.TotalProducts}");
            promptBuilder.AppendLine($"• Total catégories: {dbContext.TotalCategories}");
            promptBuilder.AppendLine($"• Produits en stock: {dbContext.TotalInStock}");
            promptBuilder.AppendLine($"• Produits épuisés: {dbContext.TotalOutOfStock}");

            // ======= CATÉGORIES DÉTAILLÉES =======
            promptBuilder.AppendLine("\n[CATÉGORIES DISPONIBLES]");
            if (dbContext.Categories.Any())
            {
                foreach (var category in dbContext.Categories)
                {
                    var productCount = category.Products?.Count ?? 0;
                    var inStockCount = category.Products?.Count(p => p.Quantite > 0) ?? 0;
                    promptBuilder.AppendLine($"\n{category.Name.ToUpper()} (ID: {category.Id})");
                    promptBuilder.AppendLine($"  Produits: {productCount} total, {inStockCount} en stock");

                    // Afficher quelques produits de cette catégorie
                    var categoryProducts = dbContext.AllProducts
                        .Where(p => p.CategoryId == category.Id)
                        .Take(3)
                        .ToList();

                    if (categoryProducts.Any())
                    {
                        promptBuilder.Append($"  Exemples: ");
                        foreach (var product in categoryProducts)
                        {
                            promptBuilder.Append($"{product.Nom} ({product.Prix:C}");
                            promptBuilder.Append(product.Quantite > 0 ? ", ✓ stock) " : ", ✗ épuisé) ");
                        }
                        promptBuilder.AppendLine();
                    }
                }
            }
            else
            {
                promptBuilder.AppendLine("Aucune catégorie disponible.");
            }

            // ======= PRODUITS EN STOCK =======
            if (dbContext.InStockProducts.Any())
            {
                promptBuilder.AppendLine("\n[PRODUITS DISPONIBLES EN STOCK]");
                foreach (var product in dbContext.InStockProducts.Take(8))
                {
                    promptBuilder.AppendLine($"• {product.Nom} (ID: {product.Id})");
                    promptBuilder.AppendLine($"  Prix: {product.Prix:C} | Stock: {product.Quantite} unités");
                    promptBuilder.AppendLine($"  Catégorie: {product.Category?.Name ?? "Non catégorisé"}");
                    if (!string.IsNullOrEmpty(product.Description))
                        promptBuilder.AppendLine($"  Description: {Truncate(product.Description, 80)}");
                    promptBuilder.AppendLine();
                }
            }

            // ======= PRODUITS ÉPUISÉS =======
            if (dbContext.OutOfStockProducts.Any())
            {
                promptBuilder.AppendLine("\n[PRODUITS ACTUELLEMENT ÉPUISÉS]");
                foreach (var product in dbContext.OutOfStockProducts.Take(5))
                {
                    promptBuilder.AppendLine($"- {product.Nom}: {product.Prix:C} (Catégorie: {product.Category?.Name})");
                }
            }

            // ======= PRODUITS PAR PRIX =======
            promptBuilder.AppendLine("\n[PRODUITS LES MOINS CHERS]");
            foreach (var product in dbContext.CheapestProducts)
            {
                promptBuilder.AppendLine($"- {product.Nom}: {product.Prix:C} (Stock: {product.Quantite})");
            }

            promptBuilder.AppendLine("\n[PRODUITS LES PLUS CHERS]");
            foreach (var product in dbContext.MostExpensiveProducts)
            {
                promptBuilder.AppendLine($"- {product.Nom}: {product.Prix:C} (Stock: {product.Quantite})");
            }

            // ======= PRODUITS RÉCENTS =======
            if (dbContext.RecentProducts.Any())
            {
                promptBuilder.AppendLine("\n[DERNIERS PRODUITS AJOUTÉS]");
                foreach (var product in dbContext.RecentProducts.Take(5))
                {
                    promptBuilder.AppendLine($"- {product.Nom}: {product.Prix:C} (Catégorie: {product.Category?.Name}, Stock: {product.Quantite})");
                }
            }

            // ======= IMAGES =======
            var productsWithDefaultImage = dbContext.AllProducts
                .Where(p => p.ImageUrl == "/images/products/razor.png")
                .Take(3)
                .ToList();

            if (productsWithDefaultImage.Any())
            {
                promptBuilder.AppendLine("\n[PRODUITS AVEC IMAGE PAR DÉFAUT]");
                foreach (var product in productsWithDefaultImage)
                {
                    promptBuilder.AppendLine($"- {product.Nom} (utilise l'image par défaut)");
                }
            }

            // ======= INSTRUCTIONS DÉTAILLÉES =======
            promptBuilder.AppendLine("\n[INSTRUCTIONS POUR TA RÉPONSE]");
            promptBuilder.AppendLine("1. Réponds UNIQUEMENT en français, de manière courtoise et professionnelle");
            promptBuilder.AppendLine("2. Utilise les données ci-dessus pour répondre précisément");
            promptBuilder.AppendLine("3. Pour les questions sur les produits:");
            promptBuilder.AppendLine("   - Mentionne toujours le NOM, PRIX et DISPONIBILITÉ (stock)");
            promptBuilder.AppendLine("   - Indique la catégorie du produit");
            promptBuilder.AppendLine("   - Propose des alternatives si un produit n'est pas disponible");
            promptBuilder.AppendLine("4. Pour les questions sur les catégories:");
            promptBuilder.AppendLine("   - Liste les produits disponibles dans cette catégorie");
            promptBuilder.AppendLine("   - Donne les prix et disponibilités");
            promptBuilder.AppendLine("5. Si tu ne connais pas la réponse:");
            promptBuilder.AppendLine("   - Dis-le honnêtement");
            promptBuilder.AppendLine("   - Propose de contacter le service client");
            promptBuilder.AppendLine("6. Ne parle jamais de ton fonctionnement technique");
            promptBuilder.AppendLine("7. Signale-toi comme 'Assistant de la boutique'");
            promptBuilder.AppendLine("8. Sois concis mais complet dans tes réponses");

            // ======= QUESTION UTILISATEUR =======
            promptBuilder.AppendLine("\n[QUESTION DU CLIENT]");
            promptBuilder.AppendLine(userPrompt);

            promptBuilder.AppendLine("\n[RÉPONSE (en français, basée sur les données disponibles):]");

            return promptBuilder.ToString();
        }

        private string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength)
                return text;

            return text.Substring(0, maxLength) + "...";
        }

        // ======= CLASSE INTERNE POUR LE CONTEXTE =======

        private class DatabaseContext
        {
            public List<Category> Categories { get; set; } = new List<Category>();
            public List<Product> AllProducts { get; set; } = new List<Product>();
            public List<Product> InStockProducts { get; set; } = new List<Product>();
            public List<Product> OutOfStockProducts { get; set; } = new List<Product>();
            public List<Product> CheapestProducts { get; set; } = new List<Product>();
            public List<Product> MostExpensiveProducts { get; set; } = new List<Product>();
            public List<Product> RecentProducts { get; set; } = new List<Product>();
            public int TotalProducts { get; set; }
            public int TotalCategories { get; set; }
            public int TotalInStock { get; set; }
            public int TotalOutOfStock { get; set; }
        }
    }
}