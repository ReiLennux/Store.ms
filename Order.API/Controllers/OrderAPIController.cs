using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Order.API.Contract;
using Order.API.Data;
using Order.API.Kafka;
using Order.API.Models;
using Order.API.Models.Dtos;
using Order.API.Utility;
using Stripe;
using Stripe.Checkout;
using System.Threading.Tasks;

namespace Order.API.Controllers
{
    [Route("api/[controller]")]
    public class OrderAPIController : ControllerBase
    {
        protected ResponseDto _response;
        private IMapper _mapper;

        private readonly AppDbContext _context;

        IProductService _productService;

        private readonly IKafkaProducer _bus;

        private readonly IConfiguration _configuration;

        public OrderAPIController(ResponseDto response, IMapper mapper, AppDbContext context, IProductService productService, IKafkaProducer bus, IConfiguration configuration)
        {
            _response = response;
            _mapper = mapper;
            _context = context;
            _productService = productService;
            _bus = bus;
            _configuration = configuration;
        }

        [Authorize]
        [HttpGet("GetOrders")]
        public ResponseDto Get(string userId = "")
        {
            try
            {
                IEnumerable<OrderHeaders> objectList;
                if (User.IsInRole(Utilities.Status_RoleAdmin))
                {
                    objectList = _context.OrderHeaders.Include(u => u.OrderDetailsDto)
                        .OrderByDescending(u => u.OrderHeaderId)
                        .ToList();
                }
                else
                {
                    objectList = _context.OrderHeaders.Include(u => u.OrderDetailsDto)
                        .Where(u => u.UserId == userId)
                        .OrderByDescending(u => u.OrderHeaderId)
                        .ToList();
                }

                _response.Result = _mapper.Map<IEnumerable<OrderHeaderDto>>(objectList);

            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }

        [Authorize]
        [HttpGet("GetOrders/{id:int}")]
        public ResponseDto Get(int id)
        {
            try
            {
                OrderHeaders order = _context.OrderHeaders.Include(u => u.OrderDetailsDto).First(u => u.OrderHeaderId == id);
                _response.Result = _mapper.Map<OrderHeaderDto>(order);
            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }

        [Authorize]
        [HttpPost("CreateOrder")]
        public async Task<ResponseDto> Get([FromBody] CartDto request)
        {
            try
            {
                OrderHeaderDto orderHeaderDto = _mapper.Map<OrderHeaderDto>(request.CartHeader);

                orderHeaderDto.OrderDate = DateTime.Now;
                orderHeaderDto.Status = Utilities.Status_Pending;

                var OrderDetailsDto = _mapper.Map<IEnumerable<OrderDetailsDto>>(request.CartDetailsDtos);

                orderHeaderDto.OrderDetailsDto = OrderDetailsDto;

                OrderHeaders orderCreated = _context.OrderHeaders.Add(_mapper.Map<OrderHeaders>(orderHeaderDto)).Entity;

                await _context.SaveChangesAsync();

                orderHeaderDto.OrderHeaderId = orderCreated.OrderHeaderId;

                _response.Result = orderHeaderDto;

            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }

        [Authorize]
        [HttpPost("CreateStripeSession")]
        public async Task<ResponseDto> Post([FromBody] OrderHeaderDto orderHeaderDto)
        {
            try
            {
                StripeRequestDto stripeRequestDto = new();

                var options = new Stripe.Checkout.SessionCreateOptions
                {
                    SuccessUrl = stripeRequestDto.ApprovedUrl,
                    CancelUrl = stripeRequestDto.CancelledUrl,
                    LineItems = new List<Stripe.Checkout.SessionLineItemOptions>(),
                    Mode = "payment"
                };

                var DisscountObj = new List<SessionDiscountOptions>
                {
                    new SessionDiscountOptions
                    {
                        Coupon = stripeRequestDto.OrderHeader.CouponCode
                    }
                };

                foreach (var item in stripeRequestDto.OrderHeader.OrderDetailsDto)
                {
                    var sessionLineItem = new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            UnitAmount = (long)(item.Price * 100), // Convert to cents
                            Currency = "usd",
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = item.ProductDto.Name
                            }
                        },
                        Quantity = item.Count
                    };
                    options.LineItems.Add(sessionLineItem);
                }

                if (stripeRequestDto.OrderHeader.Discount > 0)
                {
                    options.Discounts = DisscountObj;
                }

                var service = new Stripe.Checkout.SessionService();

                Stripe.Checkout.Session session = service.Create(options);

                stripeRequestDto.StripeSessionUrl = session.Url;

                OrderHeaders orderHeader = _context.OrderHeaders.First(u => u.OrderHeaderId == stripeRequestDto.OrderHeader.OrderHeaderId);

                orderHeader.StripeSessionId = session.Id;

                _context.SaveChanges();

                _response.Result = stripeRequestDto;
            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }


        [Authorize]
        [HttpPost("ValidateStripeSession")]
        public async Task<ResponseDto> ValidateStripeSession([FromBody] int orderHeaderId)
        {
            try
            {
                OrderHeaders orderHeader = _context.OrderHeaders.First(u => u.OrderHeaderId == orderHeaderId);

                var service = new Stripe.Checkout.SessionService();

                Stripe.Checkout.Session session = service.Get(orderHeader.StripeSessionId);

                var paymentIntentService = new PaymentIntentService();

                PaymentIntent paymentIntent = paymentIntentService.Get(session.PaymentIntentId);

                if (paymentIntent.Status == "succeded")
                {
                    orderHeader.PaymentIntentId = paymentIntent.Id;
                    orderHeader.Status = Utilities.Status_Approved;
                    _context.SaveChanges();

                    RewardsDto rewardsDto = new RewardsDto
                    {
                        UserId = orderHeader.UserId,
                        RewardsActivity = Convert.ToInt32(orderHeader.OrderTotal),
                        OrderId = orderHeader.OrderHeaderId
                    };

                    string topicName = _configuration.GetValue<string>("Kafka:Topic");

                    await _bus.ProduceAsync(topicName, rewardsDto);

                    _response.Result = _mapper.Map<OrderHeaderDto>(orderHeader);
                }
            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }

        [Authorize]
        [HttpPost("UpdateOrderStatus/{orderId:int}")]
        public async Task<ResponseDto> UpdateOrderStatus(int orderId, [FromBody] string status)
        {
            try
            {
                OrderHeaders orderHeader = _context.OrderHeaders.First(u => u.OrderHeaderId == orderId);

                if (orderHeader != null)
                {
                    if ( status == Utilities.Status_Canceled)
                    {
                        var options = new RefundCreateOptions
                        {
                            PaymentIntent = orderHeader.PaymentIntentId,
                            Reason = RefundReasons.RequestedByCustomer
                        };
                        var service = new RefundService();
                        Refund refund = service.Create(options);
                    }
                    orderHeader.Status = status;
                    _context.SaveChanges();

                }

                _response.Result = _mapper.Map<OrderHeaderDto>(orderHeader);
            }
            catch (Exception e)
            {
                _response.IsSuccess = false;
                _response.Message = e.Message;
            }
            return _response;
        }
    }
}
