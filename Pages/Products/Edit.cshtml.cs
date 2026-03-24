using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.DTO;

using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Pages.Products
{
    public class EditModel : PageModel
    {
        private readonly IProductService _productService;
        private readonly ApplicationDbContext _context;

        public EditModel(IProductService productService, ApplicationDbContext context)
        {
            _productService = productService;
            _context = context;
        }

        [BindProperty]
        public ProductDTO ProductDTO { get; set; } = default!;

        public SelectList CategoryList { get; set; }

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Utiliser le service pour récupérer le produit
            var productDto = await _productService.GetProductByIdAsync(id.Value);

            if (productDto == null)
            {
                return NotFound();
            }

            ProductDTO = productDto;

            // Charger les catégories pour le dropdown
            await LoadCategories();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                await LoadCategories();
                return Page();
            }

            try
            {
                // Utiliser le service pour mettre à jour le produit
                var updatedProduct = await _productService.UpdateProductAsync(ProductDTO.Id, ProductDTO);

                if (updatedProduct != null)
                {
                    TempData["Success"] = $"Produit '{updatedProduct.Nom}' mis à jour avec succès!";
                    return RedirectToPage("./List");
                }
                else
                {
                    TempData["Error"] = "Le produit n'a pas pu être mis à jour";
                    await LoadCategories();
                    return Page();
                }
            }
            catch (KeyNotFoundException)
            {
                TempData["Error"] = "Produit non trouvé";
                return RedirectToPage("./List");
            }
            catch (System.Exception ex)
            {
                ModelState.AddModelError("", $"Erreur: {ex.Message}");
                await LoadCategories();
                return Page();
            }
        }

        private async Task LoadCategories()
        {
            var categories = await _context.category
                .OrderBy(c => c.Name)
                .ToListAsync();

            CategoryList = new SelectList(categories, "Id", "Name", ProductDTO?.CategoryId);
        }
    }
}