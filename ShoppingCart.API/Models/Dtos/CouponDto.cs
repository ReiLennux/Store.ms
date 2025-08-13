namespace ShoppingCart.API.Models.Dtos
{
    public class CouponDto
    {
        public int CouponId { get; set; }

        public string CouponCode { get; set; }

        public double Discount { get; set; }

        public int MinAmount { get; set; }

    }
}
