using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using WebApplication1.Models;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace WebApplication1.Service
{
    public class RedisInitializer
    {
        private readonly ApplicationDbContext _context;
        private readonly VectorStoreService _vectorStore;
        private readonly ILogger<RedisInitializer> _logger;
        private readonly IConnectionMultiplexer _redis;

        public RedisInitializer(
            ApplicationDbContext context,
            VectorStoreService vectorStore,
            IConnectionMultiplexer redis,
            ILogger<RedisInitializer> logger)
        {
            _context = context;
            _vectorStore = vectorStore;
            _redis = redis;
            _logger = logger;
        }

        public async Task InitializeAsync()
        {
            try
            {
                var db = _redis.GetDatabase();

                // Vérifie si Redis a déjà été initialisé
                var isInitializedValue = await db.StringGetAsync("products_vector_initialized");
                bool isInitialized = isInitializedValue.HasValue && isInitializedValue == "true";

                if (isInitialized)
                {
                    _logger.LogInformation("Redis est déjà initialisé.");
                    return;
                }

                // Récupère tous les produits avec leur catégorie
                var allProducts = await _context.Products.Include(p => p.Category).ToListAsync();
                _logger.LogInformation($"Nombre de produits récupérés depuis la DB : {allProducts.Count}");
                Console.WriteLine("Initialisation Redis démarrée");
                Console.WriteLine($"Nombre de produits à sauvegarder: {allProducts.Count}");

                if (!allProducts.Any())
                {
                    _logger.LogWarning("Aucun produit trouvé pour initialiser Redis.");
                    return;
                }

                // Pour chaque produit, crée un embedding vide et stocke dans Redis
                foreach (var p in allProducts)
                {
                    try
                    {
                        var emptyEmbedding = new double[0]; // tableau vide

                        var doc = new ProductDocument
                        {
                            ProductId = p.Id,
                            Name = p.Nom,
                            Category = p.Category.Name,
                            Description = p.Description,
                            Embedding = emptyEmbedding
                        };

                        await _vectorStore.SaveDocumentAsync(doc);
                        _logger.LogInformation($"Produit '{p.Nom}' sauvegardé dans Redis avec embedding vide.");
                    }
                    catch (System.Exception ex)
                    {
                        _logger.LogError(ex, $"Erreur lors de la sauvegarde du produit '{p.Nom}' dans Redis.");
                    }
                }

                // Marque Redis comme initialisé
                await db.StringSetAsync("products_vector_initialized", "true");
                _logger.LogInformation("Initialisation Redis terminée avec succès.");
            }
            catch (System.Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de l'initialisation de Redis.");
            }
        }
    }
}
