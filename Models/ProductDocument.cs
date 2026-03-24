namespace WebApplication1.Models
{
    public class ProductDocument
    {
        public int ProductId { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string Description { get; set; }
        public double[] Embedding { get; set; }  // vecteur généré
    }

}
