using ICanHelp.Core.Exceptions;

namespace ICanHelp.Application.Exceptions;

/// <summary>The user has no availability ("jestem w okolicy") turned on, or it has already ended → 404.</summary>
public class PresenceNotFoundException : NotFoundException
{
    public PresenceNotFoundException()
        : base("Availability (jestem w okolicy) is not turned on.")
    {
    }
}
