using StackExchange.Redis;
using System.Text.Json;
using WebApplication1.Models;

namespace WebApplication1.Service
{
    public class VectorStoreService
    {
        private readonly IConnectionMultiplexer _redis;
        private readonly IDatabase _db;
        private readonly string _prefix = "product_vectors:";

        public VectorStoreService(IConnectionMultiplexer redis)
        {
            _redis = redis;
            _db = redis.GetDatabase();
        }

        /// <summary>
        /// Sauvegarde un document vectorisé dans Redis
        /// </summary>
        public async Task SaveDocumentAsync(ProductDocument doc)
        {
            var key = $"{_prefix}{doc.ProductId}";
            var json = JsonSerializer.Serialize(doc);
            await _db.StringSetAsync(key, json);
        }

        /// <summary>
        /// Recherche top-K documents proches d'un embedding
        /// </summary>
        public async Task<List<ProductDocument>> SearchAsync(double[] queryEmbedding, int topK = 5)
        {
            var docs = new List<ProductDocument>();

            // Récupère tous les clés product_vectors:*
            foreach (var endpoint in _redis.GetEndPoints())
            {
                var server = _redis.GetServer(endpoint);
                var keys = server.Keys(pattern: $"{_prefix}*");

                foreach (var key in keys)
                {
                    var json = await _db.StringGetAsync(key);
                    if (!json.IsNullOrEmpty)
                    {
                        var doc = JsonSerializer.Deserialize<ProductDocument>(json);
                        docs.Add(doc);
                    }
                }
            }

            // Calcul cosine similarity
            var ranked = docs
                .Select(d => new
                {
                    Doc = d,
                    Score = CosineSimilarity(d.Embedding, queryEmbedding)
                })
                .OrderByDescending(x => x.Score)
                .Take(topK)
                .Select(x => x.Doc)
                .ToList();

            return ranked;
        }

        /// <summary>
        /// Calcule la similarité cosinus entre deux vecteurs
        /// </summary>
        private double CosineSimilarity(double[] a, double[] b)
        {
            if (a.Length != b.Length) return 0;

            double dot = 0, normA = 0, normB = 0;
            for (int i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }

            return dot / (Math.Sqrt(normA) * Math.Sqrt(normB) + 1e-10);
        }
    }
}
