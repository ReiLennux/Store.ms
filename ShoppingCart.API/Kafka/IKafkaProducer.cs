namespace ShoppingCart.API.Kafka
{
    public interface IKafkaProducer
    {
        Task ProduceAsync(string topic, object message);
    }
}
