using Order.API.Models.Dtos;

namespace Order.API.Contract
{
    public interface IProductService
    {

        Task<IEnumerable<ProductDto>> getProducts();
    }
}
