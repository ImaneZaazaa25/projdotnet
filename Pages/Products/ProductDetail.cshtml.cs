using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Services;

namespace WebApplication1.Pages.Products
{
    public class DetailsModel : PageModel
    {
        private readonly IProductService _productService;
        private readonly IMemoryCache _cache;

        public DetailsModel(IProductService productService, IMemoryCache cache)
        {
            _productService = productService;
            _cache = cache;
        }

        public ProductDTO Product { get; set; }
        public List<ProductDTO> RelatedProducts { get; set; } = new();

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id == null)
                return RedirectToPage("/UI/HomePage");

            int productId = id.Value;
            string productCacheKey = $"Product_{productId}";
            string relatedCacheKey = $"RelatedProducts_{productId}";

            // DEBUG: Afficher toutes les informations
            DebugCookieInfo(productId);

            // =========================
            // 1️ Vérifier si déjà consulté AVANT toute opération
            // =========================
            bool alreadyViewed = IsProductViewed(productId);
            TempData["Debug_AlreadyViewed"] = alreadyViewed ? "OUI" : "NON";

            // =========================
            // 2️ Récupérer le produit
            // =========================
            if (_cache.TryGetValue(productCacheKey, out ProductDTO cachedProduct))
            {
                // En cache → utiliser le cache
                Product = cachedProduct;
                TempData["Debug_ProductSource"] = "CACHE";
            }
            else if (!alreadyViewed)
            {
                // Première consultation → SQL
                Product = await _productService.GetProductByIdAsync(productId);

                if (Product == null)
                {
                    TempData["Error"] = "Produit non trouvé.";
                    return RedirectToPage("/UI/HomePage");
                }

                _cache.Set(productCacheKey, Product, TimeSpan.FromHours(24));
                TempData["Debug_ProductSource"] = "SQL (première fois)";

                // MARQUER COMME CONSULTÉ APRÈS avoir récupéré les données
                MarkProductAsViewed(productId);
                TempData["Debug_MarkedAsViewed"] = "OUI";
            }
            else
            {
                // Déjà consulté mais pas en cache
                TempData["Warning"] = "Cache expiré - rechargement depuis SQL";
                Product = await _productService.GetProductByIdAsync(productId);

                if (Product == null)
                {
                    TempData["Error"] = "Produit non trouvé.";
                    return RedirectToPage("/UI/HomePage");
                }

                _cache.Set(productCacheKey, Product, TimeSpan.FromHours(24));
                TempData["Debug_ProductSource"] = "SQL (cache expiré)";
            }

            // =========================
            // 3️ Récupérer les produits similaires
            // =========================
            if (_cache.TryGetValue(relatedCacheKey, out List<ProductDTO> cachedRelated))
            {
                RelatedProducts = cachedRelated;
                TempData["Debug_RelatedSource"] = "CACHE";
            }
            else if (!alreadyViewed)
            {
                RelatedProducts = await _productService.GetRelatedProductsAsync(productId);
                _cache.Set(relatedCacheKey, RelatedProducts, TimeSpan.FromHours(24));
                TempData["Debug_RelatedSource"] = "SQL (première fois)";
            }
            else
            {
                RelatedProducts = new List<ProductDTO>();
                TempData["Debug_RelatedSource"] = "VIDE (déjà consulté)";
            }

