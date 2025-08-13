using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using KnowCloud.Models;
using Microsoft.AspNetCore.Authorization;
using KnowCloud.Services.Contract;
using KnowCloud.Models.Dto;
using Newtonsoft.Json;
using System.IdentityModel.Tokens.Jwt;

namespace KnowCloud.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly IProductService _productService;
    private readonly ICartService _cartService;
         
    public HomeController(ICartService cartService, IProductService productService,
        ILogger<HomeController> logger)
    {
        _productService = productService;
        _cartService = cartService;
        _logger = logger;

    }
    public async Task<IActionResult> Index()
    {
        List<ProductDto> list = new List<ProductDto>();
        ResponseDto response = await _productService.GetAllProductsAsync();
        if (response != null && response.IsSuccess)
        {
            list = JsonConvert.DeserializeObject<List<ProductDto>>(Convert.ToString(response.Result));
        }
        else
        {
            TempData["error"] = response?.Message;
        }

        return View(list);
    }

    [Authorize(Policy = "AdminPolicy")]
    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }


    [Authorize]
    [HttpGet]
    public async Task<IActionResult> ProductDetails(int productId)
    {
        ProductDto model = new();

        ResponseDto response = await _productService.GetProductByIdAsync(productId);

        if (response != null && response.IsSuccess)
        {
            model = JsonConvert.DeserializeObject<ProductDto>(Convert.ToString(response.Result));
        }
        else
        {
            TempData["error"] = response?.Message;
        }

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ActionName("ProductDetails")]
    public async Task<IActionResult> ProductDetails(ProductDto productDto)
    {
        if (!ModelState.IsValid)
            return View(productDto);

        CartDto cartDto = new CartDto()
        {
            CartHeader = new CartHeaderDto
            {
                UserId = User.Claims.FirstOrDefault(c => c.Type == "sub")?.Value,
                Name = User.Identity.Name,
                Email = User.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Email)?.Value ?? "email@ejemplo.com", // ?
                LastName = User.Identity.Name,
                Phone = User.Claims.FirstOrDefault(c => c.Type == "phone_number")?.Value ?? "1234567890", // ?
                CouponCode = string.Empty // ? En lugar de null
            }
        };

        CartDetailsDto cartDetailsDto = new CartDetailsDto()
        {
            Count = productDto.Count,
            ProductId = productDto.ProductId
        };

        cartDto.CartDetailsDtos = new List<CartDetailsDto> { cartDetailsDto };

        ResponseDto response = await _cartService.UpsertCartAsync(cartDto);

        if (response != null && response.IsSuccess)
        {
            TempData["success"] = "El item fue agregado al carrito de compras";
            return RedirectToAction(nameof(Index));
        }

        TempData["error"] = response?.Message ?? "Error al agregar el item al carrito";
        return View(productDto);
    }

}
