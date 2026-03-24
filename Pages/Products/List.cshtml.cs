using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading.Tasks;
using WebApplication1.DTO;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Pages.Products
{
    public class List : PageModel
    {
        private readonly IProductService _productService;

        public List(IProductService productService)
        {
            _productService = productService;
        }

        public IList<ProductDTO> Products { get; set; } = new List<ProductDTO>();

        public async Task OnGetAsync()
        {
            // Utiliser le service pour récupérer tous les produits
            Products = await _productService.GetAllProductsAsync();
        }
    }
}