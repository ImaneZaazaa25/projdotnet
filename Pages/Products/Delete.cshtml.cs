using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Pages.Products
{
    public class DeleteModel : PageModel
    {
        private readonly IProductService _productService;
        private readonly ApplicationDbContext _context;

        public DeleteModel(IProductService productService, ApplicationDbContext context)
        {
            _productService = productService;
            _context = context;
        }

        [BindProperty]
        public ProductDTO ProductDTO { get; set; } = default!;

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
            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            // Vérifier si le produit existe d'abord
            var productDto = await _productService.GetProductByIdAsync(id.Value);
            if (productDto == null)
            {
                return NotFound();
            }

            // Utiliser le service pour supprimer le produit
            var result = await _productService.DeleteProductAsync(id.Value);

            if (result)
            {
                TempData["Success"] = $"Produit '{productDto.Nom}' supprimé avec succès!";
                return RedirectToPage("./List");
            }
            else
            {
                TempData["Error"] = "Erreur lors de la suppression du produit";
                return RedirectToPage("./Delete", new { id = id.Value });
            }
        }
    }
}