            return Page();
        }

        // =========================
        // Méthode de débogage améliorée
        // =========================
        private void DebugCookieInfo(int productId)
        {
            if (Request.Cookies.TryGetValue("viewed_products", out string cookieValue))
            {
                try
                {
                    var viewedIds = JsonSerializer.Deserialize<List<int>>(cookieValue) ?? new List<int>();
                    TempData["Debug_CookieValue"] = cookieValue;
                    TempData["Debug_ViewedIds"] = string.Join(", ", viewedIds);
                    TempData["Debug_ContainsProductId"] = viewedIds.Contains(productId) ? "OUI" : "NON";
                    TempData["Debug_CookieExists"] = "OUI";
                }
                catch (Exception ex)
                {
                    TempData["Debug_CookieError"] = $"Erreur: {ex.Message}";
                }
            }
            else
            {
                TempData["Debug_CookieExists"] = "NON";
            }

            // Vérifier aussi tous les cookies
            TempData["Debug_AllCookies"] = string.Join("; ", Request.Cookies.Keys);
        }

        // =========================
        // Vérifier si produit déjà consulté (CORRIGÉ)
        // =========================
        private bool IsProductViewed(int productId)
        {
            try
            {
                if (Request.Cookies.TryGetValue("viewed_products", out string cookieValue))
                {
                    // Nettoyer la valeur du cookie
                    cookieValue = cookieValue.Trim();

                    if (string.IsNullOrEmpty(cookieValue) || cookieValue == "[]")
                        return false;

                    var viewedIds = JsonSerializer.Deserialize<List<int>>(cookieValue);

                    if (viewedIds == null || viewedIds.Count == 0)
                        return false;

                    return viewedIds.Contains(productId);
                }
            }
            catch (JsonException ex)
            {
                // Erreur de désérialisation
                TempData["Debug_JsonError"] = $"Erreur JSON: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                TempData["Debug_GeneralError"] = $"Erreur: {ex.Message}";
                return false;
            }

            return false;
        }

        // =========================
        // Marquer comme consulté (CORRIGÉ)
        // =========================
        private void MarkProductAsViewed(int productId)
        {
            try
            {
                List<int> viewedIds = new List<int>();

                if (Request.Cookies.TryGetValue("viewed_products", out string cookieValue))
                {
                    try
                    {
                        var existingIds = JsonSerializer.Deserialize<List<int>>(cookieValue);
                        if (existingIds != null)
                            viewedIds = existingIds;
                    }
                    catch
                    {
                        // En cas d'erreur, on recommence avec une liste vide
                        viewedIds = new List<int>();
                    }
                }

                // Ajouter l'ID s'il n'est pas déjà présent
                if (!viewedIds.Contains(productId))
                {
                    viewedIds.Add(productId);

                    // Limiter à 100 IDs maximum
                    if (viewedIds.Count > 100)
                    {
                        viewedIds = viewedIds.GetRange(viewedIds.Count - 100, 100);
                    }

                    // Sérialiser et sauvegarder
                    string serializedIds = JsonSerializer.Serialize(viewedIds);

                    Response.Cookies.Append(
                        "viewed_products",
                        serializedIds,
                        new CookieOptions
                        {
                            Expires = DateTimeOffset.UtcNow.AddDays(30),
                            HttpOnly = true,
                            IsEssential = true,
                            SameSite = SameSiteMode.Strict,
                            Secure = false // Mettre à true en production avec HTTPS
                        }
                    );

                    TempData["Debug_NewCookieValue"] = serializedIds;
                }
            }
            catch (Exception ex)
            {
                TempData["Debug_MarkError"] = $"Erreur marquage: {ex.Message}";
            }
        }

        // =========================
        // Méthodes utilitaires
        // =========================

        // Afficher tous les cookies
        public IActionResult OnGetShowCookies()
        {
            var cookies = new Dictionary<string, string>();
            foreach (var key in Request.Cookies.Keys)
            {
                cookies[key] = Request.Cookies[key];
            }

            TempData["AllCookies"] = JsonSerializer.Serialize(cookies);
            return RedirectToPage(new { id = RouteData.Values["id"] });
        }

        // Supprimer le cookie viewed_products
        public IActionResult OnGetDeleteCookie()
        {
            Response.Cookies.Delete("viewed_products");
            TempData["Success"] = "Cookie 'viewed_products' supprimé.";
            return RedirectToPage(new { id = RouteData.Values["id"] });
        }

        // Vider le cache pour ce produit
        public IActionResult OnGetClearCache()
        {
            if (RouteData.Values.TryGetValue("id", out var idValue) && idValue != null)
            {
                int productId = int.Parse(idValue.ToString());
                _cache.Remove($"Product_{productId}");
                _cache.Remove($"RelatedProducts_{productId}");
                TempData["Success"] = $"Cache du produit {productId} vidé.";
            }
            return RedirectToPage(new { id = RouteData.Values["id"] });
        }
    }
}