namespace WolverineSample.Api.Domain;

// Base class for entities: identity is the Id, not the property values.
// Same idea as DDD.BuildingBlocks' Entity.
public abstract class Entity : IEquatable<Entity>
{
    public Guid Id { get; protected init; }

    public bool Equals(Entity? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        // Different runtime types are never equal. Transient (unsaved) entities with an
        // empty Id are only equal by reference, handled above.
        return GetType() == other.GetType() && Id != Guid.Empty && Id == other.Id;
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as Entity);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(GetType(), Id);
    }

    public static bool operator ==(Entity? left, Entity? right)
    {
        return Equals(left, right);
    }

    public static bool operator !=(Entity? left, Entity? right)
    {
        return !(left == right);
    }
}
