using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Pages.Products
{
    public class CreateModel : PageModel
    {
        private readonly IProductService _productService;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CreateModel> _logger;

        public CreateModel(IProductService productService,
                          ApplicationDbContext context,
                          ILogger<CreateModel> logger)
        {
            _productService = productService;
            _context = context;
            _logger = logger;
        }

        [BindProperty]
        public ProductDTO ProductDTO { get; set; }

        public SelectList CategoryList { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            // Initialiser le DTO avec l'image par défaut
            ProductDTO = new ProductDTO
            {
                ImageUrl = "/images/products/razor.png"
            };

            await LoadCategories();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            try
            {
                _logger.LogInformation("=== DÉBUT OnPostAsync ===");

                // 1. Vérifier que les données sont reçues
                if (ProductDTO == null)
                {
                    _logger.LogError("ProductDTO est null");
                    await LoadCategories();
                    return Page();
                }

                _logger.LogInformation($"Données reçues - Nom: {ProductDTO.Nom}, Prix: {ProductDTO.Prix}, CatId: {ProductDTO.CategoryId}");

                // 2. Validation du modèle
                if (!ModelState.IsValid)
                {
                    _logger.LogWarning("ModelState invalide");
                    await LoadCategories();
                    return Page();
                }

                // 3. Vérifier la catégorie
                var categorieExiste = await _context.category
                    .AnyAsync(c => c.Id == ProductDTO.CategoryId);

                if (!categorieExiste)
                {
                    ModelState.AddModelError("ProductDTO.CategoryId", "Catégorie invalide");
                    await LoadCategories();
                    return Page();
                }

                // 4. Utiliser le service pour créer le produit
                var produitCree = await _productService.CreateProductAsync(ProductDTO);

                if (produitCree != null)
                {
                    TempData["Success"] = $"Produit '{produitCree.Nom}' créé avec succès!";
                    _logger.LogInformation($"Produit créé - ID: {produitCree.Id}, Nom: {produitCree.Nom}");
                    return RedirectToPage("./List");
                }

                ModelState.AddModelError("", "Erreur lors de la création du produit");
                await LoadCategories();
                return Page();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur dans OnPostAsync");
                ModelState.AddModelError("", $"Erreur: {ex.Message}");
                await LoadCategories();
                return Page();
            }
        }

        private async Task LoadCategories()
        {
            try
            {
                var categories = await _context.category
                    .OrderBy(c => c.Name)
                    .ToListAsync();

                CategoryList = new SelectList(categories, "Id", "Name");
                _logger.LogInformation($"Catégories chargées: {categories.Count}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erreur lors du chargement des catégories");
                CategoryList = new SelectList(Enumerable.Empty<SelectListItem>());
            }
        }
    }
}