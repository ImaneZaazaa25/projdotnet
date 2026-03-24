// Services/ProductService.cs
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Models;

namespace WebApplication1.Services
{
    public interface IProductService
    {
        Task<List<ProductDTO>> GetAllProductsAsync();
        Task<ProductDTO> GetProductByIdAsync(int id);
        Task<ProductDTO> CreateProductAsync(ProductDTO productDto);
        Task<ProductDTO> UpdateProductAsync(int id, ProductDTO productDto);
        Task<bool> DeleteProductAsync(int id);
        Task<List<ProductDTO>> GetRelatedProductsAsync(int productId, int count = 4);
    }

    public class ProductService : IProductService
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<ProductService> _logger;

        public ProductService(ApplicationDbContext context,
                            IWebHostEnvironment environment,
                            ILogger<ProductService> logger)
        {
            _context = context;
            _environment = environment;
            _logger = logger;
        }

        public async Task<List<ProductDTO>> GetAllProductsAsync()
        {
            return await _context.Products
                .Include(p => p.Category)
                .Select(p => MapToDTO(p))  // Changement ici
                .ToListAsync();
        }

        public async Task<ProductDTO> GetProductByIdAsync(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);

            return product == null ? null : MapToDTO(product);
        }

        public async Task<ProductDTO> CreateProductAsync(ProductDTO productDto)
        {
            try
            {
                _logger.LogInformation("Création d'un nouveau produit: {Nom}", productDto.Nom);

                // Gérer l'upload de l'image
                string imageUrl = await HandleImageUploadAsync(productDto.ImageFile);

                var product = new Product
                {
                    Nom = productDto.Nom,
                    Prix = productDto.Prix,
                    Description = productDto.Description ?? "",
                    ImageUrl = imageUrl,
                    CategoryId = productDto.CategoryId,
                    Quantite = productDto.Quantite
                };

                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Produit créé avec ID: {Id}", product.Id);
                return MapToDTO(product);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la création du produit");
                throw;
            }
        }

        public async Task<ProductDTO> UpdateProductAsync(int id, ProductDTO productDto)
        {
            try
            {
                _logger.LogInformation("Mise à jour du produit ID: {Id}", id);

                var product = await _context.Products.FindAsync(id);
                if (product == null)
                {
                    _logger.LogWarning("Produit non trouvé ID: {Id}", id);
                    return null;
                }

                // Mettre à jour les propriétés
                product.Nom = productDto.Nom;
                product.Prix = productDto.Prix;
                product.Description = productDto.Description ?? "";
                product.CategoryId = productDto.CategoryId;
                product.Quantite = productDto.Quantite;

                // Gérer l'image
                if (productDto.ImageFile != null && productDto.ImageFile.Length > 0)
                {
                    _logger.LogInformation("Nouvelle image uploadée pour le produit ID: {Id}", id);

                    if (!string.IsNullOrEmpty(product.ImageUrl) &&
                        !product.ImageUrl.Contains("/images/products/razor.png"))
                    {
                        DeleteOldImage(product.ImageUrl);
                    }

                    product.ImageUrl = await HandleImageUploadAsync(productDto.ImageFile);
                }
                else if (!string.IsNullOrEmpty(productDto.ImageUrl))
                {
                    product.ImageUrl = productDto.ImageUrl;
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Produit mis à jour avec succès ID: {Id}", id);

                return await GetProductByIdAsync(id);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la mise à jour du produit ID: {Id}", id);
                throw;
            }
        }

        public async Task<bool> DeleteProductAsync(int id)
        {
            try
            {
                _logger.LogInformation("Suppression du produit ID: {Id}", id);

                var product = await _context.Products.FindAsync(id);
                if (product == null)
                {
                    _logger.LogWarning("Produit non trouvé pour suppression ID: {Id}", id);
                    return false;
                }

                // Supprimer l'image si nécessaire
                if (!string.IsNullOrEmpty(product.ImageUrl) &&
                    !product.ImageUrl.Contains("/images/products/razor.png"))
                {
                    DeleteOldImage(product.ImageUrl);
                }

                _context.Products.Remove(product);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Produit supprimé avec succès ID: {Id}", id);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la suppression du produit ID: {Id}", id);
                throw;
            }
        }

        public async Task<List<ProductDTO>> GetRelatedProductsAsync(int productId, int count = 4)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return new List<ProductDTO>();

            return await _context.Products
                .Include(p => p.Category)
                .Where(p => p.CategoryId == product.CategoryId && p.Id != productId)
                .OrderBy(p => p.Nom)
                .Take(count)
                .Select(p => MapToDTO(p))  // Changement ici
                .ToListAsync();
        }

        #region Méthodes privées

        // ⚠️ RENDEZ CETTE MÉTHODE STATIQUE !
        private static ProductDTO MapToDTO(Product product)
        {
            return new ProductDTO
            {
                Id = product.Id,
                Nom = product.Nom,
                Prix = product.Prix,
                Description = product.Description ?? "",
                ImageUrl = product.ImageUrl,
                CategoryId = product.CategoryId,
                CategoryName = product.Category?.Name ?? "",
                Quantite = product.Quantite
                // EnStock est calculé automatiquement par la propriété du DTO
            };
        }

        private async Task<string> HandleImageUploadAsync(IFormFile imageFile)
        {
            if (imageFile == null || imageFile.Length == 0)
                return "/images/products/razor.png";

            // Validation de la taille
            if (imageFile.Length > 5 * 1024 * 1024) // 5MB
                throw new InvalidOperationException("L'image ne doit pas dépasser 5MB");

            // Validation du type
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
            var fileExtension = Path.GetExtension(imageFile.FileName).ToLower();

            if (!allowedExtensions.Contains(fileExtension))
                throw new InvalidOperationException("Format d'image non supporté");

            // Sauvegarde
            var uploadsFolder = Path.Combine(_environment.WebRootPath, "images", "products");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = $"{Guid.NewGuid()}{fileExtension}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            _logger.LogInformation("Sauvegarde de l'image vers: {FilePath}", filePath);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await imageFile.CopyToAsync(stream);
            }

            return $"/images/products/{uniqueFileName}";
        }

        private void DeleteOldImage(string imageUrl)
        {
            try
            {
                if (string.IsNullOrEmpty(imageUrl) || !imageUrl.StartsWith("/images/products/"))
                    return;

                var oldFilePath = Path.Combine(_environment.WebRootPath,
                    imageUrl.TrimStart('/').Replace("/", "\\"));

                if (System.IO.File.Exists(oldFilePath))
                {
                    System.IO.File.Delete(oldFilePath);
                    _logger.LogInformation("Ancienne image supprimée: {FilePath}", oldFilePath);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors de la suppression de l'ancienne image");
            }
        }
        #endregion
    }
}