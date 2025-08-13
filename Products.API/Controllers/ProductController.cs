using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Products.API.Data;
using Products.API.Extensions;
using Products.API.Models;
using Products.API.Models.Dtos;
using System.IdentityModel.Tokens.Jwt;

namespace Products.API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly AppDbContext _context;
        private ResponseDto _response;
        private IMapper _mapper;

        public ProductController(AppDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
            _response = new ResponseDto();
        }

        [AllowAnonymous]
        [HttpGet]
        public ResponseDto Get()
        {
            try
            {
                IEnumerable<Product>
                    objList = _context.Products.ToList();
                _response.Result = _mapper.Map<IEnumerable<ProductDto>>(objList);
                _response.IsSuccess = true;
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpPost]
        [Authorize(Roles = "ADMINISTRADOR")]
        public ResponseDto Post([FromForm] ProductDto productDto)
        {
            try
            {
                Product product = _mapper.Map<Product>(productDto);
                product.ImageLocalPath = string.Empty;
                product.ImageUrl = string.Empty;
                _context.Products.Add(product);
                _context.SaveChanges();
                if (productDto.Image != null)
                {
                    string fileName =
                        product.ProductId + Path.GetExtension(productDto.Image.FileName);
                    var filePath = @"wwwroot\ProductImage\" + fileName;
                    var filePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), filePath);
                    var directory = Path.GetDirectoryName(filePathDirectory);
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }
                    using (var stream = new FileStream(filePathDirectory, FileMode.Create))
                    {
                        productDto.Image.CopyTo(stream);
                    }

                    var baseUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host.Value}{HttpContext.Request.PathBase.Value}";
                    product.ImageUrl = $"{baseUrl}/ProductImage/{fileName}";
                    product.ImageLocalPath = filePath;
                }
                else
                {
                    product.ImageUrl = "https://placehold.co/600x400";
                }
                _context.Products.Update(product);
                _context.SaveChanges();
                _response.Result = _mapper.Map<ProductDto>(product);
                _response.IsSuccess = true;
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpGet("All")]
        [AllowAnonymous]
        public async Task<ResponseDto> All([FromQuery] PagerDto pagerDto)
        {
            try
            {
                var queryable = _context.Products.AsQueryable();
                await HttpContext.InsertParamPageHeader(queryable);
                var products = await queryable.OrderBy(o => o.Name).Paginer(pagerDto).ToListAsync();
                _response.Result = _mapper.Map<IEnumerable<ProductDto>>(products);
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }

            return _response;
        }
        [HttpGet]
        [Route("{id:int}")]
        public ResponseDto Get(int id)
        {
            try
            {
                Product obj = _context.Products.First(u => u.ProductId == id);
                _response.Result = _mapper.Map<ProductDto>(obj);
                _response.IsSuccess = true;
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpPut]
        [Authorize(Roles = "ADMINISTRADOR")]
        public ResponseDto Put([FromForm] ProductDto productDto)
        {
            try
            {
                // Primero obtenemos el producto existente de la base de datos
                Product existingProduct = _context.Products.FirstOrDefault(p => p.ProductId == productDto.ProductId);

                if (existingProduct == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Producto no encontrado";
                    return _response;
                }

                // Mapear los datos del DTO al producto existente (sin la imagen por ahora)
                existingProduct.Name = productDto.Name;
                existingProduct.Description = productDto.Description;
                existingProduct.Price = (double)productDto.Price;
                existingProduct.CategoryName = productDto.CategoryName;

                // Manejar la imagen si se proporciona una nueva
                if (productDto.Image != null)
                {
                    // Eliminar la imagen anterior si existe
                    if (!string.IsNullOrEmpty(existingProduct.ImageLocalPath))
                    {
                        var oldFilePath = Path.Combine(Directory.GetCurrentDirectory(), existingProduct.ImageLocalPath);
                        FileInfo archivo = new FileInfo(oldFilePath);
                        if (archivo.Exists)
                        {
                            archivo.Delete();
                        }
                    }

                    // Crear la nueva imagen
                    string fileName = existingProduct.ProductId + Path.GetExtension(productDto.Image.FileName);
                    var filePath = @"wwwroot\ProductImage\" + fileName;
                    var filePathDirectory = Path.Combine(Directory.GetCurrentDirectory(), filePath);

                    // Asegurar que el directorio existe
                    var directory = Path.GetDirectoryName(filePathDirectory);
                    if (!Directory.Exists(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    using (var fileStream = new FileStream(filePathDirectory, FileMode.Create))
                    {
                        productDto.Image.CopyTo(fileStream);
                    }

                    var baseUrl = $"{HttpContext.Request.Scheme}://{HttpContext.Request.Host.Value}{HttpContext.Request.PathBase.Value}";
                    existingProduct.ImageUrl = $"{baseUrl}/ProductImage/{fileName}";
                    existingProduct.ImageLocalPath = filePath;
                }
                // Si no se proporciona nueva imagen, mantener la existente (no hacer nada)

                // Actualizar el producto en la base de datos
                _context.Products.Update(existingProduct);
                _context.SaveChanges();

                _response.Result = _mapper.Map<ProductDto>(existingProduct);
                _response.IsSuccess = true;
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }

        [HttpDelete]
        [Route("{id:int}")]
        [Authorize(Roles = "ADMINISTRADOR")]
        public ResponseDto Delete(int id)
        {
            try
            {
                Product product = _context.Products.FirstOrDefault(u => u.ProductId == id);
                if (product == null)
                {
                    _response.IsSuccess = false;
                    _response.Message = "Product not found";
                }
                else
                {
                    if (!string.IsNullOrEmpty(product.ImageLocalPath))
                    {
                        var oldFileDirectory = Path.Combine(Directory.GetCurrentDirectory(), product.ImageLocalPath);
                        FileInfo file = new FileInfo(oldFileDirectory);
                        if (file.Exists)
                        {
                            file.Delete();
                        }
                    }
                    _context.Products.Remove(product);
                    _context.SaveChanges();
                    _response.IsSuccess = true;
                }
            }
            catch (Exception ex)
            {
                _response.IsSuccess = false;
                _response.Message = ex.Message;
            }
            return _response;
        }
    }
}

