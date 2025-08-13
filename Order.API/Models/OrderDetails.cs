using Order.API.Models.Dtos;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Order.API.Models
{
    public class OrderDetails
    {
        [Key]
        public int OrderDetailsId { get; set; }
        public int OrderHeadersId { get; set; }

        [ForeignKey("OrderHeaderId")]
        public OrderHeaders OrderHeaders { get; set; }
        public int ProductId { get; set; }

        [NotMapped]
        public ProductDto ProductDto { get; set; }
        public int Count { get; set; }
        public string ProductName { get; set; }
        public double Price { get; set; }
    }
}
