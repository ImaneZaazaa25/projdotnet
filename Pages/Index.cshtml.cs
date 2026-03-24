using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WebApplication1.Pages
{
    public class IndexModel : PageModel
    {
        public IActionResult OnGet()
        {
            // Redirection IMMÉDIATE vers la liste des produits
            return RedirectToPage("/UI/HomePage");
        }
    }
}