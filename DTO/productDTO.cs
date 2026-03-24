using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace WebApplication1.DTO
{
    // UN SEUL DTO pour TOUT
    public class ProductDTO
    {
        // Pour l'affichage et toutes les opérations
        public int Id { get; set; }

        [Required(ErrorMessage = "Le nom est obligatoire")]
        public string Nom { get; set; }

        [Required(ErrorMessage = "Le prix est obligatoire")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Le prix doit être supérieur à 0")]
        public decimal Prix { get; set; }

        public string Description { get; set; } = "";

        public string ImageUrl { get; set; }

        [Display(Name = "Image")]
        public IFormFile ImageFile { get; set; }

        [Required(ErrorMessage = "La catégorie est obligatoire")]
        public int CategoryId { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "La quantité ne peut pas être négative")]
        public int Quantite { get; set; } = 0;

        // Propriétés calculées (optionnel)
        public bool EnStock => Quantite > 0;
        public string CategoryName { get; set; }
    }
}