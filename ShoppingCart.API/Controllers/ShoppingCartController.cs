using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShoppingCart.API.Contract;
using ShoppingCart.API.Data;
using ShoppingCart.API.Kafka;
using ShoppingCart.API.Models;
using ShoppingCart.API.Models.Dtos;

namespace ShoppingCart.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ShoppingCartController : ControllerBase
    {
        private ResponseDto _response;
        private IMapper _mapper;
        private readonly AppDbContext _context;
        private readonly IProductService _productService;
        private readonly ICouponService _couponService;
        private readonly IKafkaProducer _bus;
        private readonly IConfiguration _configuration;

        public ShoppingCartController(IMapper mapper, AppDbContext appDbContext, IProductService productService, ICouponService couponService, IKafkaProducer bus, IConfiguration configuration)
        {
            _response = new ResponseDto();
            _mapper = mapper;
            _context = appDbContext;
            _productService = productService;
            _couponService = couponService;
            _bus = bus;
            _configuration = configuration;
        }

        [HttpPost("ApplyCoupon")]
        public async Task<object> ApplyCoupon([FromBody] CartDto cartDto)
        {
            try
            {
                // Validar que el DTO tenga los datos necesarios
                if (cartDto?.CartHeader?.UserId == null || string.IsNullOrEmpty(cartDto.CartHeader.CouponCode))
                {
                    _response.IsSuccess = false;
                    _response.Message = "Datos del carrito o código de cupón inválidos";
                    return _response;
                }

                var cartFromDb = await _context.CartHeader
                    .FirstOrDefaultAsync(u => u.UserId == cartDto.CartHeader.UserId);

                if (cartFromDb == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Carrito no encontrado";
                    return _response;
                }

                // Verificar si el cupón existe
                var couponExist = await _couponService.GetCoupon(cartDto.CartHeader.CouponCode);
                if (couponExist == null || couponExist.CouponId <= 0)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Este Cupón No Existe";
                    return _response;
                }

                // Recalcular el total actual del carrito antes de aplicar el cupón
                await RecalculateCartTotal(cartFromDb.CartHeaderId);

                // Recargar el carrito para obtener el total actualizado
                cartFromDb = await _context.CartHeader.FindAsync(cartFromDb.CartHeaderId);

                // Validar monto mínimo
                if (cartFromDb.CartTotal < couponExist.MinAmount)
                {
                    _response.IsSuccess = false;
                    _response.Message = $"El monto mínimo para aplicar este cupón es de {couponExist.MinAmount:C}";
                    return _response;
                }

                // Aplicar el cupón
                cartFromDb.CouponCode = cartDto.CartHeader.CouponCode;
                cartFromDb.Discount = couponExist.Discount;

                _context.CartHeader.Update(cartFromDb);
                await _context.SaveChangesAsync();

                _response.IsSuccess = true;
                _response.Message = "Cupón aplicado exitosamente";
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = $"Error al aplicar cupón: {ex.Message}";
            }

            return _response;
        }

        [HttpPost("RemoveCoupon")]
        public async Task<object> RemoveCoupon([FromBody] CartDto cartDto)
        {
            try
            {
                if (cartDto?.CartHeader?.UserId == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Datos del carrito inválidos";
                    return _response;
                }

                var cartFromDb = await _context.CartHeader
                    .FirstOrDefaultAsync(u => u.UserId == cartDto.CartHeader.UserId);

                if (cartFromDb == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Carrito no encontrado";
                    return _response;
                }

                // Remover cupón
                cartFromDb.CouponCode = string.Empty;
                cartFromDb.Discount = 0;

                _context.CartHeader.Update(cartFromDb);
                await _context.SaveChangesAsync();

                // Recalcular total sin cupón
                await RecalculateCartTotal(cartFromDb.CartHeaderId);

                _response.IsSuccess = true;
                _response.Message = "Cupón removido exitosamente";
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = $"Error al remover cupón: {ex.Message}";
            }

            return _response;
        }

        [HttpGet("GetCart/{userId}")]
        public async Task<ResponseDto> GetCart(string userId)
        {
            try
            {
                CartDto cart = new()
                {
                    CartHeader = _mapper.Map<CartHeaderDto>(await _context.CartHeader.FirstOrDefaultAsync(u => u.UserId == userId))
                };

                if (cart.CartHeader != null)
                {
                    cart.CartDetailsDtos = _mapper.Map<IEnumerable<CartDetailsDto>>(
                        await _context.CartDetails
                            .Where(u => u.CartHeaderId == cart.CartHeader.CartHeaderId)
                            .ToListAsync());

                    IEnumerable<ProductDto> productList = await _productService.getProducts();

                    foreach (var item in cart.CartDetailsDtos)
                    {
                        item.ProductDto = productList.FirstOrDefault(u => u.ProductId == item.ProductId);
                        cart.CartHeader.CartTotal += (item.Count * item.ProductDto.Price);
                    }

                    // Aplicar descuento de cupón si existe
                    if (!string.IsNullOrEmpty(cart.CartHeader.CouponCode))
                    {
                        CouponDto coupon = await _couponService.GetCoupon(cart.CartHeader.CouponCode);
                        if (coupon != null && cart.CartHeader.CartTotal >= coupon.MinAmount)
                        {
                            cart.CartHeader.CartTotal -= coupon.Discount;
                            cart.CartHeader.Discount = coupon.Discount;
                        }
                        else
                        {
                            // El cupón ya no es válido, removerlo
                            var cartHeader = await _context.CartHeader.FindAsync(cart.CartHeader.CartHeaderId);
                            cartHeader.CouponCode = string.Empty;
                            cartHeader.Discount = 0;
                            await _context.SaveChangesAsync();

                            cart.CartHeader.CouponCode = string.Empty;
                            cart.CartHeader.Discount = 0;
                        }
                    }
                }
                else
                {
                    cart.CartDetailsDtos = new List<CartDetailsDto>();
                }

                _response.Result = cart;
                _response.IsSuccess = true;
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }

            return _response;
        }

        [HttpPost("UpsertCart")]
        public async Task<ResponseDto> UpsertCart([FromBody] CartDto cartDto)
        {
            try
            {
                // Validaciones iniciales
                if (cartDto?.CartHeader?.UserId == null || cartDto.CartDetailsDtos == null || !cartDto.CartDetailsDtos.Any())
                {
                    _response.IsSuccess = false;
                    _response.Message = "Datos del carrito inválidos";
                    return _response;
                }

                var cartHeaderFromDb = await _context.CartHeader.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserId == cartDto.CartHeader.UserId);

                int cartHeaderId;
                var cartDetail = cartDto.CartDetailsDtos.First();

                // Obtener información del producto para validar precio
                var productInfo = await _productService.getProducts();
                var product = productInfo.FirstOrDefault(p => p.ProductId == cartDetail.ProductId);

                if (product == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Producto no encontrado";
                    return _response;
                }

                if (cartHeaderFromDb == null)
                {
                    // Crear nuevo carrito
                    CartHeader cartHeader = _mapper.Map<CartHeader>(cartDto.CartHeader);
                    cartHeader.CartTotal = 0; // Inicializar en 0
                    cartHeader.Discount = 0;

                    _context.CartHeader.Add(cartHeader);
                    await _context.SaveChangesAsync();

                    cartHeaderId = cartHeader.CartHeaderId;

                    // Agregar detalle del carrito con precio actualizado
                    var newCartDetail = _mapper.Map<CartDetails>(cartDetail);
                    newCartDetail.CartHeaderId = cartHeaderId;

                    _context.CartDetails.Add(newCartDetail);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    cartHeaderId = cartHeaderFromDb.CartHeaderId;

                    // Verificar si el producto ya está en el carrito
                    var cartDetailsFromDb = await _context.CartDetails.AsNoTracking()
                        .FirstOrDefaultAsync(u => u.ProductId == cartDetail.ProductId && u.CartHeaderId == cartHeaderId);

                    if (cartDetailsFromDb == null)
                    {
                        // Producto no existe en el carrito, agregarlo
                        var newCartDetail = _mapper.Map<CartDetails>(cartDetail);
                        newCartDetail.CartHeaderId = cartHeaderId;

                        _context.CartDetails.Add(newCartDetail);
                        await _context.SaveChangesAsync();
                    }
                    else
                    {
                        // Producto existe, actualizar cantidad
                        var updatedCartDetail = _mapper.Map<CartDetails>(cartDetail);
                        updatedCartDetail.Count += cartDetailsFromDb.Count;
                        updatedCartDetail.CartHeaderId = cartDetailsFromDb.CartHeaderId;
                        updatedCartDetail.CartDetailsId = cartDetailsFromDb.CartDetailsId;

                        _context.CartDetails.Update(updatedCartDetail);
                        await _context.SaveChangesAsync();
                    }
                }

                // Recalcular el total del carrito
                await RecalculateCartTotal(cartHeaderId);

                _response.Result = cartDto;
                _response.IsSuccess = true;
                _response.Message = "Carrito actualizado exitosamente";
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = $"Error al actualizar carrito: {ex.Message}";
            }
            return _response;
        }

        [HttpPost("RemoveCart")]
        public async Task<ResponseDto> RemoveCart([FromBody] int cartDetailsId)
        {
            try
            {
                CartDetails cartDetails = await _context.CartDetails
                    .FirstOrDefaultAsync(u => u.CartDetailsId == cartDetailsId);

                if (cartDetails == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Elemento del carrito no encontrado";
                    return _response;
                }

                int totalCountOfCartItem = await _context.CartDetails
                    .CountAsync(u => u.CartHeaderId == cartDetails.CartHeaderId);

                _context.CartDetails.Remove(cartDetails);

                if (totalCountOfCartItem == 1)
                {
                    var cartHeaderToRemove = await _context.CartHeader
                        .FirstOrDefaultAsync(u => u.CartHeaderId == cartDetails.CartHeaderId);

                    if (cartHeaderToRemove != null)
                    {
                        _context.CartHeader.Remove(cartHeaderToRemove);
                    }
                }
                else
                {
                    // Recalcular total después de remover el item
                    await RecalculateCartTotal(cartDetails.CartHeaderId);
                }

                await _context.SaveChangesAsync();
                _response.Result = true;
                _response.IsSuccess = true;
                _response.Message = "Elemento removido exitosamente";
            }
            catch (Exception ex)
            {
                _response.Message = $"Error al remover elemento: {ex.Message}";
                _response.IsSuccess = false;
            }
            return _response;
        }

        [HttpPost("EmailCartRequest")]
        public async Task<ResponseDto> EmailCartRequest([FromBody] CartDto cartDto)
        {
            try
            {
                if (cartDto == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Datos del carrito inválidos";
                    return _response;
                }

                string topicName = _configuration.GetValue<string>("Kafka:Topic");

                if (string.IsNullOrEmpty(topicName))
                {
                    _response.IsSuccess = false;
                    _response.Message = "Topic de Kafka no configurado";
                    return _response;
                }

                await _bus.ProduceAsync(topicName, cartDto);

                _response.IsSuccess = true;
                _response.Message = "Detalles del carrito enviados exitosamente";
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = $"Error al enviar datos: {ex.Message}";
            }

            return _response;
        }

        private async Task RecalculateCartTotal(int cartHeaderId)
        {
            var cartHeader = await _context.CartHeader.FindAsync(cartHeaderId);
            if (cartHeader == null) return;

            var cartDetails = await _context.CartDetails
                .Where(cd => cd.CartHeaderId == cartHeaderId)
                .ToListAsync();

            // Obtener precios actualizados de los productos
            var productIds = cartDetails.Select(cd => cd.ProductId).ToList();
            var products = await _productService.getProducts();
            var productDict = products.ToDictionary(p => p.ProductId, p => (decimal)p.Price); // Ensure dictionary uses decimal

            decimal subtotal = 0;
            foreach (var detail in cartDetails)
            {
                if (productDict.TryGetValue(detail.ProductId, out decimal price)) // Ensure 'out decimal' matches dictionary value type
                {
                    subtotal += detail.Count * price;
                }
            }

            cartHeader.CartTotal = (double)subtotal;

            // Aplicar descuento de cupón si existe y es válido
            if (!string.IsNullOrEmpty(cartHeader.CouponCode))
            {
                var coupon = await _couponService.GetCoupon(cartHeader.CouponCode);
                if (coupon != null && subtotal >= coupon.MinAmount)
                {
                    cartHeader.CartTotal -= coupon.Discount;
                    cartHeader.Discount = coupon.Discount;
                }
                else
                {
                    // Cupón ya no es válido, removerlo
                    cartHeader.CouponCode = string.Empty;
                    cartHeader.Discount = 0;
                }
            }

            _context.CartHeader.Update(cartHeader);
            await _context.SaveChangesAsync();
        }
    }
}