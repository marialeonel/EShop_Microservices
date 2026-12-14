namespace Ordering.Domain.Abstractions
{
    public interface IAggregate<T> : IAggregate, IEntity<T> // Essa interface funciona com um tipo que será informado depois
    {
    }

    public interface IAggregate : IEntity
    {
        IReadOnlyList<IDomainEvent> DomainEvents
        {
            get;
        }
        IDomainEvent[] ClearDomainEvents();
    }
}
