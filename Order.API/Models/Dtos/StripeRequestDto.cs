namespace Order.API.Models.Dtos
{
    public class StripeRequestDto
    {
        public string StripeSessionUrl { get; set; }

        public string StripeSessionId { get; set; }

        public string ApprovedUrl { get; set; }

        public string CancelledUrl { get; set; }

        public OrderHeaderDto OrderHeader { get; set; }
    }
}
