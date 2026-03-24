using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WebApplication1.Models;

namespace WebApplication1.Service
{
    public class ProductVectorStoreService
    {
        private readonly VectorStoreService _vectorStore;
        private readonly EmbeddingService _embeddingService;
        private readonly ILogger<ProductVectorStoreService> _logger;

        public ProductVectorStoreService(
            VectorStoreService vectorStore,
            EmbeddingService embeddingService,
            ILogger<ProductVectorStoreService> logger)
        {
            _vectorStore = vectorStore;
            _embeddingService = embeddingService;
            _logger = logger;
        }

        /// <summary>
        /// Sauvegarde tous les produits dans Redis avec leurs embeddings
        /// </summary>
        public async Task SaveProductsAsync(IEnumerable<Product> products)
        {
            if (products == null || !products.Any())
            {
                _logger.LogWarning("Aucun produit à sauvegarder dans le vector store.");
                return;
            }

            foreach (var p in products)
            {
                try
                {
                    // Combiner nom, description et catégorie pour l'embedding
                    var textForEmbedding = $"{p.Nom} {p.Description} {p.Category.Name}";
                    var embedding = await _embeddingService.GenerateEmbeddingAsync(textForEmbedding);

                    var doc = new ProductDocument
                    {
                        ProductId = p.Id,
                        Name = p.Nom,
                        Category = p.Category.Name,
                        Description = p.Description,
                        Embedding = embedding
                    };

                    await _vectorStore.SaveDocumentAsync(doc);
                    _logger.LogInformation($"Produit '{p.Nom}' sauvegardé dans Redis.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"Erreur lors de la sauvegarde du produit '{p.Nom}' dans Redis.");
                }
            }
        }
    }
}
