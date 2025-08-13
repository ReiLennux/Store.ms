using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ShoppingCart.API.Kafka;

namespace ShoppingCart.API.Extensions
{
    public static class KafkaServiceCollectionExtensions
    {
        public static IServiceCollection AddKafkaFromConfig(this IServiceCollection services, IConfiguration configuration)
        {
            var kafkaConfig = configuration.GetSection("Kafka");
            var bootstrapServers = kafkaConfig["BootstrapServers"];

            // Registro de IKafkaProducer usando el BootstrapServers
            services.AddSingleton<IKafkaProducer>(sp =>
                new KafkaProducer(bootstrapServers));

            // Para acceder a KafkaOptions con IOptions<KafkaOptions>
            services.Configure<KafkaOptions>(kafkaConfig);

            return services;
        }
    }

    public class KafkaOptions
    {
        public string BootstrapServers { get; set; }
        public string Topic { get; set; }
    }
}
