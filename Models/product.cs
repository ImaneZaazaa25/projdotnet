using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Http;

namespace WebApplication1.Models
{
    public class Product
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Le nom est obligatoire")]
        [Display(Name = "Nom du produit")]
        public string Nom { get; set; }

        [Required(ErrorMessage = "Le prix est obligatoire")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Le prix doit être supérieur à 0")]
        [Display(Name = "Prix")]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Prix { get; set; }

        [Display(Name = "Description")]
        public string Description { get; set; } // Optionnel

        [Display(Name = "URL de l'image")]
        public string ImageUrl { get; set; } = "/images/products/razor.png"; // VALEUR PAR DÉFAUT

        [Display(Name = "Image du produit")]
        [NotMapped]
        public IFormFile ImageFile { get; set; }

        [Required(ErrorMessage = "La catégorie est obligatoire")]
        [Display(Name = "Catégorie")]
        public int CategoryId { get; set; }

        [ForeignKey("CategoryId")]
        public virtual Category Category { get; set; }

        // Nouvelle propriété pour la quantité
        [Display(Name = "Quantité en stock")]
        public int Quantite { get; set; } = 0;
    }
}