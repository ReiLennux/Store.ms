using AutoMapper;
using Order.API.Models;
using Order.API.Models.Dtos;

namespace Order.API
{
    public class MappingConfig
    {

        public static MapperConfiguration RegisterMaps()
        {
            var mappingConfig = new MapperConfiguration(config =>
            {
                config.CreateMap<CartHeaderDto, CartHeaderDto>()
                .ForMember(destino => destino.CartTotal, u => u.MapFrom(src => src.CartTotal))
                .ReverseMap();

                config.CreateMap<CartDetailsDto, OrderDetailsDto>()
                .ForMember(destino => destino.ProductName, u => u.MapFrom(src => src.ProductDto.Name))
                .ForMember(dest => dest.Price, u => u.MapFrom(src => src.ProductDto.Price));

                config.CreateMap<OrderDetailsDto, OrderDetailsDto>();

                config.CreateMap<OrderHeaders, OrderHeaderDto>().ReverseMap();

                config.CreateMap<OrderDetailsDto, OrderDetails>().ReverseMap();
            });
            return mappingConfig;
        }
    }
}
